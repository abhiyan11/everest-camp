using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Keeps the game smooth on any PC: picks a quality level, then keeps adjusting it and the sharpness. Also listens for the keys that are not about moving.
public class NamcheGame : MonoBehaviour
{
    public enum Level { Low, Medium, High, Ultra }

    [System.Serializable] public class Place { public string name; public Vector3 at; public float heading; }

    public static NamcheGame Main;
    public NamchePlayer player;
    public NamcheHud hud;
    public NamcheMenu menu;
    public Place[] places = new Place[0];
    public string title = "Everest Camp";
    [Tooltip("The game lowers or raises detail to stay near this many frames per second.")]
    public int targetFps = 50;
    public bool automatic = true;
    public Level level = Level.Medium;

    struct Set { public float scaleMin, scaleMax, shadow, treeFar, plants, lod, pixelError; public int cascades, shadowMap; public bool ao; }
    static readonly Set[] Sets =
    {
        new Set { scaleMin = 0.50f, scaleMax = 0.70f, shadow = 45f,  cascades = 1, shadowMap = 1024, treeFar = 1800f, plants = 0.45f, lod = 0.55f, pixelError = 12f, ao = false },
        new Set { scaleMin = 0.60f, scaleMax = 0.85f, shadow = 100f, cascades = 2, shadowMap = 2048, treeFar = 3000f, plants = 0.75f, lod = 0.80f, pixelError = 9f, ao = true },
        new Set { scaleMin = 0.70f, scaleMax = 1.00f, shadow = 190f, cascades = 3, shadowMap = 2048, treeFar = 5000f, plants = 1.00f, lod = 1.20f, pixelError = 6f, ao = true },
        new Set { scaleMin = 0.85f, scaleMax = 1.00f, shadow = 400f, cascades = 4, shadowMap = 4096, treeFar = 8000f, plants = 1.40f, lod = 2.00f, pixelError = 4f, ao = true },
    };

    const float View = 0.85f;                                    // how far trees and plants are drawn, against the first version
    [HideInInspector] public float fps;
    public float RenderScale { get { return scale; } }
    UniversalRenderPipelineAsset urp;
    bool travelling;
    public bool Travelling => travelling;
    float time, slow, fast, scale;
    int frames;

    // project settings touched while playing, put back when play stops
    float oScale, oShadow, oLod;
    Level first = Level.Medium;                                  // what suits this graphics card
    int oCascade, oMap;
    readonly List<ScriptableRendererFeature> ao = new List<ScriptableRendererFeature>();
    readonly List<bool> aoWas = new List<bool>();

    void Awake() { Main = this; }

    static int GraphicsMemory()
    {
        int mem = SystemInfo.graphicsMemorySize;
        string gpu = SystemInfo.graphicsDeviceName;                 // graphics built into the processor report shared memory, so do not trust their size
        if (gpu.Contains("Intel") && !gpu.Contains("Arc") || gpu.Contains("Radeon(TM) Graphics") || gpu.Contains("Vega")) mem = Mathf.Min(mem, 2000);
        return mem;
    }

    /// Must be on before the map loads: otherwise every 8K picture is first read in full and memory runs out.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void StreamTextures()
    {
        QualitySettings.streamingMipmapsActive = true;
        QualitySettings.streamingMipmapsMemoryBudget = Mathf.Clamp(GraphicsMemory() * 0.6f, 500f, 3000f);
    }

    void Start()
    {
        urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (player != null) gameObject.AddComponent<NamcheGrass>().player = player;
        if (urp != null)
        {
            oScale = urp.renderScale; oShadow = urp.shadowDistance; oCascade = urp.shadowCascadeCount; oMap = urp.mainLightShadowmapResolution;
            foreach (ScriptableRendererFeature f in Resources.FindObjectsOfTypeAll<ScriptableRendererFeature>())
                if (f != null && f.name.Contains("Occlusion")) { ao.Add(f); aoWas.Add(f.isActive); }
        }
        oLod = QualitySettings.lodBias;
        QualitySettings.vSyncCount = 0;
        UseFps();
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;     // ground stays sharp at a low angle
        if (urp != null) { urp.fsrOverrideSharpness = true; urp.fsrSharpness = 1f; }
        Time.maximumDeltaTime = 0.1f;
        StreamTextures();
        int mem = GraphicsMemory();
        first = mem < 1500 ? Level.Low : mem < 5000 ? Level.Medium : mem < 9000 ? Level.High : Level.Ultra;
        if (automatic) level = first;
        if (NamcheSettings.Quality > 0) UseSettings(); else Apply();
    }

    void OnDisable()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (urp == null) return;
        urp.renderScale = oScale;
        urp.shadowDistance = oShadow;
        urp.shadowCascadeCount = oCascade;
        ShadowMap(oMap);
        for (int i = 0; i < ao.Count; i++) if (ao[i] != null) ao[i].SetActive(aoWas[i]);
        QualitySettings.lodBias = oLod;
    }

    void ShadowMap(int size)
    {
#if UNITY_6000_0_OR_NEWER
        urp.mainLightShadowmapResolution = size;
#endif
    }

    public void Apply()
    {
        Set s = Sets[(int)level];
        scale = (s.scaleMin + s.scaleMax) * 0.5f;
        if (urp != null)
        {
            urp.renderScale = scale;
            urp.shadowDistance = s.shadow;
            urp.shadowCascadeCount = s.cascades;
            ShadowMap(s.shadowMap);
            foreach (ScriptableRendererFeature f in ao) f.SetActive(s.ao);
            // Low: cheap FSR and SMAA. Above: STP, which also steadies the shimmer of leaves and grass
            Upscaler(urp, level != Level.Low);
        }
        Camera cam = player != null && player.cam != null ? player.cam : Camera.main;
        if (cam != null)
        {
            UniversalAdditionalCameraData cd = cam.GetUniversalAdditionalCameraData();
            cd.antialiasing = level == Level.Low ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.TemporalAntiAliasing;
            cd.antialiasingQuality = level == Level.Low ? AntialiasingQuality.Low : AntialiasingQuality.High;
        }
        Light sun = RenderSettings.sun;
        if (sun != null) sun.GetUniversalAdditionalLightData().softShadowQuality = level == Level.Low ? SoftShadowQuality.Low : level == Level.Medium ? SoftShadowQuality.Medium : SoftShadowQuality.High;
        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Include))
            if (l.type == LightType.Spot && l.name == "Headlight") l.shadows = level >= Level.High ? LightShadows.Soft : LightShadows.None;
        QualitySettings.lodBias = s.lod;
        Texture.SetGlobalAnisotropicFilteringLimits(level == Level.Low ? 2 : 4, level < Level.High ? 4 : 8);
        foreach (Terrain t in Terrain.activeTerrains)
        {
            t.heightmapPixelError = s.pixelError;
        }
        NamcheInstances inst = FindAnyObjectByType<NamcheInstances>();
        if (inst != null) { inst.treeFar = s.treeFar * View; inst.distanceScale = s.plants * View; inst.shadowRange = Mathf.Min(s.shadow, level == Level.Ultra ? 250f : level == Level.High ? 160f : 120f); }
        slow = fast = 0f;
    }

    /// Unity 6.7 picks the upscaler from a priority list on the pipeline asset that has no public setter, so it is set here
    /// by reflection: STP (sharp and steady, also smooths shimmering leaves) or FSR 1 (cheap, for Low).
    public static void Upscaler(UniversalRenderPipelineAsset urp, bool stp)
    {
        if (urp == null) return;
        try
        {
            System.Reflection.BindingFlags f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            System.Type t = typeof(UniversalRenderPipelineAsset);
            System.Reflection.FieldInfo list = t.GetField("m_UpscalerPriority", f), mode = t.GetField("m_ScalingMode", f);
            System.Type entry = t.GetNestedType("UpscalerPriorityEntry", System.Reflection.BindingFlags.NonPublic);
            if (list == null || entry == null)
            {
#pragma warning disable 618
                urp.upscalingFilter = stp ? UpscalingFilterSelection.STP : UpscalingFilterSelection.FSR;     // older Unity 6
#pragma warning restore 618
                return;
            }
            System.Collections.IList l = (System.Collections.IList)list.GetValue(urp);
            l.Clear();
            l.Add(System.Activator.CreateInstance(entry, stp ? "unity.stp" : "amd.fsr1", stp ? "Spatial-Temporal Post-Processing" : "FidelityFX Super Resolution 1.0"));
            if (mode != null) mode.SetValue(urp, System.Enum.ToObject(mode.FieldType, 1));       // upscaling, even at full render scale
        }
        catch (System.Exception e) { Debug.LogWarning("[Namche] could not choose the upscaler: " + e.Message); }
    }

    /// The graphics choice made in the menu.
    public void UseSettings()
    {
        automatic = NamcheSettings.Quality == 0;
        level = automatic ? first : (Level)(NamcheSettings.Quality - 1);
        Apply();
    }

    /// The frame limit from the menu; automatic quality aims a little lower so there is room to spare.
    public void UseFps()
    {
        Application.targetFrameRate = NamcheSettings.Fps;
        targetFps = Mathf.RoundToInt(NamcheSettings.Fps / 1.2f);
        slow = fast = 0f;
    }

    /// Brings a climber who passed out to the nearest place.
    public void Rescue(Vector3 from)
    {
        Place best = null;
        foreach (Place p in places) if (best == null || (p.at - from).sqrMagnitude < (best.at - from).sqrMagnitude) best = p;
        if (best != null && !travelling) StartCoroutine(Go(best, "YOU PASSED OUT"));
    }

    public static string Height(Vector3 p) { return Mathf.RoundToInt(p.y + 3000f).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " m"; }
    public void Travel(int place) { if (!KhumbuFlight.Riding && !travelling && place >= 0 && place < places.Length) StartCoroutine(Go(places[place])); }

    /// Fades out, moves the climber and the last vehicle, and shows the name of the place.
    System.Collections.IEnumerator Go(Place p, string said = null)
    {
        travelling = true;
        hud.CloseMap();
        NamcheSounds.UI("UI_Start", 0.5f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f) { hud.Black(t); yield return null; }
        hud.Black(1f);
        player.Travel(p.at, p.heading);
        yield return new WaitForSecondsRealtime(0.4f);
        hud.Card(said ?? p.name, said != null ? "woke up at " + p.name : Height(p.at));
        for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.6f) { hud.Black(t); yield return null; }
        hud.Black(0f);
        travelling = false;
    }

    void Update()
    {
        Measure();
        if (NamcheLoading.Active || menu == null || hud == null || menu.Open || NamcheShop.Open) return;
        int n = NamcheInput.Number;
        if (n > 0) Travel(n - 1);
        if (NamcheInput.Map && !travelling && !KhumbuFlight.Riding) hud.ToggleMap();
        if (NamcheInput.Escape) { if (hud.MapOpen) hud.CloseMap(); else menu.OpenPause(); return; }
        if (NamcheInput.Click && Cursor.lockState != CursorLockMode.Locked && !NamcheInput.Scripted) NamchePlayer.Lock(true);
        if (NamcheInput.Help) hud.Hints();
        if (NamcheInput.Quality)                                   // automatic, Low, Medium, High, Ultra
        {
            NamcheSettings.Quality = (NamcheSettings.Quality + 1) % 5;
            UseSettings();
            NamcheSettings.Save();
            hud.Card(automatic ? "Automatic" : level.ToString(), "graphics quality");
        }
    }

    /// Alt-Tab pauses the game instead of letting it run on.
    void OnApplicationFocus(bool on)
    {
        if (!on && !Application.isEditor && !NamcheInput.Scripted && !NamcheLoading.Active && menu != null && !menu.Open && Time.timeSinceLevelLoad > 2f) menu.OpenPause();
    }

    void Measure()
    {
        frames++;
        time += Time.unscaledDeltaTime;
        if (time >= 0.5f)
        {
            fps = frames / time;
            frames = 0;
            time = 0f;
            if (automatic && Time.timeSinceLevelLoad > 4f && Time.timeScale > 0f) Adjust();
        }
    }

    void Adjust()
    {
        Set s = Sets[(int)level];
        float ratio = fps / targetFps;
        if (ratio < 0.95f) scale -= ratio < 0.75f ? 0.06f : 0.03f;
        else if (ratio > 1.12f) scale += 0.02f;
        scale = Mathf.Clamp(scale, s.scaleMin, s.scaleMax);
        if (urp != null && Mathf.Abs(urp.renderScale - scale) > 0.015f) urp.renderScale = scale;
        // already as soft as allowed and still slow: go down a level. Sharp and fast for a while: go up one.
        slow = ratio < 0.88f && scale <= s.scaleMin + 0.001f ? slow + 0.5f : 0f;
        fast = ratio > 1.15f && scale >= s.scaleMax - 0.001f ? fast + 0.5f : 0f;
        if (slow > 2.5f && level > Level.Low) { level--; Apply(); }
        else if (fast > 12f && level < Level.Ultra) { level++; Apply(); }
    }
}
