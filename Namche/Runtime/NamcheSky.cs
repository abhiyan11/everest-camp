using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// The clock of the valley. Moves the sun and the moon over Namche's real latitude and colours the sky, the haze,
/// the light from the sky and the camera's exposure for the hour and the weather. Hold T to let time run fast.
[DefaultExecutionOrder(-50)]
public class NamcheSky : MonoBehaviour
{
    public static NamcheSky Main;

    public Light sun;
    public Material sky;
    public Volume look;
    [Tooltip("Windows and lamps that glow after dark.")]
    public Material[] glowAtNight = new Material[0];
    [Tooltip("Lamps at doors that come on after dark.")]
    public Light[] lamps = new Light[0];
    [Range(0f, 24f)] public float hour = 7f;
    [Tooltip("Real minutes for one whole day and night.")]
    public float dayMinutes = 12f;
    public float latitude = 27.8f;
    [Tooltip("Day of the year: 290 is mid October, the clear trekking season.")]
    public int dayOfYear = 290;
    public bool running = true;
    [Tooltip("Brightness of the light from the sky, against the first version's.")]
    public float ambientGain = 1f;

    public static float Hour { get { return Main != null ? Main.hour : 12f; } }
    public static int Day { get { return Main != null ? Main.day : 0; } }
    /// 0 in daylight, 1 in full night.
    public static float Night { get { return Main != null ? Main.night : 0f; } }
    public static bool IsNight { get { return Night > 0.5f; } }
    public static string Clock { get { float h = Hour; return ((int)h).ToString("00") + ":" + ((int)(h % 1f * 60f)).ToString("00"); } }
    public float SunHeight { get { return sunElevation; } }

    int day;
    float night, sunElevation, refresh, fast;
    Vector3 toSun, toMoon;
    Vector2 drift;
    ReflectionProbe probe;
    ColorAdjustments grade;
    WhiteBalance white;
    Bloom bloom;
    FilmGrain grain;
    float baseExposure, baseTemperature, baseBloom;
    Color[] glowBase;
    SphericalHarmonicsL2 shConst, shUp, shUp2;

    // sun height in degrees, and what belongs to it
    static readonly float[] E = { -18f, -10f, -4f, 0f, 4f, 10f, 20f, 40f, 90f };
    static readonly Color[] SunColour = { C(1f, .40f, .20f), C(1f, .40f, .20f), C(1f, .40f, .20f), C(1f, .42f, .18f), C(1f, .58f, .32f), C(1f, .76f, .55f), C(1f, .87f, .72f), C(1f, .92f, .80f), C(1f, .95f, .88f) };
    static readonly float[] SunPower = { 0f, 0f, 0f, 0.15f, 0.9f, 1.8f, 2.4f, 2.7f, 2.8f };
    static readonly Color[] AmbSky = { C(.010f, .014f, .030f), C(.012f, .018f, .040f), C(.05f, .06f, .11f), C(.18f, .17f, .24f), C(.30f, .30f, .40f), C(.40f, .48f, .66f), C(.48f, .60f, .82f), C(.50f, .62f, .85f), C(.50f, .62f, .85f) };
    static readonly Color[] AmbMid = { C(.008f, .010f, .020f), C(.010f, .013f, .025f), C(.05f, .045f, .07f), C(.24f, .15f, .13f), C(.36f, .26f, .20f), C(.45f, .42f, .40f), C(.50f, .53f, .56f), C(.52f, .56f, .60f), C(.52f, .56f, .60f) };
    static readonly Color[] AmbLow = { C(.004f, .004f, .006f), C(.005f, .005f, .008f), C(.02f, .018f, .02f), C(.08f, .06f, .05f), C(.12f, .10f, .08f), C(.16f, .14f, .12f), C(.20f, .18f, .15f), C(.20f, .18f, .15f), C(.20f, .18f, .15f) };
    static readonly Color[] Zenith = { C(.002f, .004f, .012f), C(.004f, .008f, .025f), C(.03f, .05f, .14f), C(.10f, .16f, .35f), C(.16f, .28f, .55f), C(.20f, .38f, .75f), C(.22f, .42f, .85f), C(.22f, .42f, .85f), C(.22f, .42f, .85f) };
    static readonly Color[] Horizon = { C(.006f, .008f, .016f), C(.012f, .016f, .035f), C(.25f, .12f, .10f), C(.95f, .45f, .22f), C(1f, .65f, .40f), C(.75f, .78f, .85f), C(.70f, .80f, .95f), C(.70f, .80f, .95f), C(.70f, .80f, .95f) };
    static readonly Color[] PhotoTint = { C(.02f, .02f, .03f), C(.03f, .03f, .05f), C(.08f, .08f, .12f), C(.6f, .42f, .35f), C(.85f, .68f, .55f), C(.98f, .92f, .86f), C(1f, 1f, 1f), C(1f, 1f, 1f), C(1f, 1f, 1f) };
    static readonly float[] PhotoUse = { 0f, 0f, 0.1f, 0.35f, 0.6f, 0.85f, 0.95f, 0.95f, 0.95f };
    static readonly Color[] Haze = { C(.010f, .013f, .025f), C(.014f, .018f, .035f), C(.10f, .09f, .12f), C(.55f, .38f, .30f), C(.55f, .47f, .44f), C(.46f, .51f, .60f), C(.42f, .50f, .62f), C(.42f, .50f, .62f), C(.42f, .50f, .62f) };
    static readonly float[] Exposure = { 0.55f, 0.55f, 0.45f, 0.18f, 0.08f, 0f, 0f, 0f, 0f };

    static Color C(float r, float g, float b) { return new Color(r, g, b); }

    static int Seg(float e, out float t)
    {
        if (e <= E[0]) { t = 0f; return 0; }
        for (int i = 0; i < E.Length - 1; i++)
            if (e <= E[i + 1]) { t = (e - E[i]) / (E[i + 1] - E[i]); return i; }
        t = 1f;
        return E.Length - 2;
    }
    static Color At(Color[] k, float e) { float t; int i = Seg(e, out t); return Color.Lerp(k[i], k[i + 1], t); }
    static float At(float[] k, float e) { float t; int i = Seg(e, out t); return Mathf.Lerp(k[i], k[i + 1], t); }

    void OnEnable()
    {
        Main = this;
        if (NamcheSettings.DayMinutes > 0f) dayMinutes = NamcheSettings.DayMinutes;
    }

    void Start()
    {
        if (sun == null) sun = RenderSettings.sun;
        if (sky != null) RenderSettings.skybox = sky;
        RenderSettings.fog = false;                                   // the full-screen air pass does it, with height and sun glow
        RenderSettings.ambientMode = AmbientMode.Skybox;
        FitShapes();
        if (look != null)
        {
            VolumeProfile p = look.profile;                           // a copy, so the saved profile is not changed while playing
            p.TryGet(out grade);
            p.TryGet(out white);
            p.TryGet(out bloom);
            if (!p.TryGet(out grain)) { grain = p.Add<FilmGrain>(true); grain.type.value = FilmGrainLookup.Medium1; }
            grain.intensity.overrideState = true;
            if (grade != null) { grade.postExposure.overrideState = true; baseExposure = grade.postExposure.value; }
            if (white != null) { white.temperature.overrideState = true; baseTemperature = white.temperature.value; }
            if (bloom != null) { bloom.intensity.overrideState = true; baseBloom = bloom.intensity.value; }
        }
        glowBase = new Color[glowAtNight.Length];
        for (int i = 0; i < glowAtNight.Length; i++)
            if (glowAtNight[i] != null)
            {
                glowBase[i] = glowAtNight[i].HasProperty("_EmissionColor") ? glowAtNight[i].GetColor("_EmissionColor") : Color.black;
                glowAtNight[i].EnableKeyword("_EMISSION");
                glowAtNight[i].globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
        MakeProbe();
        Apply(true);
    }

    /// Shows the noon look in the editor right after the map is built, before anything plays.
    public void Preview()
    {
        Main = this;
        FitShapes();
        float h = hour;
        hour = 12.5f;
        Apply(true);
        hour = h;
    }

    void OnDisable()
    {
        Shader.SetGlobalVector("_NamcheFogColor", Vector4.zero);       // the loading screen and other scenes get no haze
        if (glowBase != null)
            for (int i = 0; i < glowAtNight.Length; i++) if (glowAtNight[i] != null) glowAtNight[i].SetColor("_EmissionColor", glowBase[i]);
        if (Main == this) Main = null;
    }

    void MakeProbe()
    {
        GameObject g = new GameObject("Sky reflections");
        g.transform.SetParent(transform, false);
        probe = g.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
        probe.resolution = 128;
        probe.hdr = true;
        probe.size = new Vector3(40000f, 40000f, 40000f);
        probe.importance = 0;
        probe.boxProjection = false;
        probe.nearClipPlane = 1f;
        probe.farClipPlane = 9000f;
        probe.shadowDistance = 0f;
        probe.clearFlags = ReflectionProbeClearFlags.Skybox;
        probe.cullingMask = 1;                                        // the land and the houses; small things are not worth it
        RenderTexture rt = new RenderTexture(128, 128, 16, RenderTextureFormat.ARGBHalf);
        rt.dimension = TextureDimension.Cube;
        rt.useMipMap = true;
        rt.autoGenerateMips = false;
        rt.name = "Sky reflections";
        probe.realtimeTexture = rt;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;   // everything that reflects the sky reflects this one
        RenderSettings.customReflectionTexture = rt;
        probe.RenderProbe();
    }

    void Update()
    {
        float dt = Time.deltaTime;
#if ENABLE_INPUT_SYSTEM
        bool hurry = Keyboard.current != null && Keyboard.current[Key.T].isPressed;
#else
        bool hurry = Input.GetKey(KeyCode.T);
#endif
        hurry &= !NamcheInput.Scripted && Time.timeScale > 0f;
        fast = Mathf.MoveTowards(fast, hurry ? 1f : 0f, Time.unscaledDeltaTime * 3f);
        if (running && dayMinutes > 0.01f)
        {
            hour += dt * 24f / (dayMinutes * 60f) * (1f + fast * 39f);
            if (hour >= 24f) { hour -= 24f; day++; }
        }
        Apply(false);
    }

    void Apply(bool now)
    {
        NamcheWeather w = NamcheWeather.Main;
        float cover = w != null ? w.Cover : 0.25f, dim = w != null ? w.Dim : 0f, fogMul = w != null ? w.FogMul : 1f, mist = w != null ? w.Mist : 0f, flash = w != null ? w.Flash : 0f;
        Vector2 wind = w != null ? w.WindVector : new Vector2(11f, 4f);

        // where the sun is: declination for the date, hour angle from local solar time
        float lat = latitude * Mathf.Deg2Rad, dec = 23.44f * Mathf.Deg2Rad * Mathf.Sin(2f * Mathf.PI * (284 + dayOfYear) / 365f);
        toSun = Celestial(lat, dec, (hour - 12f) * 15f * Mathf.Deg2Rad);
        toMoon = Celestial(lat, -dec * 0.6f, (hour - 12f) * 15f * Mathf.Deg2Rad + Mathf.PI * 0.92f);
        sunElevation = Mathf.Asin(Mathf.Clamp(toSun.y, -1f, 1f)) * Mathf.Rad2Deg;
        float e = sunElevation;
        night = Mathf.InverseLerp(-2f, -10f, e);
        float overcast = Mathf.SmoothStep(0f, 1f, cover);

        // one light: the sun while it is up, the moon after dark, so there is only one shadow to draw
        if (sun != null)
        {
            float moonUp = Mathf.Clamp01(toMoon.y * 4f);
            if (e > -2f)
            {
                sun.transform.rotation = Quaternion.LookRotation(-toSun);
                sun.color = At(SunColour, e);
                sun.intensity = At(SunPower, e) * (1f - dim);
                sun.shadowStrength = Mathf.Lerp(1f, 0.55f, overcast);
            }
            else
            {
                sun.transform.rotation = Quaternion.LookRotation(-toMoon);
                sun.color = new Color(0.62f, 0.72f, 1f);
                sun.intensity = 0.22f * Mathf.InverseLerp(-2f, -8f, e) * moonUp * (1f - dim * 0.9f);
                sun.shadowStrength = 0.7f;
            }
            sun.intensity += flash * 0.6f;
        }

        // light from the whole sky: sky above, horizon around, ground below; cloud makes it greyer and flatter
        Color a = At(AmbSky, e), m = At(AmbMid, e), g = At(AmbLow, e);
        Color grey = Color.white * (a.grayscale * 0.45f + m.grayscale * 0.55f) * 0.92f;
        a = Color.Lerp(a, grey, overcast * 0.65f);
        m = Color.Lerp(m, grey, overcast * 0.5f);
        Color flashC = new Color(0.55f, 0.6f, 0.8f) * flash;
        RenderSettings.ambientProbe = Gradient((a + flashC) * ambientGain, (m + flashC * 0.7f) * ambientGain, (g + flashC * 0.3f) * ambientGain);

        // the sky material
        Color zen = Color.Lerp(At(Zenith, e), At(Zenith, e).grayscale * Color.white * 1.1f, overcast * 0.7f);
        Color hor = Color.Lerp(At(Horizon, e), At(Horizon, e).grayscale * Color.white, overcast * 0.6f);
        Color glow = sun != null && e > -6f ? At(SunColour, Mathf.Max(e, 0f)) * Mathf.Clamp01((e + 6f) / 8f) : Color.black;
        drift += wind * Time.deltaTime * 0.00012f;
        Shader.SetGlobalVector("_NamcheSunDir", new Vector4(toSun.x, toSun.y, toSun.z, Mathf.Lerp(Mathf.Clamp01((e + 4f) / 10f), 0.25f, night) * (1f - overcast * 0.6f)));
        Shader.SetGlobalVector("_NamcheMoonDir", toMoon);
        Shader.SetGlobalVector("_SkyZenith", zen);
        Shader.SetGlobalVector("_SkyHorizon", hor);
        Shader.SetGlobalVector("_SkySun", new Vector4(glow.r, glow.g, glow.b, At(PhotoUse, e) * (1f - overcast * 0.85f)));
        Shader.SetGlobalVector("_SkyPhotoTint", At(PhotoTint, e) * (1f - dim * 0.5f));
        Shader.SetGlobalVector("_SkyNight", new Vector4(Mathf.InverseLerp(-4f, -12f, e) * (1f - overcast), night * Mathf.Clamp01(toMoon.y * 4f) * (1f - overcast * 0.8f), flash, 0f));
        Shader.SetGlobalVector("_SkyClouds", new Vector4(cover, Mathf.Lerp(0.1f, 0.75f, overcast) + night * 0.2f, drift.x, drift.y));
        Color cloudLit = Color.Lerp(At(Horizon, e) * 1.1f, Color.white * Mathf.Max(At(SunPower, e) / 2.7f, 0.02f), Mathf.InverseLerp(4f, 20f, e));
        Shader.SetGlobalVector("_SkyCloudLit", cloudLit * (1f - dim * 0.6f) + Color.white * 0.01f);

        // the air between you and the mountains
        Color haze = Color.Lerp(At(Haze, e), At(Haze, e).grayscale * Color.white * 1.05f, overcast * 0.7f) + flashC * 0.3f;
        Shader.SetGlobalVector("_NamcheFogColor", new Vector4(haze.r, haze.g, haze.b, 1f));
        Shader.SetGlobalVector("_NamcheFogParams", new Vector4(1.7e-4f * fogMul, 1f / 1100f, 0f, Mathf.Lerp(0.92f, 0.985f, Mathf.Clamp01((fogMul - 1f) / 3f))));
        Shader.SetGlobalVector("_NamcheSunGlow", glow * Mathf.Lerp(0.6f, 0.15f, overcast));
        Shader.SetGlobalVector("_NamcheMist", new Vector4(mist, 240f, ValleyFloor(), 0f));

        // camera: a little brighter at night so the moonlit valley still reads, cooler too
        float dark = night * (1f - overcast * 0.3f);
        if (grade != null) grade.postExposure.value = baseExposure + At(Exposure, e) + overcast * 0.15f;
        if (white != null) white.temperature.value = Mathf.Lerp(baseTemperature, -14f, dark) + Mathf.InverseLerp(12f, 0f, Mathf.Abs(e)) * (1f - night) * 6f;
        if (bloom != null) bloom.intensity.value = Mathf.Lerp(baseBloom, 0.42f, dark);
        if (grain != null) grain.intensity.value = 0.12f * dark;

        float glowOn = Mathf.InverseLerp(4f, -4f, e) * (0.55f + 0.45f * overcast);
        if (glowBase != null && Application.isPlaying)
            for (int i = 0; i < glowAtNight.Length; i++)
                if (glowAtNight[i] != null) glowAtNight[i].SetColor("_EmissionColor", glowBase[i] + new Color(1f, 0.52f, 0.21f) * 2.5f * glowOn);
        Shader.SetGlobalFloat("_NamcheNightGlow", glowOn);
        if (Application.isPlaying)
            for (int i = 0; i < lamps.Length; i++)
                if (lamps[i] != null)
                {
                    float on = Mathf.Clamp01((glowOn - 0.05f - (i % 5) * 0.03f) * 4f);       // not all at once
                    lamps[i].enabled = on > 0f;
                    lamps[i].intensity = 6f * on * (0.92f + 0.08f * Mathf.PerlinNoise(Time.time * 3f, i));
                }

        if (probe != null)
        {
            Camera cam = Camera.main;
            if (cam != null && (probe.transform.position - cam.transform.position).sqrMagnitude > 80f * 80f) probe.transform.position = cam.transform.position;
            refresh -= Time.unscaledDeltaTime;
            if (refresh <= 0f || now) { probe.RenderProbe(); refresh = fast > 0.5f ? 1.5f : 4f; }
        }
    }

    /// The unit vector towards a body in the sky: X east, Y up, Z north.
    static Vector3 Celestial(float lat, float dec, float hourAngle)
    {
        float sinAlt = Mathf.Sin(lat) * Mathf.Sin(dec) + Mathf.Cos(lat) * Mathf.Cos(dec) * Mathf.Cos(hourAngle);
        float alt = Mathf.Asin(Mathf.Clamp(sinAlt, -1f, 1f));
        float az = Mathf.Atan2(-Mathf.Sin(hourAngle), Mathf.Tan(dec) * Mathf.Cos(lat) - Mathf.Sin(lat) * Mathf.Cos(hourAngle));   // from north, clockwise
        return new Vector3(Mathf.Cos(alt) * Mathf.Sin(az), Mathf.Sin(alt), Mathf.Cos(alt) * Mathf.Cos(az));
    }

    float ValleyFloor()
    {
        Camera cam = Camera.main;
        float y = cam != null ? cam.transform.position.y : 400f;
        return Mathf.Min(y - 60f, 250f);                               // the mist lies in the bottom of whatever valley you are in
    }

    // ------------------------------------------------------------------ light from the sky as spherical harmonics
    /// Unity's probe layout is an internal detail, so instead of writing coefficients by hand the three shapes the sky light
    /// needs (even, brighter upwards, brighter up and down) are fitted once against Unity's own Evaluate.
    void FitShapes()
    {
        const int n = 64;
        Vector3[] dirs = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float y = 1f - (i + 0.5f) * 2f / n, r = Mathf.Sqrt(1f - y * y), phi = i * 2.39996323f;
            dirs[i] = new Vector3(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r);
        }
        Color[] res = new Color[n];
        double[,] A = new double[n, 9];
        for (int k = 0; k < 9; k++)
        {
            SphericalHarmonicsL2 b = new SphericalHarmonicsL2();
            b[0, k] = 1f;
            b.Evaluate(dirs, res);
            for (int i = 0; i < n; i++) A[i, k] = res[i].r;
        }
        shConst = Fit(A, dirs, d => 1f);
        shUp = Fit(A, dirs, d => d.y);
        shUp2 = Fit(A, dirs, d => d.y * d.y);
    }

    static SphericalHarmonicsL2 Fit(double[,] A, Vector3[] dirs, System.Func<Vector3, float> f)
    {
        int n = dirs.Length;
        double[,] M = new double[9, 10];
        for (int r = 0; r < 9; r++)
        {
            for (int c = 0; c < 9; c++) { double s = 0; for (int i = 0; i < n; i++) s += A[i, r] * A[i, c]; M[r, c] = s + (r == c ? 1e-9 : 0); }
            double t = 0; for (int i = 0; i < n; i++) t += A[i, r] * f(dirs[i]); M[r, 9] = t;
        }
        for (int p = 0; p < 9; p++)
        {
            int best = p;
            for (int r = p + 1; r < 9; r++) if (System.Math.Abs(M[r, p]) > System.Math.Abs(M[best, p])) best = r;
            for (int c = 0; c < 10; c++) { double tmp = M[p, c]; M[p, c] = M[best, c]; M[best, c] = tmp; }
            if (System.Math.Abs(M[p, p]) < 1e-12) continue;
            for (int r = 0; r < 9; r++)
            {
                if (r == p) continue;
                double q = M[r, p] / M[p, p];
                for (int c = p; c < 10; c++) M[r, c] -= q * M[p, c];
            }
        }
        SphericalHarmonicsL2 sh = new SphericalHarmonicsL2();
        for (int k = 0; k < 9; k++)
        {
            float v = System.Math.Abs(M[k, k]) < 1e-12 ? 0f : (float)(M[k, 9] / M[k, k]);
            for (int c = 0; c < 3; c++) sh[c, k] = v;
        }
        return sh;
    }

    /// Sky colour from above, the horizon around and the ground below, as light from every side.
    SphericalHarmonicsL2 Gradient(Color up, Color mid, Color down)
    {
        SphericalHarmonicsL2 sh = new SphericalHarmonicsL2();
        for (int c = 0; c < 3; c++)
        {
            float s = up[c], e = mid[c], g = down[c], b = (s - g) * 0.5f, k = (s + g) * 0.5f - e;
            for (int i = 0; i < 9; i++) sh[c, i] = shConst[c, i] * e + shUp[c, i] * b + shUp2[c, i] * k;
        }
        return sh;
    }
}
