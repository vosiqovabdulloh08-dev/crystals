using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Keyboard, or the self-check bot.
public static class Controls
{
    public static Vector2? Bot;
    public static bool BotDash;

    public static Vector2 Move()
    {
        if (Bot.HasValue) return Bot.Value;
        var k = Keyboard.current;
        if (k == null) return Vector2.zero;
        float Axis(bool minus, bool plus) => (plus ? 1 : 0) - (minus ? 1 : 0);
        return Vector2.ClampMagnitude(new Vector2(
            Axis(k.aKey.isPressed || k.leftArrowKey.isPressed, k.dKey.isPressed || k.rightArrowKey.isPressed),
            Axis(k.sKey.isPressed || k.downArrowKey.isPressed, k.wKey.isPressed || k.upArrowKey.isPressed)), 1f);
    }

    // Space as well as Shift: five quick presses of Shift open a Windows dialog.
    public static bool Dash()
    {
        if (BotDash) { BotDash = false; return true; }
        return Pressed(Key.Space) || Pressed(Key.LeftShift) || Pressed(Key.RightShift);
    }

    public static bool Pressed(Key key) => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
    public static bool Confirm() => Pressed(Key.Space) || Pressed(Key.Enter);
}

// One round of the game. The world is in Game.World.cs, sounds in Game.Sound.cs, texts and menus in Game.Screens.cs.
public partial class Game : MonoBehaviour
{
    enum GameState { Title, Playing, Paused, Ended }
    static bool skipTitle;
    static int chosen;                              // level number, from 0

    GameState state = GameState.Title;
    Level level;
    readonly List<Transform> crystals = new(), balls = new(), hunters = new(), thorns = new();
    readonly List<float> pickTimes = new();
    Vector3[] ways;
    float time, safe, puffAt, endedAt, dashLeft, dashWait;
    int lives = Rules.Lives;
    bool won, leaving, passed;
    Vector3 dashWay;
    Transform hero, body, orbit, things;
    Animation clips;
    readonly Dictionary<string, string> clipNames = new();
    CinemachineCamera titleCam, playCam;
    CinemachineImpulseSource shake;

    // What the self-check may look at.
    public static Game Current { get; private set; }
    public Level Level => level;
    public int Number => chosen;
    public float Clock => level.Seconds - time;
    public Vector3 Hero => hero.position;
    public bool CanDash => dashWait <= 0;
    public int LivesLeft => lives;
    public bool Over => state == GameState.Ended;
    public bool Playing => state == GameState.Playing;
    public bool Won => won;
    public IEnumerable<Vector3> CrystalsLeft => crystals.Select(c => c.position);
    public IEnumerable<Vector3> Dangers => balls.Concat(hunters).Select(b => b.position);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Begin()
    {
        Application.targetFrameRate = 60;
        Time.maximumDeltaTime = 0.05f;              // a hiccup must not throw the fox across the yard
        SelfCheck.StartIfAsked();
        FilmIfAsked();
        while (chosen < Level.All.Length - 1 && Save.Open(chosen + 1)) chosen++;       // continue where the player stopped
        SceneManager.sceneLoaded += (_, _) => new GameObject("Game").AddComponent<Game>();
    }

    static void Open(int number, bool play)
    {
        chosen = number;
        skipTitle = play;
        Time.timeScale = 1;
        SceneManager.LoadScene(0);
    }

    void Start()
    {
        Current = this;
        BuildWorld();
        BuildHero();
        BuildLight();
        BuildCamera();
        BuildEffects();
        BuildSound();
        BuildScreens();
        Choose(chosen);
        if (skipTitle) Play();
        else Show(GameState.Title);
        skipTitle = false;
        if (filming) StartCoroutine(Film());
    }

    // Puts the things of one level into the yard; also used as a preview in the menu.
    void Choose(int number)
    {
        chosen = number;
        level = Level.All[number];
        time = level.Seconds;
        BuildThings();
        DrawCards();
    }

    void Show(GameState next)
    {
        state = next;
        hud.SetActive(next is GameState.Playing or GameState.Paused);
        menu.SetActive(next == GameState.Title);
        titleCam.Priority = next == GameState.Title ? 20 : 0;
        playCam.Priority = 10;
        if (next == GameState.Title) prompt.text = $"A / D: УРОВЕНЬ      ПРОБЕЛ: ИГРАТЬ      TAB: ДОСТИЖЕНИЯ {Save.FeatCount}/{Save.Feats.Length}";
    }

    void Play()
    {
        Show(GameState.Playing);
        prompt.text = level.Hint;
        StartCoroutine(HideHint());
    }

    IEnumerator HideHint()
    {
        yield return new WaitForSeconds(4);
        if (prompt.text == level.Hint) prompt.text = "";
    }

    IEnumerator Leave(int number, bool play)
    {
        leaving = true;
        Say(click);
        yield return Ease.Tween(0.3f, t => fade.color = Alpha(Palette.Shadow, t), Ease.OutCubic);
        Open(number, play);
    }

    void Update()
    {
        music.volume = 0.7f * musicVolume * (state == GameState.Paused ? 0.5f : 1);
        prompt.color = Alpha(Palette.Text, 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2 / 1.6f));
        orbit.Rotate(0, 5 * Time.unscaledDeltaTime, 0);
        foreach (var c in crystals)
        {
            c.GetChild(0).localPosition = Vector3.up * (0.4f + 0.12f * Mathf.Sin(Time.time * 2.5f + c.position.x));
            c.GetChild(0).Rotate(0, 90 * Time.deltaTime, 0, Space.World);
        }

        Vector3 step = Vector3.zero;
        if (!leaving)
        {
            bool back = Controls.Pressed(Key.Escape), pause = Controls.Pressed(Key.P);
            if (state == GameState.Title) TitleKeys(back);
            else if (back) StartCoroutine(Leave(chosen, false));
            else if (state == GameState.Playing)
            {
                if (pause) Pause(true);
                else step = Step(Time.deltaTime);
            }
            else if (state == GameState.Paused)
            {
                if (pause) Pause(false);
            }
            else if (Time.unscaledTime - endedAt > 0.8f)
            {
                if (Controls.Pressed(Key.R)) StartCoroutine(Leave(chosen, true));
                else if (Controls.Confirm())
                {
                    bool next = won && chosen < Level.All.Length - 1;
                    StartCoroutine(Leave(next ? chosen + 1 : chosen, !won || next));       // after the last level: back to the menu
                }
            }
        }
        Animate(step, Time.deltaTime);
    }

    void Pause(bool on)
    {
        Say(click);
        Time.timeScale = on ? 0 : 1;
        Show(on ? GameState.Paused : GameState.Playing);
        dim.color = Alpha(Palette.Shadow, on ? 0.7f : 0);
        banner.text = on ? "ПАУЗА" : "";
        banner.color = Palette.Accent;
        banner.transform.localScale = on ? Vector3.one : Vector3.zero;
        prompt.text = on ? "P: ПРОДОЛЖИТЬ      ESC: В МЕНЮ" : "";
    }

    Vector3 Step(float dt)
    {
        time -= dt;
        safe -= dt;
        dashWait -= dt;
        var m = Controls.Move();
        var step = new Vector3(m.x, 0, m.y);
        bool dash = Controls.Dash();
        if (dash && dashWait <= 0 && step.magnitude > 0.1f)
        {
            dashLeft = Rules.DashTime;
            dashWait = Rules.DashPause;
            dashWay = step.normalized;
            passed = false;
            Say(whoosh, 0.1f);
        }
        float speed = Rules.Speed;
        if (dashLeft > 0)
        {
            dashLeft -= dt;
            step = dashWay;
            speed = Rules.DashSpeed;
            safe = Mathf.Max(safe, 0.1f);           // dashing goes through everything, plus a moment after it
            Burst(hero.position + Vector3.up * 0.6f, 3, 0.6f, 0.34f, 0.35f, Palette.Hero, Palette.HeroLight);
        }
        hero.position = Rules.Clamp(hero.position + step * speed * dt, level.Rocks);

        for (int i = crystals.Count - 1; i >= 0; i--)
            if (Flat(crystals[i].position - hero.position) < Rules.PickRadius) Collect(i);
        for (int i = 0; i < balls.Count; i++)
        {
            var before = balls[i].position;
            balls[i].position = Rules.Roll(before, ref ways[i], level.BallSpeed, level.Rocks, dt);
            Touch(balls[i], balls[i].position - before);
        }
        foreach (var hunter in hunters)
        {
            var before = hunter.position;
            var way = hero.position - before;
            way.y = 0;
            hunter.position = Rules.Clamp(before + way.normalized * level.HunterSpeed * dt, level.Rocks);
            Touch(hunter, hunter.position - before);
        }
        for (int i = 0; i < thorns.Count; i++)
        {
            float up = Rules.Thorns(level.Traps[i], Clock);
            var at = thorns[i].localPosition;
            at.y = Mathf.MoveTowards(at.y, Mathf.Lerp(-0.75f, 0.02f, up), 9 * dt);
            thorns[i].localPosition = at;
            if (up == 1 && safe <= 0 && Flat(thorns[i].position - hero.position) < Rules.TrapRadius) Hurt();
        }

        timeText.text = Mathf.Max(0, Mathf.CeilToInt(time)).ToString();
        timeText.color = timeBar.color = time < 10 ? Palette.Danger : Palette.Lantern;
        timeBar.rectTransform.localScale = new Vector3(Mathf.Clamp01(time / level.Seconds), 1, 1);
        dashBar.rectTransform.localScale = new Vector3(Mathf.Clamp01(1 - dashWait / Rules.DashPause), 1, 1);
        dashBar.color = dashWait <= 0 ? Palette.Hero : Palette.Text;
        if (crystals.Count == 0) End(true);
        else if (lives <= 0 || time <= 0) End(false);
        return step;
    }

    // Rolls a ball to match its movement and checks whether it got the fox.
    void Touch(Transform ball, Vector3 moved)
    {
        ball.Rotate(Vector3.Cross(Vector3.up, moved), moved.magnitude / 0.6f * Mathf.Rad2Deg, Space.World);
        if (Flat(ball.position - hero.position) >= Rules.HitRadius) return;
        if (dashLeft > 0 && !passed)
        {
            passed = true;
            if (Save.AddThrough() >= 10) Earn(Feat.Through);
        }
        if (safe <= 0) Hurt();
    }

    void Collect(int i)
    {
        var at = crystals[i].position + Vector3.up;
        Destroy(crystals[i].gameObject);
        crystals.RemoveAt(i);
        Say(pick, 0.08f);
        Burst(at, 12, 3, 0.24f, 0.6f, Palette.Accent, Palette.Text);
        int got = level.Crystals.Length - crystals.Count;
        var pip = pips[got - 1];
        pip.color = Palette.Accent;
        StartCoroutine(Ease.Tween(0.3f, t => pip.transform.localScale = Vector3.one * Mathf.LerpUnclamped(2.4f, 1, t), Ease.OutBack));
        StartCoroutine(Ease.Tween(0.2f, t => body.localScale = Vector3.one * FoxSize * Mathf.LerpUnclamped(1.24f, 1, t), Ease.OutBack, false));
        StartCoroutine(Float($"{got}/{level.Crystals.Length}", at));
        pickTimes.Add(Clock);
        if (got >= 4 && Clock - pickTimes[got - 4] <= 3) Earn(Feat.Chain);
    }

    void Hurt()
    {
        if (lives <= 0 || filming) return;
        lives--;
        safe = Rules.SafeAfterHit;
        Say(hurt, 0.05f);
        shake.GenerateImpulseWithForce(1);
        Burst(hero.position + Vector3.up * 0.8f, 14, 4, 0.26f, 0.5f, Palette.Danger, Palette.HeroLight);
        StartCoroutine(Ease.Tween(0.25f, t => flash.color = Alpha(Palette.Danger, 0.35f * (1 - t)), Ease.OutCubic));
        var heart = hearts[lives];
        StartCoroutine(Ease.Tween(0.35f, t =>
        {
            heart.transform.localScale = Vector3.one * (1 + 0.5f * (1 - t));
            heart.color = Color.Lerp(Palette.Text, Palette.Wall, t);
        }, Ease.OutCubic));
        if (lives > 0) StartCoroutine(HitStop());
    }

    // A tiny freeze on impact. Pause owns the clock if it came in between.
    IEnumerator HitStop()
    {
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(0.07f);
        if (state != GameState.Paused) Time.timeScale = 1;
    }

    void End(bool victory)
    {
        if (filming) return;
        won = victory;
        endedAt = Time.unscaledTime;
        safe = dashLeft = 0;
        Show(GameState.Ended);
        Say(victory ? winSting : loseSting);
        if (victory) Burst(hero.position + Vector3.up, 46, 7, 0.32f, 1.2f, Palette.Accent, Palette.Lantern, Palette.Hero);

        int stars = 0;
        bool record = false;
        if (victory)
        {
            stars = Save.Won | (Clock <= level.StarSeconds ? Save.Fast : 0) | (lives == Rules.Lives ? Save.Unhurt : 0);
            record = Save.Win(chosen, stars, Clock);
            Earn(Feat.FirstWin);
            if (lives == Rules.Lives) Earn(Feat.Unhurt);
            if (Clock < 12) Earn(Feat.Lightning);
            if (lives == 1) Earn(Feat.LastLife);
            if (Enumerable.Range(0, Level.All.Length).All(i => (Save.Stars(i) & Save.Won) != 0)) Earn(Feat.AllLevels);
            if (Save.StarCount == Level.All.Length * 3) Earn(Feat.AllStars);
        }
        ShowEnd(victory, stars, record);
    }

    void Earn(Feat feat)
    {
        if (Save.Unlock(feat)) Toast(Save.Feats[(int)feat].Name);
    }

    void Animate(Vector3 step, float dt)
    {
        float speed = step.magnitude;
        if (speed > 0.1f) hero.rotation = Quaternion.Slerp(hero.rotation, Quaternion.LookRotation(step), 1 - Mathf.Exp(-14 * dt));
        else if (state == GameState.Title) hero.rotation = Quaternion.Euler(0, orbit.eulerAngles.y + 150, 0);
        clips.CrossFade(clipNames[won ? "Win" : speed > 0.1f ? "Run" : "Idle"], 0.15f);
        body.gameObject.SetActive(safe <= 0 || dashLeft > 0 || Mathf.Repeat(safe, 0.2f) < 0.12f);
        if (speed > 0.5f && Time.time > puffAt)
        {
            puffAt = Time.time + 0.2f;
            Say(foot, 0.12f, 0.35f);
            Burst(hero.position + Vector3.up * 0.1f, 3, 0.7f, 0.2f, 0.3f, Palette.Wall);
        }
    }

    static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }
}
