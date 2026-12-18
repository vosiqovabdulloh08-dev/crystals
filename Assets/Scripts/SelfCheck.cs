using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Random = UnityEngine.Random;

// "Crystals.exe -shots <folder>": a bot plays every level and presses the menu keys, saves pictures and a report, then quits.
public class SelfCheck : MonoBehaviour
{
    public static bool Running;
    string folder;

    public static void StartIfAsked()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-shots");
        if (i < 0 || i + 1 >= args.Length) return;
        Running = true;
        Save.ClearBot();
        var go = new GameObject("SelfCheck");
        DontDestroyOnLoad(go);
        go.AddComponent<SelfCheck>().folder = args[i + 1];
    }

    static void Say(string what, bool good) => Debug.Log($"CHECK {(good ? "OK    " : "FAILED")} {what}");

    IEnumerator Start()
    {
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;    // simulated keys must arrive without focus
        Directory.CreateDirectory(folder);
        CheckLevels();
        yield return new WaitForSecondsRealtime(1.5f);
        yield return Shot("00_menu_new");
        yield return Press(Key.RightArrow);
        Say("locked level cannot be chosen", Game.Current.Number == 0);

        yield return Press(Key.Space);
        Say("space starts the level", Game.Current.Playing);
        yield return Press(Key.P);
        Say("pause stops the clock", Time.timeScale == 0);
        yield return Shot("01_pause");
        yield return Press(Key.P);
        Say("pause ends", Time.timeScale == 1 && Game.Current.Playing);

        yield return Lose();
        Say("three hits lose the level", Game.Current.Over && !Game.Current.Won && Game.Current.LivesLeft == 0 && !Save.Open(1));
        yield return Shot("02_lost");
        yield return Press(Key.Space, 1.2f);

        for (int n = 0; n < Level.All.Length; n++)
        {
            Say($"level {n + 1} opened", Game.Current.Number == n && Game.Current.Playing);
            int tries = 0;
            while (true)
            {
                tries++;
                yield return PlayLevel(n, tries);
                if (Game.Current.Won || tries == 12) break;
                yield return Press(Key.Space, 1.2f);
            }
            Say($"level {n + 1} can be won, tries {tries}, stars {Save.Stars(n)}, best {Save.Best(n):0.0}", Game.Current.Won);
            yield return Shot($"{n + 1}_end");
            if (!Game.Current.Won) break;
            yield return new WaitForSecondsRealtime(1);
            yield return Press(Key.Space, 1.2f);
        }
        Say("after the last level comes the menu", !Game.Current.Playing && !Game.Current.Over);
        yield return new WaitForSecondsRealtime(1);
        yield return Shot("90_menu_done");
        yield return Press(Key.LeftArrow);
        Say("open level can be chosen", Game.Current.Number == Level.All.Length - 2);
        yield return Click(Game.Current.CardOnScreen(1));
        Say("a click chooses a level", Game.Current.Number == 1 && !Game.Current.Playing);
        yield return Press(Key.Tab);
        yield return Shot("91_achievements");
        yield return Press(Key.Tab);
        yield return Press(Key.Space);
        yield return Press(Key.Escape, 1.2f);
        Say("escape returns to the menu", !Game.Current.Playing && !Game.Current.Over);
        Debug.Log($"CHECK DONE stars {Save.StarCount}/15 achievements {string.Join(" ", Enum.GetValues(typeof(Feat)).Cast<Feat>().Where(Save.Has))}");
        Save.ClearBot();
        Application.Quit();
    }

    // Mistakes in the level tables: a crystal inside a rock, something dangerous at the start.
    static void CheckLevels()
    {
        static float Far(float x, float z, Vector3 p) => new Vector2(x - p.x, z - p.z).magnitude;
        foreach (var l in Level.All)
        {
            Say($"table {l.Name}", l.Crystals.Length == 12
                && l.Crystals.All(c => Mathf.Abs(c.x) < 9 && Mathf.Abs(c.z) < 9 && l.Rocks.All(r => Far(r.X, r.Z, c) > r.Size + 0.5f))
                && l.Rocks.All(r => Far(r.X, r.Z, Vector3.zero) > r.Size + 1 && l.Balls.All(b => Far(r.X, r.Z, b.Start) > r.Size + 0.6f))
                && l.Traps.All(t => Far(t.X, t.Z, Vector3.zero) > 2)
                && l.Balls.Select(b => b.Start).Concat(l.Hunters).All(b => b.magnitude > 4));
        }
    }

    IEnumerator PlayLevel(int n, int attempt)
    {
        var g = Game.Current;
        float began = Time.realtimeSinceStartup, worst = 0, care = Random.Range(2.6f, 3.8f);
        int frames = 0, shot = 0;
        while (!g.Over && Time.realtimeSinceStartup - began < 80)
        {
            Steer(g, care);
            if (++frames > 10) worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            if (attempt == 1 && shot < 3 && g.Clock > 1.5f + shot * 3) ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{n + 1}_play{shot++}.png"));
            yield return null;
        }
        Controls.Bot = null;
        Debug.Log($"PLAY level {n + 1} won {g.Won} clock {g.Clock:0.0} lives {g.LivesLeft} fps {frames / (Time.realtimeSinceStartup - began):0} worst_ms {worst * 1000:0}");
        yield return new WaitForSecondsRealtime(1.8f);
    }

    static IEnumerator Lose()
    {
        var g = Game.Current;
        for (float t = 0; !g.Over && t < 60; t += Time.unscaledDeltaTime)
        {
            var way = g.Dangers.First() - g.Hero;
            Controls.Bot = Vector2.ClampMagnitude(new Vector2(way.x, way.z), 1);
            yield return null;
        }
        Controls.Bot = null;
        yield return new WaitForSecondsRealtime(1.5f);
    }

    // Goes to the nearest crystal, leans away from danger, dashes when a ball is close.
    public static void Steer(Game g, float care)
    {
        var goal = g.CrystalsLeft.OrderBy(c => (c - g.Hero).sqrMagnitude).FirstOrDefault();
        var way = goal - g.Hero;
        way.y = 0;
        way.Normalize();
        foreach (var rock in g.Level.Rocks)
        {
            var off = g.Hero - new Vector3(rock.X, 0, rock.Z);
            if (off.magnitude > rock.Size + 1.3f || Vector3.Dot(way, off) > 0) continue;
            var along = Vector3.Cross(Vector3.up, off.normalized);          // go round it on the shorter side
            way = along * (Vector3.Dot(along, way) >= 0 ? 1 : -1) + off.normalized * 0.15f;
        }
        bool close = false;
        foreach (var b in g.Dangers)
        {
            var off = g.Hero - b;
            off.y = 0;
            if (off.magnitude < care) way += off.normalized * (care + 0.2f - off.magnitude) * 1.3f;
            if (off.magnitude < 1.9f) close = true;
        }
        foreach (var trap in g.Level.Traps)
        {
            bool soon = Rules.Thorns(trap, g.Clock) > 0 || Rules.Thorns(trap, g.Clock + 0.35f) > 0;
            var off = g.Hero - new Vector3(trap.X, 0, trap.Z);
            if (soon && off.magnitude < 2.2f) way += off.normalized * (2.6f - off.magnitude) * 2.5f;
        }
        Controls.Bot = Vector2.ClampMagnitude(new Vector2(way.x, way.z), 1);
        if (close && g.CanDash) Controls.BotDash = true;
    }

    IEnumerator Shot(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
        yield return new WaitForSecondsRealtime(0.3f);
    }

    static IEnumerator Click(Vector2 at)
    {
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at }.WithButton(MouseButton.Left));
        yield return new WaitForSecondsRealtime(0.1f);
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at });
        yield return new WaitForSecondsRealtime(0.2f);
    }

    static IEnumerator Press(Key key, float wait = 0.2f)
    {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
        yield return new WaitForSecondsRealtime(0.1f);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        yield return new WaitForSecondsRealtime(wait);
    }
}
