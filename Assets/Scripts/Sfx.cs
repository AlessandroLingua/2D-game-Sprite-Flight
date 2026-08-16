using UnityEngine;

/// <summary>
/// Small round-robin voice pool so sound effects can overlap and get a little
/// pitch variation, which stops repeated shots and impacts from sounding robotic.
/// </summary>
[DefaultExecutionOrder(-50)]
public class Sfx : MonoBehaviour
{
    const int Voices = 10;

    static Sfx instance;
    static bool quitting;

    AudioSource[] sources;
    int nextVoice;

    static Sfx Instance
    {
        get
        {
            if (quitting) return null;
            if (instance == null)
            {
                var go = new GameObject("~Sfx");
                instance = go.AddComponent<Sfx>();
            }
            return instance;
        }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        sources = new AudioSource[Voices];

        for (int i = 0; i < Voices; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            sources[i] = src;
        }
    }

    void OnApplicationQuit() => quitting = true;

    public static void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0.08f, float basePitch = 1f)
    {
        if (clip == null) return;

        Sfx sfx = Instance;
        if (sfx == null) return;

        AudioSource src = sfx.sources[sfx.nextVoice];
        sfx.nextVoice = (sfx.nextVoice + 1) % Voices;

        src.Stop();
        src.clip = clip;
        src.volume = volume;
        src.pitch = basePitch + Random.Range(-pitchJitter, pitchJitter);
        src.Play();
    }
}
