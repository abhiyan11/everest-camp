using System.Collections.Generic;
using UnityEngine;

/// Finds every sound by its name, plays short ones from a small pool, and runs the music.
public class NamcheSounds : MonoBehaviour
{
    public AudioClip[] clips;

    static readonly Dictionary<string, AudioClip> all = new Dictionary<string, AudioClip>();
    static readonly List<AudioSource> pool = new List<AudioSource>();
    static AudioSource flat, music;
    static float musicWant;
    static int next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { all.Clear(); pool.Clear(); flat = music = null; musicWant = 0f; next = 0; }

    void Awake()
    {
        if (clips != null) foreach (AudioClip c in clips) if (c != null) all[c.name] = c;
        if (flat != null) return;
        GameObject g = new GameObject("Sounds");
        DontDestroyOnLoad(g);
        g.AddComponent<Fader>();
        flat = g.AddComponent<AudioSource>();
        flat.playOnAwake = false;
        flat.ignoreListenerPause = true;
        music = g.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.loop = true;
        music.volume = 0f;
        music.ignoreListenerPause = true;
        for (int i = 0; i < 14; i++)
        {
            GameObject s = new GameObject("Sound");
            s.transform.SetParent(g.transform, false);
            AudioSource a = s.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.dopplerLevel = 0f;
            pool.Add(a);
        }
    }

    class Fader : MonoBehaviour
    {
        void Update()
        {
            if (music == null) return;
            music.volume = Mathf.MoveTowards(music.volume, musicWant * NamcheSettings.Music, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 0.6f);
            if (music.volume <= 0f && musicWant <= 0f && music.isPlaying) music.Pause();
        }
    }

    public static AudioClip Clip(string name) { AudioClip c; all.TryGetValue(name, out c); return c; }

    /// A sound somewhere in the world.
    public static void Play(string name, Vector3 at, float volume = 1f, float pitch = 1f, float near = 2.5f, float far = 60f)
    {
        AudioClip c = Clip(name);
        if (c == null || pool.Count == 0 || volume <= 0.005f) return;
        AudioSource s = pool[next = (next + 1) % pool.Count];
        if (s == null) return;
        s.transform.position = at;
        s.clip = c;
        s.volume = volume;
        s.pitch = pitch;
        s.minDistance = near;
        s.maxDistance = far;
        s.Play();
    }

    /// One of several versions, so that steps never sound like a machine.
    public static void Any(string name, int count, Vector3 at, float volume, float near = 2.5f) { Play(name + "_" + Random.Range(0, count), at, volume * Random.Range(0.85f, 1.1f), Random.Range(0.93f, 1.08f), near); }

    /// A sound of the menu.
    public static void UI(string name, float volume = 1f) { AudioClip c = Clip(name); if (c != null && flat != null) flat.PlayOneShot(c, volume); }

    public static void MusicTo(float volume)
    {
        musicWant = volume;
        if (music == null || volume <= 0f || music.isPlaying) return;
        if (music.clip == null) { music.clip = Clip("Theme"); if (music.clip == null) return; music.Play(); }
        else music.UnPause();
        if (!music.isPlaying) music.Play();
    }

    /// A looping sound that belongs to an object.
    public static AudioSource Loop(GameObject on, string name, float near, float far, float blend = 1f)
    {
        AudioSource s = on.AddComponent<AudioSource>();
        s.clip = Clip(name);
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = blend;
        s.minDistance = near;
        s.maxDistance = far;
        s.volume = 0f;
        s.dopplerLevel = 0.3f;
        return s;
    }

    /// Fades a loop, and stops it when it is silent so that it costs nothing.
    public static void Fade(AudioSource s, float volume, float pitch, float speed = 6f)
    {
        if (s == null || s.clip == null) return;
        s.volume = Mathf.Lerp(s.volume, volume, 1f - Mathf.Exp(-speed * Time.deltaTime));
        s.pitch = pitch;
        if (s.volume > 0.004f && !s.isPlaying) { s.time = Random.value * s.clip.length * 0.9f; s.Play(); }
        else if (s.volume <= 0.004f && volume <= 0f && s.isPlaying) s.Stop();
    }
}
