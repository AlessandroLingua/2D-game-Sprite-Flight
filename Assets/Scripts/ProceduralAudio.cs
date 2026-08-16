using UnityEngine;

/// <summary>
/// Small arcade-style synthesiser. Builds AudioClips at runtime so the game can
/// have a full sound palette without importing (or wiring up) extra audio files.
/// Clips are generated once and cached.
/// </summary>
public static class ProceduralAudio
{
    const int SampleRate = 44100;

    public enum Wave { Sine, Square, Saw, Triangle }

    static AudioClip thruster, pickup, waveClear, rockBreak, shieldHit, extraLife, uiClick, uiHover, warning;

    public static AudioClip Thruster => thruster != null ? thruster : thruster = BuildThruster();
    public static AudioClip Pickup => pickup != null ? pickup : pickup = BuildPickup();
    public static AudioClip WaveClear => waveClear != null ? waveClear : waveClear = BuildWaveClear();
    public static AudioClip RockBreak => rockBreak != null ? rockBreak : rockBreak = BuildRockBreak();
    public static AudioClip ShieldHit => shieldHit != null ? shieldHit : shieldHit = BuildShieldHit();
    public static AudioClip ExtraLife => extraLife != null ? extraLife : extraLife = BuildExtraLife();
    public static AudioClip UiClick => uiClick != null ? uiClick : uiClick = BuildUiClick();
    public static AudioClip UiHover => uiHover != null ? uiHover : uiHover = BuildUiHover();
    public static AudioClip Warning => warning != null ? warning : warning = BuildWarning();

    // ---------------------------------------------------------------- instruments

    /// <summary>Seamlessly looping low rumble for the engine.</summary>
    static AudioClip BuildThruster()
    {
        const float seconds = 1f;
        int count = Mathf.RoundToInt(SampleRate * seconds);
        var data = new float[count];

        var rng = new System.Random(1337);
        float lowpass = 0f, lowerpass = 0f;

        for (int i = 0; i < count; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            // Two cascaded one-pole filters turn white noise into a warm rumble.
            lowpass += (white - lowpass) * 0.06f;
            lowerpass += (lowpass - lowerpass) * 0.25f;

            float t = i / (float)SampleRate;
            float body = Mathf.Sin(2f * Mathf.PI * 58f * t) * 0.25f
                       + Mathf.Sin(2f * Mathf.PI * 91f * t) * 0.12f;

            data[i] = Mathf.Clamp(lowerpass * 5.5f + body, -1f, 1f) * 0.55f;
        }

        CrossfadeForLoop(data, Mathf.RoundToInt(SampleRate * 0.08f));
        return Make("sfx_thruster", data);
    }

    static AudioClip BuildPickup()
    {
        var data = new float[Mathf.RoundToInt(SampleRate * 0.34f)];
        AddNote(data, 0.00f, 0.10f, 660f, Wave.Square, 0.30f);
        AddNote(data, 0.08f, 0.10f, 880f, Wave.Square, 0.30f);
        AddNote(data, 0.16f, 0.16f, 1320f, Wave.Square, 0.32f);
        return Make("sfx_pickup", data);
    }

    static AudioClip BuildWaveClear()
    {
        var data = new float[Mathf.RoundToInt(SampleRate * 0.85f)];
        AddNote(data, 0.00f, 0.16f, 523f, Wave.Triangle, 0.34f);
        AddNote(data, 0.11f, 0.16f, 659f, Wave.Triangle, 0.34f);
        AddNote(data, 0.22f, 0.16f, 784f, Wave.Triangle, 0.34f);
        AddNote(data, 0.33f, 0.45f, 1046f, Wave.Triangle, 0.38f);
        AddNote(data, 0.33f, 0.45f, 1568f, Wave.Sine, 0.16f);
        return Make("sfx_wave_clear", data);
    }

    static AudioClip BuildRockBreak()
    {
        const float seconds = 0.36f;
        int count = Mathf.RoundToInt(SampleRate * seconds);
        var data = new float[count];

        var rng = new System.Random(7);
        float lowpass = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)SampleRate;
            float k = t / seconds;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Filter opens then closes again: gives the crunch a bit of shape.
            float cutoff = Mathf.Lerp(0.55f, 0.05f, k);
            lowpass += (white - lowpass) * cutoff;

            float env = Mathf.Exp(-9f * k);
            float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 55f, k) * t) * 0.35f;

            data[i] = Mathf.Clamp((lowpass * 1.6f + thump) * env, -1f, 1f) * 0.75f;
        }

        return Make("sfx_rock_break", data);
    }

    static AudioClip BuildShieldHit()
    {
        const float seconds = 0.42f;
        int count = Mathf.RoundToInt(SampleRate * seconds);
        var data = new float[count];
        float phase = 0f;

        for (int i = 0; i < count; i++)
        {
            float k = i / (float)count;
            float freq = Mathf.Lerp(1400f, 320f, k * k);
            phase += 2f * Mathf.PI * freq / SampleRate;

            float env = Mathf.Exp(-6f * k);
            float shimmer = Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 1.5f) * 0.25f;
            data[i] = Mathf.Clamp(shimmer * env, -1f, 1f) * 0.5f;
        }

        return Make("sfx_shield_hit", data);
    }

    static AudioClip BuildExtraLife()
    {
        var data = new float[Mathf.RoundToInt(SampleRate * 0.7f)];
        AddNote(data, 0.00f, 0.12f, 523f, Wave.Square, 0.26f);
        AddNote(data, 0.09f, 0.12f, 784f, Wave.Square, 0.26f);
        AddNote(data, 0.18f, 0.12f, 1046f, Wave.Square, 0.26f);
        AddNote(data, 0.27f, 0.40f, 1568f, Wave.Square, 0.28f);
        return Make("sfx_extra_life", data);
    }

    static AudioClip BuildUiClick()
    {
        var data = new float[Mathf.RoundToInt(SampleRate * 0.09f)];
        AddNote(data, 0f, 0.08f, 950f, Wave.Square, 0.22f);
        return Make("sfx_ui_click", data);
    }

    static AudioClip BuildUiHover()
    {
        var data = new float[Mathf.RoundToInt(SampleRate * 0.06f)];
        AddNote(data, 0f, 0.05f, 1500f, Wave.Sine, 0.12f);
        return Make("sfx_ui_hover", data);
    }

    static AudioClip BuildWarning()
    {
        var data = new float[Mathf.RoundToInt(SampleRate * 0.5f)];
        AddNote(data, 0.00f, 0.18f, 330f, Wave.Saw, 0.24f);
        AddNote(data, 0.20f, 0.26f, 247f, Wave.Saw, 0.26f);
        return Make("sfx_warning", data);
    }

    // ---------------------------------------------------------------- helpers

    static void AddNote(float[] data, float startSeconds, float durationSeconds,
                        float frequency, Wave wave, float amplitude)
    {
        int start = Mathf.RoundToInt(startSeconds * SampleRate);
        int length = Mathf.RoundToInt(durationSeconds * SampleRate);
        int attack = Mathf.Max(1, Mathf.RoundToInt(0.004f * SampleRate));

        for (int i = 0; i < length; i++)
        {
            int index = start + i;
            if (index >= data.Length) break;

            float k = i / (float)length;
            float env = Mathf.Min(i / (float)attack, 1f) * Mathf.Exp(-4.5f * k);
            float phase = (frequency * i / SampleRate) % 1f;

            data[index] = Mathf.Clamp(data[index] + Sample(wave, phase) * amplitude * env, -1f, 1f);
        }
    }

    static float Sample(Wave wave, float phase01)
    {
        switch (wave)
        {
            case Wave.Square: return phase01 < 0.5f ? 1f : -1f;
            case Wave.Saw: return phase01 * 2f - 1f;
            case Wave.Triangle: return 1f - 4f * Mathf.Abs(phase01 - 0.5f);
            default: return Mathf.Sin(phase01 * 2f * Mathf.PI);
        }
    }

    /// <summary>Blends the tail into the head so a looping clip has no audible seam.</summary>
    static void CrossfadeForLoop(float[] data, int fadeSamples)
    {
        fadeSamples = Mathf.Min(fadeSamples, data.Length / 2);

        for (int i = 0; i < fadeSamples; i++)
        {
            float k = i / (float)fadeSamples;
            int tail = data.Length - fadeSamples + i;
            data[i] = Mathf.Lerp(data[tail], data[i], k);
        }
    }

    static AudioClip Make(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
