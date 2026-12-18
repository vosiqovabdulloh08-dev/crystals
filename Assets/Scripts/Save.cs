using System.Linq;
using UnityEngine;

// Order matters: the number of each one is stored in the save. Add new ones at the end.
public enum Feat { FirstWin, Unhurt, Lightning, LastLife, Through, Chain, AllLevels, AllStars }

// Progress between launches. PlayerPrefs is Unity's small built-in storage.
public static class Save
{
    public static readonly (string Name, string How)[] Feats =
    {
        ("ПЕРВЫЕ ШАГИ", "Пройди любой уровень"),
        ("НИ ЦАРАПИНЫ", "Пройди уровень без единого удара"),
        ("МОЛНИЯ", "Пройди уровень быстрее 12 секунд"),
        ("НА ВОЛОСКЕ", "Победи с одной жизнью"),
        ("СКВОЗЬ ОГОНЬ", "Проскочи рывком сквозь 10 шаров"),
        ("ЦЕПОЧКА", "Собери 4 кристалла за 3 секунды"),
        ("ХОЗЯИН ДВОРА", "Пройди все пять уровней"),
        ("ЗВЕЗДОПАД", "Собери все 15 звёзд"),
    };

    public const int Won = 1, Fast = 2, Unhurt = 4;         // three stars, each is its own bit

    // The self-check plays with its own save and never touches the player's.
    static string Key(string name) => (SelfCheck.Running ? "bot_" : "") + name;

    public static int Stars(int level) => PlayerPrefs.GetInt(Key("stars" + level));
    public static float Best(int level) => PlayerPrefs.GetFloat(Key("best" + level));       // 0 = no record yet
    public static bool Open(int level) => level == 0 || (Stars(level - 1) & Won) != 0;
    public static bool Has(Feat feat) => (PlayerPrefs.GetInt(Key("feats")) >> (int)feat & 1) != 0;
    public static int FeatCount => Enumerable.Range(0, Feats.Length).Count(i => Has((Feat)i));
    public static int StarCount => Enumerable.Range(0, Level.All.Length).Sum(i => Count(Stars(i)));
    public static int Count(int stars) => (stars & 1) + (stars >> 1 & 1) + (stars >> 2 & 1);

    // Returns true when the time is a new record.
    public static bool Win(int level, int stars, float seconds)
    {
        PlayerPrefs.SetInt(Key("stars" + level), Stars(level) | stars);
        bool record = Best(level) == 0 || seconds < Best(level);
        if (record) PlayerPrefs.SetFloat(Key("best" + level), seconds);
        PlayerPrefs.Save();
        return record;
    }

    // Returns true only the first time.
    public static bool Unlock(Feat feat)
    {
        if (Has(feat)) return false;
        PlayerPrefs.SetInt(Key("feats"), PlayerPrefs.GetInt(Key("feats")) | 1 << (int)feat);
        PlayerPrefs.Save();
        return true;
    }

    public static int AddThrough()
    {
        int n = PlayerPrefs.GetInt(Key("through")) + 1;
        PlayerPrefs.SetInt(Key("through"), n);
        return n;
    }

    public static float Volume(string name, float usual) => PlayerPrefs.GetFloat(Key(name), usual);
    public static void SetVolume(string name, float value) => PlayerPrefs.SetFloat(Key(name), value);

    public static void ClearBot()
    {
        foreach (var name in new[] { "feats", "through", "music", "sound" }) PlayerPrefs.DeleteKey("bot_" + name);
        for (int i = 0; i < Level.All.Length; i++) { PlayerPrefs.DeleteKey("bot_stars" + i); PlayerPrefs.DeleteKey("bot_best" + i); }
    }
}
