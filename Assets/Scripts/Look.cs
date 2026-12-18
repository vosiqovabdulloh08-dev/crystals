using System;
using System.Collections;
using UnityEngine;

// Style: night courtyard in the woods; everything worth collecting glows.
// Mood: dim cool moon, warm lanterns in the corners, mint crystals are the accent.
public static class Palette
{
    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    public static readonly Color Floor = Hex("#34456B"), Wall = Hex("#55659A"),
        Hero = Hex("#F08A3C"), HeroLight = Hex("#FFE6C4"), Danger = Hex("#E8385A"), Shadow = Hex("#10162A"),
        Accent = Hex("#62F5CF"), Lantern = Hex("#FFB45E"), Text = Hex("#EAF2FF"), Hunter = Hex("#A06BFF"), Night = Hex("#1A2747");
}

public static class Ease
{
    public static float OutCubic(float t) => 1 - Mathf.Pow(1 - t, 3);
    public static float OutBack(float t) { const float c = 1.70158f; t -= 1; return 1 + (c + 1) * t * t * t + c * t * t; }
    public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease, bool unscaled = true)
    {
        for (float t = 0; t < 1; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / duration) { apply(ease(t)); yield return null; }
        apply(1);
    }
}
