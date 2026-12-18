using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// "Crystals.exe -trailer <folder> [shot ...]": films vertical shots for the advert, frame by frame, then quits. Players never see it.
public partial class Game
{
    const int FilmW = 1440, FilmH = 2560, FilmFps = 240;     // made smaller in the edit, which smooths the edges
    const int Steps = 8, Shutter = 5;                           // 8 moments per saved frame (30 a second), 5 of them blended: motion blur
    const float Beat = 0.4f;                                 // 150 beats a minute; crystals are picked on the beat
    static bool filming;
    static string filmFolder;
    static string[] filmOnly;

    Camera eye;
    Light fill;
    Vector3 eyeAt, eyeLook;
    float eyeLens, eyeRoll, eyeShake;
    Vector3? eyeFocus;                                       // what is sharp; the fox when empty
    DepthOfField blur;
    Material adder;
    RenderTexture sum;

    static void FilmIfAsked()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-trailer");
        if (i < 0 || i + 1 >= args.Length) return;
        filming = SelfCheck.Running = true;                  // the bot's own save, never the player's
        filmFolder = args[i + 1];
        int b = Array.IndexOf(args, "-beat");
        if (b > 0) { B = float.Parse(args[b + 1], System.Globalization.CultureInfo.InvariantCulture); Preroll = 0.25f; }
        filmOnly = args.Skip(i + 2).TakeWhile(a => !a.StartsWith("-")).ToArray();
    }

    IEnumerator Film()
    {
        UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
        Application.runInBackground = true;
        eye = Camera.main;
        eye.GetComponent<CinemachineBrain>().enabled = false;
        eye.targetTexture = new RenderTexture(FilmW, FilmH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        fill = new GameObject("Fill").AddComponent<Light>();     // a soft lamp beside the lens, for close faces
        fill.transform.SetParent(eye.transform, false);
        fill.transform.localPosition = new Vector3(-1.2f, 0.8f, 0);
        fill.color = Palette.HeroLight;
        fill.range = 8;
        adder = new Material(Resources.Load<Shader>("FilmAdd"));
        adder.SetFloat("_Part", 1f / Shutter);
        sum = new RenderTexture(FilmW, FilmH, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        var lens = new GameObject("Lens").AddComponent<Volume>();
        lens.priority = 50;
        lens.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        blur = lens.profile.Add<DepthOfField>();
        blur.mode.Override(DepthOfFieldMode.Bokeh);
        blur.focalLength.Override(65);
        blur.aperture.Override(2.8f);
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        Time.captureFramerate = FilmFps;
        yield return Second();
        yield return Third();
        Vector3 ahead = Vector3.forward, right = Vector3.right;

        // 1. Behind the running fox; a crystal on every beat.
        yield return Shot("chase", 0, 4 * Beat, new Vector3(-1, 0, -9), () =>
        {
            for (int i = 0; i < 4; i++) Put(i, new Vector3(-1 + Mathf.Sin((i + 1) * 1.3f) * 0.7f, 0, Along(-9, i + 1)));
            SetBall(0, new Vector3(-4.2f, 0, 3), new Vector3(0.4f, 0, -1));
            SetBall(1, new Vector3(3.4f, 0, 5), new Vector3(-0.3f, 0, -1));
            fill.intensity = 2;
        }, t =>
        {
            Controls.Bot = new Vector2(Mathf.Cos(t * 6) * 0.22f, 1);
            Look(hero.position + new Vector3(0.7f - 0.5f * t, 1.15f + 0.25f * t, -3.3f), hero.position + new Vector3(0, 0.9f, 3), 62, Mathf.Sin(t * 6) * 2.5f, 0.03f);
        });

        // 2. The face of the fox, the camera runs away from it.
        yield return Shot("face", 0, 2 * Beat, new Vector3(2, 0, 7), () => { Clear(); fill.intensity = 5; }, t =>
        {
            Controls.Bot = new Vector2(-0.12f, -1);
            Look(hero.position + new Vector3(-0.9f + 0.7f * t, 0.75f, -2.5f + 0.3f * t), hero.position + new Vector3(0, 0.95f, -0.3f), 46, -4 + 5 * t, 0.025f);
        });

        // 3. Low beside a crystal, the fox takes it on the beat.
        yield return Shot("crystal", 0, 2 * Beat, new Vector3(0, 0, 4.9f), () =>
        {
            Clear();
            Put(0, new Vector3(0, 0, 4.9f - 1.1f - 7 * (Beat + Preroll)));
            Put(1, new Vector3(-2.6f, 0, 4));
            Put(2, new Vector3(2.4f, 0, 5.5f));
            fill.intensity = 2;
        }, t =>
        {
            Controls.Bot = new Vector2(0, -1);
            Look(new Vector3(1.5f - 0.5f * t, 0.65f, -4.1f), new Vector3(0, 1.0f, 0), 50, 3, 0.015f);
        });

        // 4. Thorns strike right behind the tail.
        yield return Shot("thorns", 2, 2 * Beat, new Vector3(-5, 0, 2.6f), () =>
        {
            Clear();
            for (int i = 0; i < balls.Count; i++) SetBall(i, new Vector3(0, 0, 90), Vector3.zero);
            time = level.Seconds - (1.8f - Beat - Preroll);          // the strike comes on the second beat
            fill.intensity = 2;
        }, t =>
        {
            Controls.Bot = new Vector2(0, 1);
            Look(new Vector3(-3.5f, 0.45f, 1.7f + 0.3f * t), new Vector3(-5, 0.75f, 5.1f), 54, -5, t > Beat ? 0.10f * (1 - (t - Beat) / Beat) : 0.01f);
        });

        // 5. Straight into the rolling balls.
        yield return Shot("balls", 1, 2 * Beat, new Vector3(0, 0, -9), () =>
        {
            Clear();
            for (int i = 0; i < balls.Count; i++) SetBall(i, new Vector3(new[] { -1.5f, 1.6f, -0.2f }[i % 3], 0, new[] { -1.6f, 0.6f, 4.6f }[i % 3]), Vector3.back);
            fill.intensity = 2;
        }, t =>
        {
            Controls.Bot = new Vector2(Mathf.Cos(t * 7.8f) * 0.35f, 1);
            Look(hero.position + new Vector3(-0.8f + t, 0.85f, -2.6f), hero.position + new Vector3(0, 1.0f, 4), 66, 4 * Mathf.Cos(t * 7.8f), 0.04f);
        }, rocks: false);

        // 6. The hunter at the fox's back.
        yield return Shot("hunter", 3, 2 * Beat, new Vector3(0, 0, 3), () => { Clear(); hunters[0].position = new Vector3(0.5f, 0.75f, 5.3f); fill.intensity = 4; }, t =>
        {
            Controls.Bot = new Vector2(0, -0.62f);
            Look(hero.position + new Vector3(0.9f - 0.3f * t, 0.55f, -2.3f), hero.position + new Vector3(0.15f, 1.05f, 0.8f), 54, -5, 0.03f);
            hunters[0].position = Vector3.MoveTowards(hunters[0].position, hero.position + new Vector3(0.45f, 0.75f, 1.7f), 0.8f / FilmFps);
        });

        // 7. All five levels from above.
        for (int n = 0; n < 5; n++)
        {
            int number = n;
            yield return Shot("level" + (n + 1), n, (n == 4 ? 2 : 1) * Beat, new Vector3(-2, 0, -2), () => fill.intensity = 0, t =>
            {
                SelfCheck.Steer(this, 2.5f);
                Controls.BotDash = false;
                Look(new Vector3(0, 27 - 6 * t, -19.5f + 4 * t), new Vector3(0, 0, -0.5f), 52, (number % 2 == 0 ? 1 : -1) * (5 - 8 * t), 0);
            }, far: true);
        }

        // 8. Bullet time: the dash goes right through a ball.
        yield return Shot("dash", 4, 4 * Beat, new Vector3(-6.5f, 0, 1.2f), () => { Clear(); fill.intensity = 3; }, t =>
        {
            const float hit = 1.5f * Beat;
            Controls.Bot = new Vector2(1, 0);
            Time.timeScale = t < hit ? 1 : t < hit + 0.85f ? 0.13f : 1;
            if (t < hit) SetBall(0, hero.position + right * (2.1f + (hit - t) * 11), Vector3.left);
            if (t >= hit && t < hit + 1.01f / FilmFps) Controls.BotDash = true;
            float k = Mathf.SmoothStep(0, 1, (t - hit + 0.1f) / 1.0f), angle = Mathf.Lerp(-80, -152, k) * Mathf.Deg2Rad;
            var focus = hero.position + right * Mathf.Lerp(1.1f, 0.3f, k) + Vector3.up * 0.85f;
            Look(focus + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Mathf.Lerp(4.4f, 3.5f, k) + Vector3.up * 0.35f, focus, 52, Mathf.Lerp(0, -7, k), 0.01f);
        }, rocks: false);
        Time.timeScale = 1;

        // 9. Level five, everything at once.
        yield return Shot("chaos", 4, 4 * Beat, new Vector3(0, 0, -7.5f), () =>
        {
            for (int i = 0; i < 4; i++) Put(i, new Vector3(Mathf.Sin((i + 1) * 1.1f) * 1.2f, 0, Along(-7.5f, i + 1)));
            for (int i = 0; i < balls.Count; i++) SetBall(i, new Vector3(new[] { -2.4f, 2.2f, -3.2f, 3 }[i], 0, new[] { -1, 1.5f, 5, 7 }[i]), new Vector3(i % 2 == 0 ? 0.35f : -0.35f, 0, -1));
            hunters[0].position = new Vector3(-1.5f, 0.75f, -9.2f);
            fill.intensity = 2;
        }, t =>
        {
            Controls.Bot = new Vector2(Mathf.Cos(t * 4.5f) * 0.4f, 1);
            Look(hero.position + new Vector3(Mathf.Lerp(2.6f, -1.6f, t / 1.6f), 2.5f, -4.4f), hero.position + new Vector3(0, 0.7f, 2.2f), 62, Mathf.Lerp(-5, 5, t / 1.6f), 0.05f);
        }, rocks: false);

        // 10. Poster: the happy fox under the moon.
        yield return Shot("title", 0, 6 * Beat + 0.1f, new Vector3(0, 0, 0), () =>
        {
            for (int i = 0; i < crystals.Count; i++)
            {
                float a = (i - 5.5f) / 12 * 5.2f + Mathf.PI / 2, r = i % 2 == 0 ? 2.6f : 3.8f;
                Put(i, i == 5 || i == 6 ? new Vector3(0, 0, 60) : new Vector3(Mathf.Cos(a) * r * 0.72f, 0, Mathf.Sin(a) * r));
            }
            SetBall(0, new Vector3(0, 0, 90), Vector3.zero);
            SetBall(1, new Vector3(0, 0, 90), Vector3.zero);
            state = GameState.Ended;
            won = true;
            hero.rotation = Quaternion.Euler(0, 172, 0);
            fill.intensity = 5;
        }, t =>
        {
            if (Mathf.Abs(t - 0.05f) < 0.01f) Burst(Vector3.up, 46, 7, 0.32f, 1.4f, Palette.Accent, Palette.Lantern, Palette.Hero);
            Look(new Vector3(1.25f - 0.12f * t, 0.75f, -5.7f + 0.35f * t), new Vector3(-0.15f, 2.25f, 0), 60, 0, 0.008f);
        });
        Debug.Log("FILM_DONE");
        Application.Quit();
    }

    // The second advert, "it gets worse": 130 beats a minute.
    // "-beat 0.49185" films the same shots, and the ones of Third(), for another tempo.
    static float B = 6 / 13f;
    IEnumerator Second()
    {
        Vector3 right = Vector3.right, up = Vector3.up;

        yield return Shot("run", 4, 4 * B, new Vector3(0, 0, 8.6f), () => { Clear(); fill.intensity = 4; }, t =>
        {
            Controls.Bot = new Vector2(Mathf.Sin(t * 5) * 0.2f, -1);
            var at = hero.position;
            float near = Mathf.Lerp(1.6f, 0, t / 1.85f);
            SetBall(0, at + new Vector3(-1.5f + 0.2f * Mathf.Sin(t * 7), 0, 2.3f + near), Vector3.back);
            SetBall(1, at + new Vector3(1.7f, 0, 3.4f + near + 0.3f * Mathf.Sin(t * 5)), Vector3.back);
            SetBall(2, at + new Vector3(-2.9f, 0, 4.6f + near), Vector3.back);
            SetBall(3, at + new Vector3(3.2f, 0, 5.6f + near), Vector3.back);
            hunters[0].position = at + new Vector3(0.25f, 0.75f, 4.6f + near * 2);
            Look(at + new Vector3(0.9f - 0.9f * t, 0.6f, -3.4f + 0.4f * t), at + new Vector3(0, 1.15f, 1), 62, Mathf.Sin(t * 5) * 4, 0.05f);
        }, rocks: false);

        yield return Shot("lv1", 0, 4 * B, new Vector3(-8.4f, 0, 0.5f), () =>
        {
            Clear();
            for (int i = 0; i < 4; i++) Put(i, new Vector3(-8.4f + 1.1f + 7 * (Preroll + (i + 1) * B), 0, 0.5f));
            SetBall(0, new Vector3(-3, 0, 7), right); SetBall(1, new Vector3(4, 0, 8), -right);
            fill.intensity = 3;
        }, t =>
        {
            Controls.Bot = new Vector2(1, 0);
            Look(hero.position + new Vector3(1.8f - 0.5f * t, 0.9f, -4.0f + 0.3f * t), hero.position + new Vector3(0.7f, 1.15f, 0), 56, -2, 0.02f);
        });

        yield return Shot("lv2", 1, 4 * B, new Vector3(1.9f, 0, -9), () => { Clear(); SetBall(2, new Vector3(-8, 0, 0), right); fill.intensity = 3; }, t =>
        {
            Controls.Bot = new Vector2(Mathf.Cos(t * 5) * 0.2f, 1);
            SetBall(0, new Vector3(1.9f + (1.28f - t) * 6, 0, 0.9f), -right);       // just behind the tail
            SetBall(1, new Vector3(1.9f - (1.12f - t) * 6, 0, 4.3f), right);        // just in front of the nose
            Look(hero.position + new Vector3(-1.5f + 0.8f * t, 1.9f, -3.7f), hero.position + new Vector3(0.2f, 0.8f, 2.4f), 62, Mathf.Cos(t * 5) * 4, 0.04f);
        });

        yield return Shot("lv3", 2, 4 * B, new Vector3(-5.2f, 0, 7.6f), () =>
        {
            Clear();
            for (int i = 0; i < balls.Count; i++) SetBall(i, new Vector3(0, 0, 90), Vector3.zero);
            time = level.Seconds - 1.585f + Preroll;                   // strikes behind the fox at 0.21 s and, on the fourth beat, at 1.61 s
            fill.intensity = 4;
        }, t =>
        {
            Controls.Bot = new Vector2(0, -1);
            var lens3 = hero.position + new Vector3(1.0f - 0.5f * t, 0.6f, -3.3f + 0.2f * t);
            lens3.z = Mathf.Max(lens3.z, -9.2f);                  // stays inside the wall
            Look(lens3, hero.position + new Vector3(0, 1.05f, 1), 58, 5 - 5 * t, 0.04f);
        });

        yield return Shot("lv4", 3, 4 * B, new Vector3(0, 0, -5.4f), () => { Clear(); for (int i = 0; i < 2; i++) SetBall(i, new Vector3(i * 8 - 4, 0, 7.5f), right); fill.intensity = 3; }, t =>
        {
            Controls.Bot = new Vector2(Mathf.Cos(t * 4.5f) * 0.4f, 0.78f);
            var at = hero.position + new Vector3(-0.5f * Mathf.Cos(t * 4.5f), 0.75f, -Mathf.Lerp(3.6f, 1.75f, t / 1.85f));
            hunters[0].position = at;
            Look(at + new Vector3(0.9f - 0.2f * t, 1.15f, -2.45f), at + new Vector3(0.45f, 0.25f, 2.4f), 64, Mathf.Sin(t * 4.5f) * 5, 0.05f);
        });

        yield return Shot("lv5a", 4, 2 * B, new Vector3(-7.5f, 0, -0.5f), () => { Clear(); fill.intensity = 3; }, t =>
        {
            Controls.Bot = new Vector2(1, Mathf.Cos(t * 7) * 0.4f);
            for (int i = 0; i < 4; i++) SetBall(i, new Vector3(-3.4f + i * 2.6f, 0, (i % 2 == 0 ? 1 : -1) * (2.4f - 5.8f * (t - i * 0.27f) - 1.2f)), i % 2 == 0 ? Vector3.back : Vector3.forward);
            hunters[0].position = hero.position + new Vector3(-2.2f, 0.75f, 0);
            Look(hero.position + new Vector3(-2.9f, 1.5f, -2.9f + t), hero.position + new Vector3(1.6f, 0.7f, 0.2f), 66, -7 + 8 * t, 0.07f);
        }, rocks: false);

        yield return Shot("lv5b", 4, 2 * B, new Vector3(0, 0, -3), () => fill.intensity = 0, t =>
        {
            SelfCheck.Steer(this, 2.5f);
            Controls.BotDash = false;
            float turn = (-60 + 110 * t) * Mathf.Deg2Rad, away = 13 - 6 * t;
            Look(hero.position + new Vector3(Mathf.Sin(turn) * away * 0.6f, away, -Mathf.Cos(turn) * away * 0.6f), hero.position, 56, 0, 0.03f);
        });

        // The fox bursts out of a ball, straight at the lens.
        yield return Shot("dash2", 4, 4 * B, new Vector3(0.5f, 0, 7.2f), () => { Clear(); time = level.Seconds - 2; hunters[0].position = new Vector3(0, 0.75f, 60); for (int i = 1; i < 4; i++) SetBall(i, new Vector3(0, 0, 90), Vector3.zero); fill.intensity = 4; }, t =>
        {
            const float slow = 0.95f;
            float hit = 1.5f * B;
            Controls.Bot = new Vector2(0, -1);
            Time.timeScale = t < hit ? 1 : t < hit + slow ? 0.14f : 0.6f;
            if (t < hit) SetBall(0, hero.position + Vector3.back * (1.9f + (hit - t) * 9), Vector3.forward);
            if (t >= hit && t < hit + 1.01f / FilmFps) Controls.BotDash = true;
            float k = Mathf.SmoothStep(0, 1, (t - hit) / slow);
            var focus = hero.position + Vector3.back * Mathf.Lerp(0.8f, 0.1f, k);
            Look(focus + new Vector3(Mathf.Lerp(-1.6f, 1.5f, k), Mathf.Lerp(1.1f, 0.5f, k), Mathf.Lerp(-4.6f, -3.1f, k)), focus + up * 0.95f, 56, Mathf.Lerp(8, -6, k), 0.015f);
        }, rocks: false);
        Time.timeScale = 1;

        // One crystal left, and a ball that comes a moment earlier.
        yield return Shot("last", 4, 4 * B, new Vector3(0, 0, 7.15f), () => { Clear(); Put(0, new Vector3(0, 0, -5)); time = level.Seconds - 2; hunters[0].position = new Vector3(0, 0.75f, 60); for (int i = 1; i < 4; i++) SetBall(i, new Vector3(0, 0, 90), Vector3.zero); fill.intensity = 4; }, t =>
        {
            Controls.Bot = new Vector2(0, -1);
            Time.timeScale = t < 0.9f ? 1 : 0.25f;
            float left = t < 0.9f ? 0.9f - t + 0.2365f : (1.846f - t) * 0.25f;
            SetBall(0, new Vector3(0.95f + 7 * left, 0, -3.7f), -right);
            float k = Mathf.SmoothStep(0, 1, t / 1.0f);
            Look(Vector3.Lerp(new Vector3(-1.1f, 0.65f, -9.2f), new Vector3(-3.3f, 0.8f, -7.0f), k), Vector3.Lerp(new Vector3(0.1f, 1.2f, -4), new Vector3(0.15f, 1.15f, -4.1f), k), 56, -4 * k, 0.01f);
        }, rocks: false);
        Time.timeScale = 1;

        yield return Shot("title2", 4, 6 * B, Vector3.zero, () =>
        {
            for (int i = 0; i < crystals.Count; i++)
            {
                float a = i / 12f * Mathf.PI * 2, r = i % 2 == 0 ? 3.2f : 4.3f;
                Put(i, new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r + 1.6f));
            }
            Put(8, new Vector3(0, 0, 60)); Put(9, new Vector3(0, 0, 60)); Put(10, new Vector3(0, 0, 60));
            hunters[0].position = new Vector3(0, 0.75f, 60);
            for (int i = 0; i < 4; i++) SetBall(i, new Vector3(0, 0, 90), Vector3.zero);
            state = GameState.Ended;
            won = true;
            hero.rotation = Quaternion.Euler(0, 180, 0);
            fill.intensity = 5;
        }, t =>
        {
            float a = (-18 + 12 * t) * Mathf.Deg2Rad;
            Look(new Vector3(Mathf.Sin(a) * 3.9f, 0.6f, -Mathf.Cos(a) * 3.9f), new Vector3(0, 1.7f, 0), 58, 0, 0.008f);
        }, rocks: false);
    }

    // The third advert, 30 seconds: only its own shots, the rest come from Second() and Film().
    IEnumerator Third()
    {
        void Away(int from = 0)
        {
            foreach (var ball in balls.Skip(from).Concat(hunters)) ball.gameObject.SetActive(false);   // moving them away is not enough: the walls bring them back
        }

        // Alone under the moon.
        yield return Shot("calm", 0, 4 * B, new Vector3(0, 0, -2), () => { Clear(); Away(); hero.rotation = Quaternion.Euler(0, -48, 0); fill.intensity = 1.2f; }, t =>
        {
            Controls.Bot = Vector2.zero;
            Look(hero.position + new Vector3(0.9f - 0.2f * t, 0.65f, -5.6f + 0.8f * t), hero.position + new Vector3(-0.5f, 2.3f, 0), 54, 0, 0.006f);
        });

        // From the sky down to the running fox.
        yield return Shot("reveal", 0, 4 * B, new Vector3(0, 0, -9), () => { fill.intensity = 2; SetBall(0, new Vector3(-5, 0, 4), new Vector3(0.6f, 0, -0.8f)); SetBall(1, new Vector3(5, 0, 1), new Vector3(-0.6f, 0, 0.8f)); }, t =>
        {
            Controls.Bot = new Vector2(Mathf.Cos(t * 4) * 0.15f, 1);
            float k = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / (4 * B)), 3);
            Look(Vector3.Lerp(new Vector3(5, 17, -24), hero.position + new Vector3(0.6f, 1.2f, -3.6f), k), Vector3.Lerp(new Vector3(-1, 4, 6), hero.position + new Vector3(0, 0.95f, 2), k), Mathf.Lerp(50, 64, k), Mathf.Lerp(12, 0, k), 0.02f);
        }, far: true);

        // This time the last crystal is reached: the ball only grazes the tail.
        const float slow = 0.3f;
        yield return Shot("last2", 4, 4 * B, new Vector3(0, 0, 3), () => { Clear(); Away(1); Put(0, new Vector3(0, 0, 3 - 7 * (Preroll + slow * 4 * B) - 1.2f)); time = level.Seconds - 2; fill.intensity = 4; }, t =>
        {
            Controls.Bot = new Vector2(0, -1);
            Time.timeScale = t < 0 ? 1 : slow;
            SetBall(0, new Vector3(9 * slow * (1.45f - t), 0, -0.2f), Vector3.left);
            float k = Mathf.SmoothStep(0, 1, t / (4 * B));
            Look(hero.position + Vector3.Lerp(new Vector3(-1.2f, 0.75f, -4.4f), new Vector3(-3.4f, 0.8f, -2.2f), k), hero.position + new Vector3(0, 1.1f, Mathf.Lerp(0.2f, -0.9f, k)), 56, Mathf.Lerp(4, -5, k), 0.008f);
        }, rocks: false);
        Time.timeScale = 1;

        yield return Shot("win", 4, 4 * B, Vector3.zero, () =>
        {
            Ring(3.4f);
            Away();
            state = GameState.Ended;
            won = true;
            hero.rotation = Quaternion.Euler(0, 200, 0);
            fill.intensity = 4;
        }, t =>
        {
            foreach (float at in new[] { 0.01f, B, 2 * B, 3 * B })
                if (Mathf.Abs(t - at) < 0.49f / FilmFps) Burst(Vector3.up, 40, 7, 0.3f, 1.3f, Palette.Accent, Palette.Lantern, Palette.Hero);
            float a = (-62 + 50 * t) * Mathf.Deg2Rad;
            Look(new Vector3(Mathf.Sin(a) * 4.2f, 0.5f + 0.5f * t, -Mathf.Cos(a) * 4.2f), new Vector3(0, 1.5f, 0), 60, 6 - 6 * t, 0.02f);
        }, rocks: false);

        // Between two rows of crystals, towards the moon.
        yield return Shot("moonrun", 0, 4 * B, new Vector3(0, 0, -6.4f), () =>
        {
            Away();
            for (int i = 0; i < 12; i++) Put(i, new Vector3(i % 2 == 0 ? -2.1f : 2.1f, 0, -3.6f + i / 2 * 2.4f));
            fill.intensity = 2;
        }, t =>
        {
            Controls.Bot = new Vector2(0, 1);
            Look(hero.position + new Vector3(-0.5f + 0.5f * t, 0.55f, -3.7f + 0.2f * t), hero.position + new Vector3(0, 1.75f, 2), 64, -3 + 3 * t, 0.03f);
        });

        yield return Shot("title3", 0, 9 * B, Vector3.zero, () =>
        {
            Ring(3.0f);
            Away();
            state = GameState.Ended;
            won = true;
            hero.rotation = Quaternion.Euler(0, 180, 0);
            fill.intensity = 5;
        }, t =>
        {
            if (Mathf.Abs(t - 0.01f) < 0.49f / FilmFps) Burst(Vector3.up, 46, 7, 0.32f, 1.4f, Palette.Accent, Palette.Lantern, Palette.Hero);
            float a = (14 - 5 * t) * Mathf.Deg2Rad;
            Look(new Vector3(Mathf.Sin(a) * 4.4f, 0.7f, -Mathf.Cos(a) * 4.4f), new Vector3(0, 1.85f, 0), 58, 0, 0.006f);
        });
    }

    // Half a circle of crystals behind the fox.
    void Ring(float size)
    {
        for (int i = 0; i < crystals.Count; i++)
        {
            float a = Mathf.Lerp(-0.02f, 1.02f, i / 11f) * Mathf.PI;
            Put(i, new Vector3(Mathf.Cos(a) * size * 1.1f, 0, Mathf.Sin(a) * size + (i % 2) * 0.9f));
        }
    }

    static float Preroll = 0.4f;                              // not saved: the run animation and the sparks get going
    static float Along(float start, int beat) => start + 1.1f + 7 * (Preroll + beat * Beat);

    void Put(int i, Vector3 at) => crystals[i].position = at;
    void Clear() { foreach (var c in crystals) c.position = new Vector3(0, 0, 200); }
    void SetBall(int i, Vector3 at, Vector3 way) { at.y = 0.75f; balls[i].position = at; ways[i] = way; }

    void Look(Vector3 at, Vector3 target, float lens, float roll, float hand)
    {
        (eyeAt, eyeLook, eyeLens, eyeRoll, eyeShake) = (at, target, lens, roll, hand);
    }

    IEnumerator Shot(string name, int number, float seconds, Vector3 start, Action set, Action<float> act, bool rocks = true, bool far = false)
    {
        if (filmOnly.Length > 0 && !filmOnly.Contains(name)) yield break;
        Choose(number);
        if (!rocks) level = new Level { Name = level.Name, Seconds = level.Seconds, BallSpeed = level.BallSpeed, HunterSpeed = level.HunterSpeed, Moon = level.Moon, Crystals = level.Crystals, Traps = level.Traps };
        if (!rocks) foreach (Transform thing in things) if (thing.name == "Rock") thing.gameObject.SetActive(false);
        Show(GameState.Playing);
        won = false;
        dashLeft = dashWait = safe = 0;
        Time.timeScale = 1;
        hero.position = start;
        RenderSettings.fogStartDistance = far ? 60 : 24;
        RenderSettings.fogEndDistance = far ? 120 : 46;
        set();
        sparks.Clear();
        Directory.CreateDirectory(Path.Combine(filmFolder, name));
        var picture = new Texture2D(FilmW, FilmH, TextureFormat.RGB24, false);
        int before = Mathf.RoundToInt(Preroll * FilmFps), count = Mathf.CeilToInt(seconds * FilmFps / Steps) * Steps;
        int all = eye.cullingMask;
        blur.active = !far;
        for (int f = -before; f < count; f++)
        {
            float t = f / (float)FilmFps;
            act(t);                                          // the fox obeys in the next Update, the lens is set after it
            yield return null;
            act(t);
            Controls.BotDash = Controls.BotDash && f < 0;
            body.localScale = Vector3.one * FoxSize;         // no hop on a pickup: it doubles the fox in a blended frame
            float n = t * 9;
            eye.fieldOfView = eyeLens;
            eye.transform.position = eyeAt + eyeShake * new Vector3(Mathf.PerlinNoise(n, 1) - 0.5f, Mathf.PerlinNoise(n, 5) - 0.5f, 0) * 2;
            eye.transform.rotation = Quaternion.LookRotation(eyeLook - eye.transform.position) * Quaternion.Euler(0, 0, eyeRoll);
            blur.focusDistance.Override(Vector3.Dot((eyeFocus ?? hero.position + Vector3.up) - eye.transform.position, eye.transform.forward));
            int part = f < 0 ? Steps : f % Steps;
            eye.cullingMask = f >= 0 && part < Shutter ? all : 0;
            yield return new WaitForEndOfFrame();
            if (f < 0 || part >= Shutter) continue;
            if (part == 0) { RenderTexture.active = sum; GL.Clear(false, true, Color.clear); }
            Graphics.Blit(eye.targetTexture, sum, adder);
            if (part < Shutter - 1) continue;
            var ready = RenderTexture.GetTemporary(FilmW, FilmH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(sum, ready);
            RenderTexture.active = ready;
            picture.ReadPixels(new Rect(0, 0, FilmW, FilmH), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(ready);
            File.WriteAllBytes(Path.Combine(filmFolder, name, $"{f / Steps:0000}.jpg"), picture.EncodeToJPG(94));
        }
        Destroy(picture);
        eye.cullingMask = all;
        eyeFocus = null;
        Debug.Log($"FILM {name} {count / Steps}");
    }
}
