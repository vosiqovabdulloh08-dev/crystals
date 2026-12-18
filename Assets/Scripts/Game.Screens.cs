using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Menu, texts, stars and everything else drawn on top of the yard.
public partial class Game
{
    class Card { public Image Back; public Text Number, Name, Best; public Image[] Stars; }

    readonly List<Image> pips = new(), hearts = new();
    readonly List<Card> cards = new();
    readonly Queue<string> toasts = new();
    Canvas canvas;
    Image fade, flash, timeBar, dashBar, dim;
    Text prompt, banner, stats, timeText;
    GameObject hud, menu, book;
    Sprite star;
    Font font;

    // ---------- pieces ----------
    static Image Panel(Transform parent, Color color, Vector2 anchor, Vector2 at, Vector2 size, Sprite sprite = null)
    {
        var i = new GameObject("Panel").AddComponent<Image>();
        i.transform.SetParent(parent, false);
        i.color = color;
        i.sprite = sprite;
        i.raycastTarget = false;
        var r = i.rectTransform;
        r.anchorMin = r.anchorMax = anchor;
        r.anchoredPosition = at;
        r.sizeDelta = size;
        return i;
    }

    Image Cover(Transform parent, Color color)
    {
        var i = Panel(parent, color, Vector2.zero, Vector2.zero, Vector2.zero);
        i.rectTransform.anchorMax = Vector2.one;
        return i;
    }

    GameObject Layer(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.sizeDelta = Vector2.zero;
        return go;
    }

    Text Label(Transform parent, string words, int size, Color color, Vector2 anchor, Vector2 at)
    {
        var t = new GameObject("Text").AddComponent<Text>();
        t.transform.SetParent(parent, false);
        t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.color = color;
        t.text = words;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        var shade = t.gameObject.AddComponent<Shadow>();
        shade.effectColor = Palette.Shadow;
        shade.effectDistance = new Vector2(0, -size * 0.06f);
        var r = t.rectTransform;
        r.anchorMin = r.anchorMax = anchor;
        r.anchoredPosition = at;
        r.sizeDelta = new Vector2(1200, size * 1.4f);
        return t;
    }

    // Draws a small white picture from a formula: positive outside the shape, negative inside.
    static Sprite Draw(Func<float, float, float> outside)
    {
        var tex = new Texture2D(128, 128);
        for (int x = 0; x < 128; x++)
            for (int y = 0; y < 128; y++)
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(0.5f - outside((x - 63.5f) / 63.5f, (y - 63.5f) / 63.5f))));
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 128, 128), Vector2.one * 0.5f);
    }

    static float HeartShape(float x, float y)
    {
        x *= 1.27f;
        y = (y + 0.12f) * 1.27f;
        float k = x * x + y * y - 1;
        return (k * k * k - x * x * y * y * y) * 8;
    }

    static float StarShape(float x, float y)
    {
        const float part = Mathf.PI / 5, inner = 0.46f;
        float turn = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) + part, part * 2) - part), far = Mathf.Sqrt(x * x + y * y) / 0.95f;
        Vector2 p = new(Mathf.Cos(turn) * far, Mathf.Sin(turn) * far), tip = new(1, 0), dent = new(inner * Mathf.Cos(part), inner * Mathf.Sin(part));
        Vector2 edge = (dent - tip).normalized;
        return ((p.x - tip.x) * edge.y - (p.y - tip.y) * edge.x) * 60;
    }

    static Color Alpha(Color c, float a) { c.a = a; return c; }

    // ---------- building ----------
    void BuildScreens()
    {
        font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" }, 48);
        star = Draw(StarShape);
        canvas = new GameObject("Canvas").AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1;

        hud = Layer("Hud");
        Vector2 top = new(0.5f, 1);
        Panel(hud.transform, Alpha(Palette.Shadow, 0.72f), top, new Vector2(0, -62), new Vector2(760, 96));
        for (int i = 0; i < 12; i++)
        {
            var pip = Panel(hud.transform, Palette.Wall, top, new Vector2(-330 + i * 36, -46), new Vector2(20, 20));
            pip.transform.localEulerAngles = new Vector3(0, 0, 45);
            pips.Add(pip);
        }
        timeBar = Bar(new Vector2(-340, -86), new Vector2(416, 10), Palette.Lantern);
        dashBar = Bar(new Vector2(199, -94), new Vector2(154, 8), Palette.Hero);
        timeText = Label(hud.transform, "", 44, Palette.Text, top, new Vector2(140, -62));
        var heart = Draw(HeartShape);
        for (int i = 0; i < Rules.Lives; i++)
            hearts.Add(Panel(hud.transform, Palette.Danger, top, new Vector2(222 + i * 54, -56), new Vector2(46, 46), heart));

        menu = Layer("Menu");
        Label(menu.transform, "КРИСТАЛЛЫ", 150, Palette.Accent, new Vector2(0.5f, 0.80f), Vector2.zero);
        for (int i = 0; i < Level.All.Length; i++) cards.Add(BuildCard(i));

        dim = Cover(canvas.transform, Color.clear);
        BuildBook();
        prompt = Label(canvas.transform, "", 32, Palette.Text, new Vector2(0.5f, 0.045f), Vector2.zero);
        banner = Label(canvas.transform, "", 140, Palette.Accent, new Vector2(0.5f, 0.70f), Vector2.zero);
        banner.transform.localScale = Vector3.zero;
        stats = Label(canvas.transform, "", 42, Palette.Text, new Vector2(0.5f, 0.55f), Vector2.zero);
        flash = Cover(canvas.transform, Color.clear);
        fade = Cover(canvas.transform, Palette.Shadow);
        StartCoroutine(Ease.Tween(0.3f, t => fade.color = Alpha(Palette.Shadow, 1 - t), Ease.OutCubic));
        StartCoroutine(ShowToasts());
    }

    Image Bar(Vector2 at, Vector2 size, Color color)
    {
        Image One(Color c)
        {
            var bar = Panel(hud.transform, c, new Vector2(0.5f, 1), at, size);
            bar.rectTransform.pivot = new Vector2(0, 0.5f);
            bar.rectTransform.anchoredPosition = at;
            return bar;
        }
        One(Palette.Wall);
        return One(color);
    }

    Card BuildCard(int i)
    {
        var back = Panel(menu.transform, Palette.Shadow, new Vector2(0.5f, 0.185f), new Vector2((i - 2) * 270, 0), new Vector2(250, 190));
        Vector2 middle = Vector2.one * 0.5f;
        var card = new Card
        {
            Back = back,
            Number = Label(back.transform, (i + 1).ToString(), 64, Palette.Text, middle, new Vector2(0, 52)),
            Name = Label(back.transform, Level.All[i].Name, 25, Palette.Text, middle, new Vector2(0, 2)),
            Best = Label(back.transform, "", 22, Palette.Text, middle, new Vector2(0, -74)),
            Stars = new Image[3],
        };
        for (int s = 0; s < 3; s++) card.Stars[s] = Panel(back.transform, Palette.Wall, middle, new Vector2((s - 1) * 46, -36), Vector2.one * 40, star);
        return card;
    }

    void DrawCards()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            bool open = Save.Open(i), picked = i == chosen;
            var card = cards[i];
            card.Back.color = picked ? Palette.Wall : Alpha(Palette.Shadow, 0.85f);
            card.Back.transform.localScale = Vector3.one * (picked ? 1.08f : 1);
            card.Number.color = !open ? Alpha(Palette.Text, 0.55f) : picked ? Palette.Accent : Palette.Text;
            card.Name.color = open ? Palette.Text : Alpha(Palette.Text, 0.55f);
            for (int s = 0; s < 3; s++)
                card.Stars[s].color = (Save.Stars(i) >> s & 1) != 0 ? Palette.Lantern : picked ? Palette.Floor : Alpha(Palette.Wall, open ? 0.8f : 0.35f);
            card.Best.color = open ? Palette.Text : Alpha(Palette.Text, 0.55f);
            card.Best.text = !open ? "ЗАКРЫТ" : Save.Best(i) > 0 ? $"РЕКОРД {Save.Best(i):0.0} С" : "";
        }
    }

    void BuildBook()
    {
        book = Layer("Achievements");
        Cover(book.transform, Alpha(Palette.Shadow, 0.9f));
        Vector2 middle = Vector2.one * 0.5f;
        Label(book.transform, "ДОСТИЖЕНИЯ", 80, Palette.Accent, new Vector2(0.5f, 0.88f), Vector2.zero);
        for (int i = 0; i < Save.Feats.Length; i++)
        {
            bool has = Save.Has((Feat)i);
            var row = Panel(book.transform, Alpha(has ? Palette.Wall : Palette.Floor, has ? 0.95f : 0.5f), middle, new Vector2(i % 2 == 0 ? -400 : 400, 215 - i / 2 * 160), new Vector2(760, 136));
            Panel(row.transform, has ? Palette.Lantern : Palette.Wall, middle, new Vector2(-310, 0), Vector2.one * 84, star);
            Label(row.transform, Save.Feats[i].Name, 36, has ? Palette.Text : Alpha(Palette.Text, 0.6f), middle, new Vector2(50, 24));
            Label(row.transform, Save.Feats[i].How, 26, Alpha(Palette.Text, has ? 0.9f : 0.6f), middle, new Vector2(50, -26));
        }
        book.SetActive(false);
    }

    // ---------- menu ----------
    public Vector2 CardOnScreen(int i) => cards[i].Back.rectTransform.position;      // for the self-check

    void TitleKeys(bool back)
    {
        if (Controls.Pressed(Key.Tab) || back && book.activeSelf)
        {
            Say(click);
            book.SetActive(!book.activeSelf);
            if (book.activeSelf)
            {
                menu.SetActive(false);
                prompt.text = "TAB: НАЗАД";
            }
            else Show(GameState.Title);
            return;
        }
        if (back) { Application.Quit(); return; }
        if (book.activeSelf) return;

        int wish = chosen;
        if (Controls.Pressed(Key.A) || Controls.Pressed(Key.LeftArrow)) wish--;
        if (Controls.Pressed(Key.D) || Controls.Pressed(Key.RightArrow)) wish++;
        bool start = Controls.Confirm();
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            for (int i = 0; i < cards.Count; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(cards[i].Back.rectTransform, mouse.position.ReadValue()))
                {
                    start = i == chosen;            // first click chooses, second starts
                    wish = i;
                }
        if (wish != chosen && wish >= 0 && wish < cards.Count && Save.Open(wish))
        {
            Say(click);
            Choose(wish);
        }
        else if (start)
        {
            Say(click);
            Play();
        }
    }

    // ---------- during the game ----------
    IEnumerator Float(string words, Vector3 at)
    {
        var t = Label(canvas.transform, words, 46, Palette.Accent, Vector2.zero, Vector2.zero);
        yield return Ease.Tween(0.6f, k =>
        {
            var spot = Camera.main.WorldToScreenPoint(at + Vector3.up * (0.8f + 0.8f * k));
            t.rectTransform.position = new Vector3(spot.x, spot.y, 0);
            t.color = Alpha(Palette.Accent, 1 - k * k);
        }, Ease.OutCubic);
        Destroy(t.gameObject);
    }

    void Toast(string name) => toasts.Enqueue(name);

    // One achievement message at a time, sliding in from the right.
    IEnumerator ShowToasts()
    {
        while (true)
        {
            yield return new WaitUntil(() => toasts.Count > 0);
            var card = Panel(canvas.transform, Alpha(Palette.Shadow, 0.92f), Vector2.one, new Vector2(400, -80), new Vector2(470, 110));
            Vector2 middle = Vector2.one * 0.5f;
            Panel(card.transform, Palette.Lantern, middle, new Vector2(-180, 0), Vector2.one * 70, star);
            Label(card.transform, "ДОСТИЖЕНИЕ", 22, Palette.Lantern, middle, new Vector2(40, 24));
            Label(card.transform, toasts.Dequeue(), 34, Palette.Text, middle, new Vector2(40, -14));
            Say(ding);
            yield return Ease.Tween(0.35f, t => card.rectTransform.anchoredPosition = new Vector2(Mathf.LerpUnclamped(400, -260, t), -80), Ease.OutBack);
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Ease.Tween(0.25f, t => card.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-260, 400, t), -80), Ease.OutCubic);
            Destroy(card.gameObject);
        }
    }

    void ShowEnd(bool victory, int stars, bool record)
    {
        var color = victory ? Palette.Accent : Palette.Danger;
        StartCoroutine(Ease.Tween(0.1f, t => flash.color = Alpha(color, 0.6f * (1 - t)), Ease.OutCubic));
        StartCoroutine(Ease.Tween(0.5f, t => dim.color = Alpha(Palette.Shadow, 0.62f * t), Ease.OutCubic));
        banner.text = victory ? "ПОБЕДА!" : time <= 0 ? "ВРЕМЯ ВЫШЛО" : "ПОЙМАЛИ!";
        banner.color = color;
        StartCoroutine(Ease.Tween(0.35f, t => banner.transform.localScale = Vector3.one * t, Ease.OutBack));
        int all = level.Crystals.Length, got = all - crystals.Count;
        float used = Clock;
        StartCoroutine(Ease.Tween(0.6f, t => stats.text =
            $"Кристаллы {Mathf.RoundToInt(got * t)}/{all}     Время {used * t:0.0} с{(record ? "  РЕКОРД!" : "")}     Жизни {Mathf.Max(0, lives)}", Ease.OutCubic));
        if (victory) StartCoroutine(ShowStars(stars));
        prompt.text = !victory ? "ПРОБЕЛ: ЕЩЁ РАЗ      ESC: В МЕНЮ"
            : chosen < Level.All.Length - 1 ? "ПРОБЕЛ: ДАЛЬШЕ      R: ЕЩЁ РАЗ      ESC: В МЕНЮ" : "R: ЕЩЁ РАЗ      ПРОБЕЛ: В МЕНЮ";
    }

    IEnumerator ShowStars(int stars)
    {
        string[] goals = { "ПОБЕДА", $"БЫСТРЕЕ {level.StarSeconds:0} С", "БЕЗ УДАРОВ" };
        var pictures = new Image[3];
        for (int s = 0; s < 3; s++)
        {
            Vector2 anchor = new(0.5f, 0.36f);
            pictures[s] = Panel(canvas.transform, Palette.Wall, anchor, new Vector2((s - 1) * 300, 0), Vector2.one * 130, star);
            Label(canvas.transform, goals[s], 30, (stars >> s & 1) != 0 ? Palette.Text : Alpha(Palette.Text, 0.55f), anchor, new Vector2((s - 1) * 300, -96));
        }
        yield return new WaitForSecondsRealtime(0.4f);
        for (int s = 0; s < 3; s++)
        {
            if ((stars >> s & 1) == 0) continue;
            var picture = pictures[s];
            picture.color = Palette.Lantern;
            Say(pick);
            yield return Ease.Tween(0.25f, t => picture.transform.localScale = Vector3.one * Mathf.LerpUnclamped(1.8f, 1, t), Ease.OutBack);
        }
    }

    // Volume sliders on the pause screen, drawn in the palette instead of the default skin.
    void OnGUI()
    {
        if (state != GameState.Paused) return;
        float w = Screen.width, h = Screen.height;
        musicVolume = Slider("Музыка", "music", musicVolume, new Rect(w * 0.36f, h * 0.45f, w * 0.28f, h * 0.05f));
        soundVolume = Slider("Звуки", "sound", soundVolume, new Rect(w * 0.36f, h * 0.54f, w * 0.28f, h * 0.05f));
    }

    float Slider(string name, string key, float value, Rect r)
    {
        var style = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(r.height * 0.6f), alignment = TextAnchor.MiddleLeft };
        style.normal.textColor = Palette.Text;
        GUI.Label(r, name, style);
        var bar = new Rect(r.x + r.width * 0.4f, r.y + r.height * 0.35f, r.width * 0.6f, r.height * 0.3f);
        float now = GUI.HorizontalSlider(new Rect(bar.x, r.y, bar.width, r.height), value, 0, 1, GUIStyle.none, GUIStyle.none);
        if (now != value) Save.SetVolume(key, now);
        GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Palette.Wall, 0, 0);
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * now, bar.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Palette.Accent, 0, 0);
        return now;
    }
}
