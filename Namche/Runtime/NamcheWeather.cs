using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.Rendering;

/// Weather that changes on its own: clear, cloudy, overcast, mist, rain, storms and snow. It sets how much cloud there is,
/// how far you see, how hard the wind blows and how wet or white the ground gets; rain turns to snow high up.
/// Press Y to step to the next weather.
[DefaultExecutionOrder(-60)]
public class NamcheWeather : MonoBehaviour
{
    public enum Kind { Clear, Cloudy, Overcast, Mist, Rain, Storm, Snow }

    public static NamcheWeather Main;
    public Material rainMaterial, snowMaterial;
    public NamcheNature nature;
    public Kind now = Kind.Clear;
    [Tooltip("Real minutes a kind of weather lasts, at the normal 12 minute day.")]
    public Vector2 lasts = new Vector2(3f, 7f);
    [Tooltip("Seconds to change from one weather to the next.")]
    public float change = 75f;
    [Tooltip("Above this height (Unity Y; 1000 = 4000 m) rain falls as snow.")]
    public float snowLine = 1000f;

    struct Look { public float cover, dim, fog, mist, wind, fall; public Look(float c, float d, float f, float m, float w, float p) { cover = c; dim = d; fog = f; mist = m; wind = w; fall = p; } }
    static readonly Look[] Looks =
    {
        new Look(0.12f, 0.00f, 1.0f, 0.00f, 6f, 0f),     // clear
        new Look(0.50f, 0.15f, 1.3f, 0.00f, 9f, 0f),     // cloudy
        new Look(0.92f, 0.55f, 2.0f, 0.10f, 11f, 0f),    // overcast
        new Look(0.70f, 0.45f, 3.5f, 1.00f, 3f, 0f),     // mist
        new Look(1.00f, 0.70f, 2.6f, 0.25f, 13f, 0.7f),  // rain
        new Look(1.00f, 0.82f, 3.2f, 0.20f, 22f, 1.0f),  // storm
        new Look(1.00f, 0.70f, 3.4f, 0.30f, 14f, 0.8f),  // snow
    };
    static readonly float[][] Next =
    {   //              clear cloudy overcast mist rain storm snow
        new[] { 0.35f, 0.45f, 0.10f, 0.10f, 0f,    0f,    0f    },
        new[] { 0.30f, 0.20f, 0.30f, 0.10f, 0.10f, 0f,    0f    },
        new[] { 0f,    0.30f, 0.10f, 0.10f, 0.35f, 0.10f, 0.05f },
        new[] { 0.35f, 0.45f, 0.20f, 0f,    0f,    0f,    0f    },
        new[] { 0f,    0.30f, 0.45f, 0f,    0.10f, 0.15f, 0f    },
        new[] { 0f,    0f,    0.45f, 0f,    0.55f, 0f,    0f    },
        new[] { 0f,    0.30f, 0.50f, 0f,    0f,    0f,    0.20f },
    };

    // what the rest of the game reads
    public float Cover { get; private set; }
    public float Dim { get; private set; }
    public float FogMul { get; private set; }
    public float Mist { get; private set; }
    public float Flash { get; private set; }
    public float Wet { get; private set; }
    public float Snow { get; private set; }
    public float Fall { get; private set; }
    public float WindSpeed { get; private set; }
    public Vector2 WindVector { get { return windDir * WindSpeed; } }
    public bool Snowing { get { return Fall > 0.05f && snowing; } }
    public bool Raining { get { return Fall > 0.05f && !snowing; } }
    public string Name { get { return Names[(int)now]; } }
    static readonly string[] Names = { "Clear", "Cloudy", "Overcast", "Mist", "Rain", "Storm", "Snow" };

    Look from, to;
    float blend = 1f, until, flashT, nextFlash, thunderAt, thunderVol, check;
    bool snowing, covered;
    Vector2 windDir = new Vector2(0.94f, 0.34f);
    ParticleSystem rain, snow;
    AudioSource rainSound, windSound, thunderSound;
    AudioLowPassFilter muffle;

    void OnEnable() { Main = this; }
    void OnDisable()
    {
        if (Main == this) Main = null;
        Shader.SetGlobalFloat("_NamcheWet", 0f);
        Shader.SetGlobalFloat("_NamcheSnow", 0f);
        Shader.SetGlobalFloat("_NamcheRain", 0f);
        Shader.SetGlobalFloat("_NamcheWindBoost", 0f);
    }

    void Start()
    {
        from = to = Looks[(int)now];
        until = Time.time + 240f;                               // the first morning stays as it is for a while
        Settle(1f);
        rain = Falling("Rain", rainMaterial, false);
        snow = Falling("Snow", snowMaterial, true);
        GameObject g = new GameObject("Weather sounds");
        g.transform.SetParent(transform, false);
        rainSound = Loop(g, Synth.Rain(), "Rain");
        windSound = Loop(g, Synth.Wind(), "Wind");
        thunderSound = g.AddComponent<AudioSource>();
        thunderSound.playOnAwake = false;
        thunderSound.clip = Synth.Thunder();
        muffle = g.AddComponent<AudioLowPassFilter>();
        muffle.cutoffFrequency = 22000f;
    }

    static AudioSource Loop(GameObject g, AudioClip c, string n)
    {
        AudioSource s = g.AddComponent<AudioSource>();
        c.name = n;
        s.clip = c;
        s.loop = true;
        s.volume = 0f;
        s.playOnAwake = false;
        s.Play();
        return s;
    }

    /// Changes the weather now, over a few seconds (used by Y and by the tests).
    public void Set(Kind k, float seconds = 6f)
    {
        from = Current();
        to = Looks[(int)k];
        now = k;
        blend = 0f;
        change = Mathf.Max(seconds, 0.1f);
        until = Time.time + Random.Range(lasts.x, lasts.y) * 60f * DayScale;
    }

    float DayScale { get { return NamcheSky.Main != null ? NamcheSky.Main.dayMinutes / 12f : 1f; } }

    Look Current()
    {
        float t = Mathf.SmoothStep(0f, 1f, blend);
        return new Look(Mathf.Lerp(from.cover, to.cover, t), Mathf.Lerp(from.dim, to.dim, t), Mathf.Lerp(from.fog, to.fog, t), Mathf.Lerp(from.mist, to.mist, t), Mathf.Lerp(from.wind, to.wind, t), Mathf.Lerp(from.fall, to.fall, t));
    }

    void Update()
    {
        float dt = Time.deltaTime;
#if ENABLE_INPUT_SYSTEM
        bool next = Keyboard.current != null && Keyboard.current[Key.Y].wasPressedThisFrame;
#else
        bool next = Input.GetKeyDown(KeyCode.Y);
#endif
        if (next && !NamcheInput.Scripted && Time.timeScale > 0f)
        {
            Set((Kind)(((int)now + 1) % Looks.Length));
            NamcheHud hud = FindAnyObjectByType<NamcheHud>();
            if (hud != null) hud.Card(Name, "weather");
        }
        if (!NamcheSettings.Weather && now != Kind.Clear) Set(Kind.Clear, 20f);
        if (Time.time > until && NamcheSettings.Weather)
        {
            float[] row = Next[(int)now];
            float r = Random.value, sum = 0f;
            int pick = (int)now;
            for (int i = 0; i < row.Length; i++) { sum += row[i]; if (r <= sum) { pick = i; break; } }
            change = Random.Range(60f, 90f);
            Set((Kind)pick, change);
        }
        if (blend < 1f) blend = Mathf.Min(1f, blend + dt / change);
        Settle(dt);
    }

    void Settle(float dt)
    {
        Look l = Current();
        Camera cam = Camera.main;
        Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
        snowing = now == Kind.Snow || (to.fall > 0f && eye.y > snowLine) || (eye.y > snowLine - 120f && snowing && l.fall > 0f);
        Cover = l.cover;
        Dim = l.dim;
        FogMul = l.fog;
        Mist = l.mist;
        Fall = l.fall;
        // the wind turns slowly and blows in gusts
        float a = Mathf.PerlinNoise(Time.time * 0.004f, 3.1f) * 2.4f - 1.2f + 0.35f;
        windDir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        WindSpeed = l.wind * (0.8f + 0.45f * Mathf.PerlinNoise(Time.time * 0.21f, 7.7f));
        if (nature != null) nature.wind = WindVector;

        // ground: soaks quickly in rain, dries over a few minutes; snow settles in snowfall and melts slowly
        Wet = Mathf.Clamp01(Wet + (Raining ? Fall * dt / 40f : -dt / 200f));
        Snow = Mathf.Clamp01(Snow + (Snowing ? Fall * dt / 90f : -dt / 420f));
        Shader.SetGlobalFloat("_NamcheWet", Wet);
        Shader.SetGlobalFloat("_NamcheSnow", Snow);
        Shader.SetGlobalFloat("_NamcheRain", Raining ? Fall : 0f);
        Shader.SetGlobalFloat("_NamcheWindBoost", WindSpeed / 9f - 1f);
        Shader.SetGlobalVector("_NamcheWindDir", new Vector4(windDir.x, 0f, windDir.y, 0f));

        Lightning(dt, l);
        if (cam == null) return;
        if (Time.time > check)                                  // under a roof the rain stops falling on you and sounds dull
        {
            check = Time.time + 0.25f;
            covered = Physics.Raycast(eye + Vector3.up * 0.3f, Vector3.up, 40f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore);
        }
        float q = Quality();
        Emit(rain, Raining && !covered ? Fall * 5200f * q : 0f, eye, 18f, 1.4f);
        Emit(snow, Snowing && !covered ? Fall * 1300f * q : 0f, eye, 12f, 7f);
        if (rainSound != null)
        {
            rainSound.volume = Mathf.MoveTowards(rainSound.volume, (Raining ? Fall * 0.55f : 0f) + (covered && Raining ? 0.1f : 0f), dt * 0.4f);
            windSound.volume = Mathf.MoveTowards(windSound.volume, Mathf.Clamp01((WindSpeed - 6f) / 18f) * 0.45f + (Snowing ? 0.12f : 0f), dt * 0.3f);
            windSound.pitch = 0.85f + WindSpeed * 0.012f;
            muffle.cutoffFrequency = Mathf.MoveTowards(muffle.cutoffFrequency, covered ? 1400f : 22000f, dt * 40000f);
        }
    }

    float Quality()
    {
        NamcheGame g = NamcheGame.Main;
        return g == null ? 0.8f : new[] { 0.35f, 0.65f, 0.9f, 1.2f }[(int)g.level];
    }

    void Emit(ParticleSystem p, float rate, Vector3 eye, float above, float life)
    {
        if (p == null) return;
        Vector3 lead = new Vector3(WindVector.x, 0f, WindVector.y) * life * (p == rain ? 0.15f : 0.25f);
        p.transform.position = eye + Vector3.up * above - lead;
        ParticleSystem.EmissionModule e = p.emission;
        e.rateOverTime = rate;
        ParticleSystem.VelocityOverLifetimeModule v = p.velocityOverLifetime;
        float push = p == rain ? 0.15f : 0.25f;
        v.x = WindVector.x * push;
        v.z = WindVector.y * push;
        ParticleSystem.CollisionModule c = p.collision;
        c.enabled = Quality() > 0.5f;                                    // stopping on roofs costs too much on Low
        if (rate > 0f && !p.isPlaying) p.Play();
    }

    ParticleSystem Falling(string n, Material m, bool flakes)
    {
        if (m == null) return null;
        GameObject g = new GameObject(n);
        g.transform.SetParent(transform, false);
        ParticleSystem p = g.AddComponent<ParticleSystem>();
        p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = p.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = flakes ? 7f : 1.4f;
        main.startSpeed = 0f;
        main.startSize = flakes ? new ParticleSystem.MinMaxCurve(0.06f, 0.13f) : new ParticleSystem.MinMaxCurve(0.035f, 0.055f);     // big enough to survive temporal anti-aliasing
        main.startColor = flakes ? new Color(1f, 1f, 1f, 1f) : new Color(0.80f, 0.84f, 0.92f, 0.55f);
        main.maxParticles = flakes ? 16000 : 9000;
        main.loop = true;
        main.playOnAwake = false;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;   // an empty system has no bounds to be seen by, so it must never pause
        ParticleSystem.EmissionModule e = p.emission;
        e.rateOverTime = 0f;
        ParticleSystem.ShapeModule s = p.shape;
        s.shapeType = ParticleSystemShapeType.Box;
        s.scale = flakes ? new Vector3(50f, 1f, 50f) : new Vector3(56f, 1f, 56f);
        ParticleSystem.VelocityOverLifetimeModule v = p.velocityOverLifetime;
        v.enabled = true;
        v.space = ParticleSystemSimulationSpace.World;
        v.x = 0f;
        v.y = flakes ? -1.4f : -16f;
        v.z = 0f;
        if (flakes)
        {
            ParticleSystem.NoiseModule nz = p.noise;
            nz.enabled = true;
            nz.strength = 0.7f;
            nz.frequency = 0.25f;
            nz.quality = ParticleSystemNoiseQuality.Low;
        }
        ParticleSystem.CollisionModule c = p.collision;                 // drops stop on roofs and on the ground
        c.enabled = true;
        c.type = ParticleSystemCollisionType.World;
        c.mode = ParticleSystemCollisionMode.Collision3D;
        c.quality = ParticleSystemCollisionQuality.Low;
        c.lifetimeLoss = 1f;
        c.collidesWith = NamchePlayer.SolidMask;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (!flakes)
        {
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 1f;
        }
        return p;
    }

    void Lightning(float dt, Look l)
    {
        bool storm = now == Kind.Storm && blend > 0.6f;
        if (storm && Time.time > nextFlash)
        {
            nextFlash = Time.time + Random.Range(7f, 24f);
            flashT = 0.35f;
            float far = Random.Range(0.6f, 5f);                      // km
            thunderAt = Time.time + far * 2.9f;                       // sound is slower than light
            thunderVol = Mathf.Lerp(1f, 0.25f, far / 5f);
        }
        if (flashT > 0f)
        {
            flashT -= dt;
            float k = flashT / 0.35f;
            Flash = k * (0.6f + 0.4f * Mathf.Sin(flashT * 90f)) * (snowing ? 0.5f : 1f);
        }
        else Flash = 0f;
        if (thunderAt > 0f && Time.time > thunderAt && thunderSound != null)
        {
            thunderAt = 0f;
            thunderSound.pitch = Random.Range(0.8f, 1.1f);
            thunderSound.PlayOneShot(thunderSound.clip, thunderVol);
        }
    }

    // ------------------------------------------------------------------ sounds made in code
    static class Synth
    {
        const int Rate = 44100;

        static AudioClip Make(string n, float[] d) { AudioClip c = AudioClip.Create(n, d.Length, 1, Rate, false); c.SetData(d, 0); return c; }

        /// Fold the end over the start so the loop has no click.
        static float[] Seamless(float[] d, int fade)
        {
            float[] o = new float[d.Length - fade];
            for (int i = 0; i < o.Length; i++) o[i] = d[i];
            for (int i = 0; i < fade; i++) { float t = (float)i / fade; o[i] = d[i] * t + d[o.Length + i] * (1f - t); }
            return o;
        }

        public static AudioClip Rain()
        {
            System.Random r = new System.Random(3);
            int n = Rate * 5;
            float[] d = new float[n];
            float lo = 0f, lo2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)r.NextDouble() * 2f - 1f;
                lo += (w - lo) * 0.45f;                              // soft hiss
                lo2 += (lo - lo2) * 0.02f;                           // minus the rumble
                d[i] = (lo - lo2) * 0.5f;
            }
            for (int k = 0; k < 2600; k++)                            // single drops on leaves and stones
            {
                int at = r.Next(n - 900);
                float f = 1800f + (float)r.NextDouble() * 3800f, a = 0.04f + (float)r.NextDouble() * 0.12f;
                for (int j = 0; j < 800; j++) d[at + j] += Mathf.Sin(j * f * 2f * Mathf.PI / Rate) * a * Mathf.Exp(-j / 90f);
            }
            return Make("Rain", Seamless(d, Rate / 2));
        }

        public static AudioClip Wind()
        {
            System.Random r = new System.Random(5);
            int n = Rate * 8;
            float[] d = new float[n];
            float b = 0f, lo = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n * 2f * Mathf.PI;
                float gust = 0.55f + 0.25f * Mathf.Sin(t) + 0.15f * Mathf.Sin(t * 3f + 1f) + 0.08f * Mathf.Sin(t * 5f + 2f);   // whole periods: loops cleanly
                b = b * 0.996f + ((float)r.NextDouble() * 2f - 1f) * 0.06f;
                lo += (b - lo) * (0.03f + 0.05f * gust);
                d[i] = lo * gust * 1.6f;
            }
            return Make("Wind", Seamless(d, Rate / 2));
        }

        public static AudioClip Thunder()
        {
            System.Random r = new System.Random(9);
            int n = Rate * 7;
            float[] d = new float[n];
            float b = 0f, lo = 0f;
            float[] hits = { 0f, 0.35f, 0.9f, 1.6f, 2.5f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = (float)r.NextDouble() * 2f - 1f, env = 0f;
                foreach (float h in hits) if (t >= h) env += Mathf.Exp(-(t - h) * (h == 0f ? 1.1f : 1.8f)) * (h == 0f ? 1f : 0.6f);
                b = b * 0.985f + w * 0.12f;
                lo += (b - lo) * 0.05f;
                float crack = t < 0.12f ? w * (1f - t / 0.12f) * 0.5f : 0f;
                d[i] = Mathf.Clamp(lo * env * 2.4f + crack, -1f, 1f) * Mathf.Min(1f, t * 60f);
            }
            return Make("Thunder", d);
        }
    }
}
