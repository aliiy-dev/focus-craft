using UnityEngine;

/// <summary>
/// Small sound effects generated in code, so the game needs no audio files.
/// </summary>
public static class SoundFX
{
    const int SampleRate = 44100;

    static AudioSource source;
    static AudioClip coin, click, hit, chime, unlock, error, levelUp, start, warning, step, sit;

    static float lastCoinTime = -9f;
    static int coinStreak;

    /// <summary>A soft bell; coins picked up in a row climb a major scale (resets after 0.7 s).</summary>
    public static void Coin()
    {
        Ensure();
        coinStreak = Time.unscaledTime - lastCoinTime < 0.7f ? Mathf.Min(coinStreak + 1, 7) : 0;
        lastCoinTime = Time.unscaledTime;
        int[] scale = { 0, 2, 4, 5, 7, 9, 11, 12 };
        source.pitch = Mathf.Pow(2f, scale[coinStreak] / 12f);
        source.PlayOneShot(coin, 0.55f);
    }
    public static void Click() => Play(click, 0.05f);
    public static void Hit() => Play(hit, 0.1f);
    public static void Chime() => Play(chime, 0f);
    public static void Unlock() => Play(unlock, 0f);
    public static void Error() => Play(error, 0f);
    public static void LevelUp() => Play(levelUp, 0f);
    public static void Start() => Play(start, 0f);
    public static void Warning() => Play(warning, 0.05f);
    public static void Step() => Play(step, 0.15f, 0.35f);
    public static void Sit() => Play(sit, 0.05f);

    static void Play(AudioClip clip, float pitchVariation, float volume = 1f)
    {
        Ensure();
        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clip, volume);
    }

    static void Ensure()
    {
        if (source != null) return;

        var go = new GameObject("SoundFX");
        Object.DontDestroyOnLoad(go);
        source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.volume = 0.6f;

        coin = Bell("Coin", 1046.5f, 0.3f);
        click = Tones("Click", new[] { 1200f }, 0.03f, 0.25f, 40f);
        chime = Tones("Chime", new[] { 523f, 659f, 784f, 1047f }, 0.16f, 0.35f, 4f);
        unlock = Tones("Unlock", new[] { 659f, 880f, 1175f }, 0.09f, 0.35f, 6f);
        error = Tones("Error", new[] { 220f, 175f }, 0.11f, 0.35f, 8f);
        levelUp = Tones("LevelUp", new[] { 523f, 659f, 784f, 1047f, 1319f }, 0.1f, 0.35f, 5f);
        start = Tones("Start", new[] { 440f, 660f }, 0.08f, 0.3f, 8f);
        warning = Tones("Warning", new[] { 740f, 740f }, 0.08f, 0.25f, 12f);
        hit = Thump("Hit", 160f, 60f, 18f, 0.6f);
        step = Thump("Step", 120f, 70f, 40f, 0.25f);
        sit = Thump("Sit", 90f, 50f, 12f, 0.4f);
    }

    // A short melody of soft sine "bell" notes
    static AudioClip Tones(string name, float[] freqs, float noteLength, float volume, float decay)
    {
        int perNote = (int)(SampleRate * noteLength);
        int tail = SampleRate / 4;
        int length = perNote * freqs.Length + tail;
        var data = new float[length];

        for (int n = 0; n < freqs.Length; n++)
        {
            int startSample = n * perNote;
            for (int i = 0; startSample + i < length; i++)
            {
                float t = (float)i / SampleRate;
                float attack = Mathf.Clamp01(t / 0.005f);
                float env = attack * Mathf.Exp(-decay * t);
                float wave = Mathf.Sin(2f * Mathf.PI * freqs[n] * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * freqs[n] * t);
                data[startSample + i] += wave * env * volume;
            }
        }
        return MakeClip(name, data);
    }

    // A short glassy bell: a pure tone plus quiet bell partials, soft attack, quick fade (no harsh square edge)
    static AudioClip Bell(string name, float freq, float volume)
    {
        int length = (int)(SampleRate * 0.35f);
        var data = new float[length];
        float[] partials = { 1f, 2f, 3.01f, 4.2f };
        float[] amps = { 1f, 0.35f, 0.12f, 0.05f };
        float[] decays = { 9f, 14f, 22f, 30f };
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float attack = Mathf.Clamp01(t / 0.004f);
            float v = 0f;
            for (int p = 0; p < partials.Length; p++)
                v += Mathf.Sin(2f * Mathf.PI * freq * partials[p] * t) * amps[p] * Mathf.Exp(-decays[p] * t);
            data[i] = v * attack * volume;
        }
        return MakeClip(name, data);
    }

    // A soft low "bump" for collisions
    static AudioClip Thump(string name, float f0, float f1, float decay, float volume)
    {
        int length = SampleRate / 4;
        var data = new float[length];
        var rng = new System.Random(7);
        float lowpass = 0f;
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float env = Mathf.Exp(-decay * t);
            lowpass = Mathf.Lerp(lowpass, (float)rng.NextDouble() * 2f - 1f, 0.08f);
            float freq = Mathf.Lerp(f0, f1, t * 4f);
            data[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + lowpass * 0.8f) * env * volume;
        }
        return MakeClip(name, data);
    }

    static AudioClip MakeClip(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
