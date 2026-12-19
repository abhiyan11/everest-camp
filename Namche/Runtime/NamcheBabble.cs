using System.Collections.Generic;
using UnityEngine;

/// Speech made from nothing: a glottal buzz shaped by three formant filters into vowels, with bursts and hisses for consonants.
/// The syllables follow the subtitle text, so long lines sound long, questions rise at the end and exclamations push.
/// It is not meant to be understood, only to sound like a person with their own voice.
public static class NamcheBabble
{
    [System.Serializable]
    public struct Voice
    {
        public float pitch;       // 1 = a man's speaking pitch (about 115 Hz)
        public float rate;        // 1 = normal speed
        public float breath;      // 0 clear, 1 whispery
        public float timbre;      // vocal tract: 1 = a man, 1.15 = a woman, 1.3 = a child
        public int seed;
        public int Key { get { return Mathf.RoundToInt(pitch * 1000f) * 7919 + Mathf.RoundToInt(rate * 1000f) * 104729 + Mathf.RoundToInt(breath * 100f) * 31 + Mathf.RoundToInt(timbre * 100f) * 977 + seed; } }
    }

    const int Rate = 22050;
    static readonly Dictionary<long, AudioClip> cache = new Dictionary<long, AudioClip>();
    static readonly Queue<long> order = new Queue<long>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { cache.Clear(); order.Clear(); }

    /// The spoken clip for a line in this voice, made once and kept.
    public static AudioClip Speak(string text, Voice v)
    {
        long key = ((long)text.GetHashCode() << 20) ^ v.Key;
        AudioClip c;
        if (cache.TryGetValue(key, out c) && c != null) return c;
        float[] d = Render(text, v);
        c = AudioClip.Create("Babble", d.Length, 1, Rate, false);
        c.SetData(d, 0);
        cache[key] = c;
        order.Enqueue(key);
        while (order.Count > 80) { long old = order.Dequeue(); AudioClip o; if (cache.TryGetValue(old, out o)) { cache.Remove(old); if (o != null) Object.Destroy(o); } }
        return c;
    }

    // F1, F2, F3 of a man's vowels
    static readonly Vector3[] Vowel = { new Vector3(730, 1090, 2440), new Vector3(530, 1840, 2480), new Vector3(270, 2290, 3010), new Vector3(570, 840, 2410), new Vector3(300, 870, 2240), new Vector3(490, 1350, 1690) };

    enum Sound { Vowel, Stop, Hiss, Hum, Glide, Gap }
    struct Piece { public Sound kind; public int vowel; public float length, loud, hiss; }

    static int VowelOf(char c)
    {
        switch (c) { case 'a': return 0; case 'e': return 1; case 'i': case 'y': return 2; case 'o': return 3; case 'u': return 4; default: return -1; }
    }

    /// Text to a row of sounds: consonant classes and vowels, gaps between words and longer ones at commas and full stops.
    static List<Piece> Parse(string text, System.Random r)
    {
        List<Piece> p = new List<Piece>();
        string t = text.ToLowerInvariant();
        for (int i = 0; i < t.Length; i++)
        {
            char c = t[i];
            int v = VowelOf(c);
            if (v >= 0)
            {
                if (p.Count > 0 && p[p.Count - 1].kind == Sound.Vowel) continue;            // "ea", "ou": one vowel sound
                p.Add(new Piece { kind = Sound.Vowel, vowel = v, length = 0.085f + (float)r.NextDouble() * 0.05f, loud = 1f });
            }
            else if ("ptkbdgcq".IndexOf(c) >= 0) p.Add(new Piece { kind = Sound.Stop, length = 0.045f, loud = "ptkcq".IndexOf(c) >= 0 ? 0.55f : 0.3f, hiss = c == 'p' || c == 'b' ? 1200f : c == 't' || c == 'd' ? 3800f : 2300f });
            else if ("sfhzvxj".IndexOf(c) >= 0 || (c == 'c' && i + 1 < t.Length && t[i + 1] == 'h')) p.Add(new Piece { kind = Sound.Hiss, length = c == 'h' ? 0.04f : 0.07f, loud = c == 'f' || c == 'h' ? 0.18f : 0.32f, hiss = c == 's' || c == 'z' ? 5500f : c == 'f' || c == 'v' ? 3000f : 3200f });
            else if (c == 'm' || c == 'n') p.Add(new Piece { kind = Sound.Hum, length = 0.06f, loud = 0.45f, vowel = 5 });
            else if ("lrw".IndexOf(c) >= 0) p.Add(new Piece { kind = Sound.Glide, length = 0.045f, loud = 0.6f, vowel = c == 'w' ? 4 : 5 });
            else if (c == ' ') p.Add(new Piece { kind = Sound.Gap, length = 0.03f + (float)r.NextDouble() * 0.04f });
            else if (c == ',' || c == ';' || c == ':') p.Add(new Piece { kind = Sound.Gap, length = 0.18f });
            else if (c == '.' || c == '!' || c == '?') p.Add(new Piece { kind = Sound.Gap, length = 0.28f });
        }
        return p;
    }

    struct Res { public float y1, y2; }

    static float Resonate(ref Res s, float x, float f, float bw)
    {
        f = Mathf.Min(f, Rate * 0.45f);
        float r = Mathf.Exp(-Mathf.PI * bw / Rate), b1 = 2f * r * Mathf.Cos(2f * Mathf.PI * f / Rate), b2 = -r * r;
        float y = (1f - r) * x + b1 * s.y1 + b2 * s.y2;
        s.y2 = s.y1;
        s.y1 = y;
        return y;
    }

    static float[] Render(string text, Voice v)
    {
        System.Random r = new System.Random(v.seed * 31 + text.Length);
        List<Piece> row = Parse(text, r);
        float speed = Mathf.Clamp(v.rate, 0.5f, 2f);
        int total = 0;
        foreach (Piece q in row) total += (int)(q.length / speed * Rate);
        total = Mathf.Min(total + Rate / 5, Rate * 9);
        float[] o = new float[total];
        bool ask = text.TrimEnd().EndsWith("?"), shout = text.TrimEnd().EndsWith("!");
        float f0 = 115f * v.pitch, phase = 0f, peak = 1e-4f;
        Vector3 form = Vowel[0] * v.timbre, want = form;
        Res a = new Res(), b = new Res(), c = new Res(), h = new Res();
        float env = 0f, noiseLow = 0f;
        int at = 0, vowels = 0, allVowels = 0;
        foreach (Piece q in row) if (q.kind == Sound.Vowel) allVowels++;
        for (int k = 0; k < row.Count && at < total; k++)
        {
            Piece q = row[k];
            int n = Mathf.Min((int)(q.length / speed * Rate), total - at);
            float jitter = 1f + ((float)r.NextDouble() - 0.5f) * 0.12f;
            if (q.kind == Sound.Vowel) { want = Vowel[q.vowel] * v.timbre; vowels++; }
            else if (q.kind == Sound.Hum || q.kind == Sound.Glide) want = Vowel[q.vowel] * v.timbre;
            float along = allVowels > 0 ? (float)vowels / allVowels : 0f;
            // the pitch falls through a sentence, rises at the end of a question and starts high in an exclamation
            float contour = 1.08f - 0.16f * along + (ask && along > 0.7f ? (along - 0.7f) * 1.1f : 0f) + (shout && along < 0.3f ? 0.14f : 0f);
            for (int i = 0; i < n; i++, at++)
            {
                float t = (float)i / Mathf.Max(n, 1);
                form = Vector3.Lerp(form, want, 0.004f);                         // about 25 ms from one vowel to the next
                float voiced = q.kind == Sound.Vowel ? 1f : q.kind == Sound.Hum ? 0.55f : q.kind == Sound.Glide ? 0.7f : 0f;
                float target = q.kind == Sound.Gap ? 0f : q.kind == Sound.Stop ? (t > 0.55f ? q.loud : 0f) : q.loud;
                env += (target - env) * (q.kind == Sound.Stop ? 0.02f : 0.006f);
                float vib = 1f + 0.012f * Mathf.Sin(at * 2f * Mathf.PI * 5.2f / Rate);
                phase += f0 * contour * jitter * vib / Rate;
                if (phase >= 1f) phase -= 1f;
                float pulse = phase < 0.62f ? Mathf.Sin(Mathf.PI * phase / 0.62f) : 0f;
                pulse = pulse * pulse - 0.32f;
                float noise = (float)r.NextDouble() * 2f - 1f;
                float src = (pulse * (1f - v.breath * 0.6f) + noise * v.breath * 0.35f) * voiced;
                float s = Resonate(ref a, src, form.x * (q.kind == Sound.Hum ? 0.45f : 1f), 90f) * 1.0f
                        + Resonate(ref b, src, form.y, 120f) * 0.55f
                        + Resonate(ref c, src, form.z, 180f) * 0.25f;
                if (q.kind == Sound.Hum) s *= 0.6f;
                if (q.kind == Sound.Stop || q.kind == Sound.Hiss)
                {
                    noiseLow += (noise - noiseLow) * 0.5f;
                    float hiss = Resonate(ref h, noise - noiseLow, q.hiss, q.hiss * 0.5f) * (q.kind == Sound.Stop ? (t > 0.55f ? Mathf.Exp(-(t - 0.55f) * 30f) : 0f) : Mathf.Sin(Mathf.PI * t));
                    s += hiss * 3f;
                }
                o[at] = s * env * (shout ? 1.25f : 1f);
                peak = Mathf.Max(peak, Mathf.Abs(o[at]));
            }
        }
        float g = 0.72f / peak;
        for (int i = 0; i < o.Length; i++) o[i] *= g * Mathf.Clamp01((o.Length - i) / (Rate * 0.03f));
        return o;
    }
}
