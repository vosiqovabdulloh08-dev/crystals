using System;
using UnityEngine;
using Random = UnityEngine.Random;

// Music, steps, hit and click are free files (see CREDITS.md); the other sounds are made from formulas.
public partial class Game
{
    AudioSource sound, music;
    AudioClip pick, hurt, foot, whoosh, ding, winSting, loseSting, click;
    float musicVolume, soundVolume;

    static AudioClip Clip(float length, Func<float, float> wave)
    {
        int n = (int)(44100 * length);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / 44100f;
            data[i] = wave(t) * Mathf.Clamp01(Mathf.Min(t, length - t) / 0.005f);     // soft edges, or it clicks
        }
        var clip = AudioClip.Create("clip", n, 1, 44100, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Sine(float hz, float t) => Mathf.Sin(t * hz * Mathf.PI * 2);

    static AudioClip Notes(float[] hz, float each) => Clip(each * hz.Length + 0.35f, t =>
    {
        float sum = 0;
        for (int i = 0; i < hz.Length; i++)
        {
            float own = t - i * each;
            if (own > 0) sum += (Sine(hz[i], own) + 0.3f * Sine(hz[i] * 2, own)) * Mathf.Exp(-own * 6) * Mathf.Clamp01(own / 0.005f);
        }
        return sum * 0.3f;
    });

    static AudioClip Sound(string name) => Resources.Load<AudioClip>("Sounds/" + name);

    void BuildSound()
    {
        musicVolume = Save.Volume("music", 0.6f);
        soundVolume = Save.Volume("sound", 0.8f);
        sound = gameObject.AddComponent<AudioSource>();
        music = gameObject.AddComponent<AudioSource>();
        var noise = new System.Random(3);
        float Hiss() => (float)noise.NextDouble() * 2 - 1;
        float low = 0;
        pick = Clip(0.14f, t => Mathf.Sin(Mathf.PI * 2 * (880 * t + 2400 * t * t)) * Mathf.Exp(-t * 18) * 0.5f);
        whoosh = Clip(0.22f, t => { low = Mathf.Lerp(low, Hiss(), 0.1f + t * 1.6f); return low * Mathf.Sin(Mathf.PI * t / 0.22f) * 0.7f; });
        ding = Notes(new[] { 784f, 1175f }, 0.09f);
        winSting = Notes(new[] { 523f, 659f, 784f, 1047f }, 0.12f);
        loseSting = Notes(new[] { 392f, 330f, 262f }, 0.18f);
        hurt = Sound("impactPunch_medium_000");
        foot = Sound("footstep_concrete_000");
        click = Sound("click_001");
        music.clip = Sound("prairie_nights");
        music.loop = true;
        music.Play();
    }

    void Say(AudioClip clip, float pitchSpread = 0, float loud = 1)
    {
        sound.pitch = 1 + Random.Range(-pitchSpread, pitchSpread);
        sound.PlayOneShot(clip, soundVolume * loud);
    }
}
