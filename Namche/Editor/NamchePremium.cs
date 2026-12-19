using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Vehicles, sounds, mini map, start menu views, cloud shadows and birds.
public static partial class NamcheSetup
{
    // The names shown in the game. Change them here.
    const string NameCar = "Scorpio 4x4", NamePickup = "hill pickup", NameBike = "Crossfire", NameBike2 = "VR trail bike";

    static AudioClip[] Sounds()
    {
        List<AudioClip> all = new List<AudioClip>();
        string dir = Path.Combine(Application.dataPath, "Namche/Audio");
        if (!Directory.Exists(dir)) { Warn("the Audio folder is missing"); return new AudioClip[0]; }
        foreach (string f in Directory.GetFiles(dir, "*.wav"))
        {
            string path = Root + "/Audio/" + Path.GetFileName(f), n = Path.GetFileNameWithoutExtension(f);
            AudioImporter a = AssetImporter.GetAtPath(path) as AudioImporter;
            if (a == null) continue;
            if (a.userData != "namche5")
            {
                bool music = n == "Theme", big = new FileInfo(f).Length > 400000;
                AudioImporterSampleSettings s = a.defaultSampleSettings;
                s.loadType = music ? AudioClipLoadType.Streaming : big ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = big ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
                s.quality = music ? 0.8f : 0.6f;
                a.defaultSampleSettings = s;
                a.userData = "namche5";
                a.SaveAndReimport();
            }
            all.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
        }
        return all.ToArray();
    }

    // ------------------------------------------------------------------ cars
    static Material CarMaterial(string part, Color paint, string file)
    {
        string name = part == "Paint" ? "M_Paint_" + file : "M_Car_" + part, path = Gen + "/Materials/" + name + ".mat";
        Material had;
        if (carMats.TryGetValue(name, out had)) return had;
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        Color c = Color.grey;
        float metal = 0f, smooth = 0.35f;
        switch (part)
        {
            case "Paint": c = paint; metal = 0.35f; smooth = 0.88f; break;
            case "Trim": c = new Color(0.055f, 0.055f, 0.06f); smooth = 0.38f; break;
            case "Glass": c = new Color(0.03f, 0.045f, 0.05f, 0.50f); smooth = 0.96f; break;
            case "Chrome": c = new Color(0.80f, 0.81f, 0.83f); metal = 1f; smooth = 0.90f; break;
            case "Rubber": c = new Color(0.06f, 0.058f, 0.055f); smooth = 0.18f; break;
            case "Rim": c = new Color(0.55f, 0.56f, 0.58f); metal = 0.9f; smooth = 0.68f; break;
            case "Lamp": c = new Color(0.92f, 0.95f, 1f); smooth = 0.95f; break;
            case "Tail": c = new Color(0.55f, 0.02f, 0.02f); smooth = 0.9f; break;
            case "Amber": c = new Color(0.95f, 0.42f, 0.05f); smooth = 0.75f; break;
            case "Seat": c = new Color(0.30f, 0.26f, 0.22f); smooth = 0.3f; break;
            case "Inside": c = new Color(0.12f, 0.12f, 0.13f); smooth = 0.25f; break;
            case "Plate": c = new Color(0.62f, 0.04f, 0.04f); smooth = 0.5f; break;
            case "White": c = new Color(0.86f, 0.86f, 0.84f); smooth = 0.4f; break;
            case "Canvas": c = new Color(0.30f, 0.34f, 0.19f); smooth = 0.15f; break;
            case "Wood": c = new Color(0.45f, 0.30f, 0.17f); smooth = 0.2f; break;
            case "Blue": c = new Color(0.06f, 0.20f, 0.62f); smooth = 0.6f; break;
            default: Warn("unknown car material " + part); break;
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", smooth);
        if (part == "Lamp" || part == "Tail")
        {
            m.SetColor("_EmissionColor", part == "Lamp" ? new Color(0.9f, 0.95f, 1f) * 0.9f : new Color(0.5f, 0.01f, 0.01f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        if (part == "Glass")
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        return carMats[name] = Save(m, path);
    }

    static readonly Dictionary<string, Material> carMats = new Dictionary<string, Material>();

    static PhysicsMaterial carSlip;

    static void Solid(GameObject g, Vector3 at, Vector3 size, PhysicsMaterial pm)
    {
        BoxCollider b = g.AddComponent<BoxCollider>();
        b.center = at;
        b.size = size;
        b.sharedMaterial = pm;
    }

    static NamcheCar Car(string file, string paintName, Color paint, Vector3 spot, float heading)
    {
        bool suv = file == "SM_Hill4x4";
        GameObject model = Bring(file, false);
        if (model == null) return null;
        Transform wheel = Find(model, "Car_Wheel_LOD0"), back = Find(model, "Car_Back_LOD0"), doorT = Find(model, "Car_Door_LOD0"), steerT = Find(model, "Car_Steer_LOD0");
        if (wheel.position.z < back.position.z) model.transform.rotation = Quaternion.Euler(0, 180f, 0) * model.transform.rotation;
        if (wheel.position.x < 0f) Warn(file + " came in mirrored");
        GameObject car = new GameObject(suv ? "Hill 4x4" : "Hill pickup");
        Vector3 f = wheel.position, r = back.position;
        float track = Mathf.Abs(f.x), radius = f.y;
        List<Renderer>[] rs = { new List<Renderer>(), new List<Renderer>() };
        Transform bodyP = Pivot("Body", car.transform, Vector3.zero), doorP = Pivot("Driver's door", car.transform, doorT.position), steerP = Pivot("Steering wheel", car.transform, steerT.position);
        Transform[] hubs = new Transform[4], wheels = new Transform[4];
        string[] names = { "Front left", "Front right", "Rear left", "Rear right" };
        for (int i = 0; i < 4; i++)
        {
            hubs[i] = Pivot(names[i], car.transform, new Vector3(i % 2 == 0 ? -track : track, radius, i < 2 ? f.z : r.z));
            wheels[i] = Pivot("Wheel", hubs[i], Vector3.zero);
        }
        foreach (MeshRenderer m in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            int lod = m.name.EndsWith("LOD1") ? 1 : 0;
            if (m.name.StartsWith("Car_Back")) continue;
            Material[] a = m.sharedMaterials;
            for (int k = 0; k < a.Length; k++) a[k] = CarMaterial(a[k] == null ? "?" : a[k].name.Split('.')[0].Replace("V_", ""), paint, paintName);
            m.sharedMaterials = a;
            if (m.name.StartsWith("Car_Wheel"))
            {
                Quaternion rest = m.transform.rotation;
                Vector3 scale = m.transform.lossyScale;
                for (int i = 0; i < 4; i++)
                {
                    GameObject w = new GameObject("Tyre " + lod);
                    w.transform.SetParent(wheels[i], false);
                    w.transform.localRotation = Quaternion.Euler(0, i % 2 == 0 ? 180f : 0f, 0) * rest;
                    w.transform.localScale = scale;
                    w.AddComponent<MeshFilter>().sharedMesh = m.GetComponent<MeshFilter>().sharedMesh;
                    MeshRenderer wr = w.AddComponent<MeshRenderer>();
                    wr.sharedMaterials = a;
                    rs[lod].Add(wr);
                }
                continue;
            }
            m.transform.SetParent(m.name.StartsWith("Car_Door") ? doorP : m.name.StartsWith("Car_Steer") ? steerP : bodyP, true);
            rs[lod].Add(m);
        }
        Object.DestroyImmediate(model);
        LODGroup lg = car.AddComponent<LODGroup>();
        lg.SetLODs(new[] { new LOD(0.20f, rs[0].ToArray()), new LOD(0.008f, rs[1].ToArray()) });
        lg.RecalculateBounds();

        PhysicsMaterial pm = carSlip;
        if (pm == null)
        {
            pm = new PhysicsMaterial("Car");
            pm.dynamicFriction = pm.staticFriction = 0.25f;
            pm.frictionCombine = PhysicsMaterialCombine.Average;
            pm = carSlip = Save(pm, Gen + "/Car.physicMaterial");
        }
        Solid(car, new Vector3(0, 0.83f, suv ? -0.02f : -0.06f), suv ? new Vector3(1.78f, 0.58f, 4.30f) : new Vector3(1.70f, 0.58f, 4.75f), pm);
        if (suv) Solid(car, new Vector3(0, 1.52f, -0.80f), new Vector3(1.46f, 0.80f, 2.50f), pm);
        else { Solid(car, new Vector3(0, 1.48f, 0.15f), new Vector3(1.42f, 0.72f, 1.05f), pm); Solid(car, new Vector3(0, 1.08f, -1.48f), new Vector3(1.74f, 0.40f, 1.96f), pm); }
        Rigidbody rb = car.AddComponent<Rigidbody>();
        rb.mass = suv ? 1850f : 1700f;

        NamcheCar c = car.AddComponent<NamcheCar>();
        c.hubs = hubs;
        c.wheels = wheels;
        c.door = doorP;
        c.steering = steerP;
        c.radius = radius;
        c.mass = rb.mass;
        c.isCar = true;
        c.rideName = suv ? NameCar : NamePickup;
        c.seat = new Vector3(0.36f, 0.89f, suv ? -0.04f : 0.06f);
        c.doorAt = new Vector3(1.45f, 0, suv ? 0.40f : 0.48f);
        c.exitSide = 1f;
        c.exitAt = 1.9f;
        c.reach = 1.9f;
        c.mountTime = 1.7f;
        c.camDistance = suv ? 6.4f : 6.8f;
        c.camHeight = 1.75f;
        if (!suv) { c.power = 70000f; c.maxPull = 9500f; c.topSpeed = 32f; c.corner = 5.6f; }
        c.dust = Dust(Pivot("Dust", car.transform, new Vector3(0, 0.1f, r.z - 0.4f)).gameObject);
        c.lamps = new Light[2];
        for (int i = 0; i < 2; i++)
        {
            Light l = c.lamps[i] = Pivot("Headlight", car.transform, new Vector3(i == 0 ? -0.62f : 0.62f, 0.85f, f.z + 0.85f)).gameObject.AddComponent<Light>();
            l.transform.localRotation = Quaternion.Euler(6f, i == 0 ? -4f : 4f, 0);
            l.type = LightType.Spot;
            l.range = 70f;
            l.spotAngle = 58f;
            l.intensity = 90f;
            l.color = new Color(1f, 0.95f, 0.86f);
            l.shadows = LightShadows.None;
            l.enabled = false;
        }
        SetLayer(car, NamchePlayer.ActorLayer);
        RaycastHit h;
        Vector3 n = Physics.Raycast(new Vector3(spot.x, 3000f, spot.z), Vector3.down, out h, 6000f, NamchePlayer.SolidMask) ? h.normal : Vector3.up;
        if (h.collider != null) spot.y = h.point.y;
        car.transform.SetPositionAndRotation(spot + Vector3.up * 0.12f, Quaternion.LookRotation(Vector3.ProjectOnPlane(Quaternion.Euler(0, heading, 0) * Vector3.forward, n), n));
        return c;
    }

    static void Vehicles(Vector3 village, Quaternion look)
    {
        Step("Vehicles", 0, 1);
        carMats.Clear();
        carSlip = null;
        Color graphite = new Color(0.075f, 0.085f, 0.10f), white = new Color(0.82f, 0.83f, 0.83f), green = new Color(0.07f, 0.16f, 0.12f);
        Car("SM_Hill4x4", "Red", new Color(0.36f, 0.018f, 0.022f), OpenSpot(village + look * new Vector3(-4.6f, 0, 4.0f), 2.2f), 101f - 22f);
        Car("SM_Pickup", "White", white, OpenSpot(village + look * new Vector3(-9.5f, 0, -5f), 2.4f), 101f + 35f);
        Car("SM_Hill4x4", "Green", green, OpenSpot(new Vector3(2943f, 240f, 2306f), 2.4f), 22f + 30f);
        Car("SM_Pickup", "White", white, OpenSpot(new Vector3(-29f, 544f, -356f), 2.6f), 112f + 25f);
        Car("SM_Hill4x4", "Graphite", graphite, OnLand(stuntAt + Quaternion.Euler(0, stuntTurn, 0) * new Vector3(-6.5f, 0, -15f)), stuntTurn);
        GameObject b = Bike("VR trail bike", "M_Bike2", "T_Bike2_D", NameBike2);
        if (b == null) return;
        Vector3 at = OnLand(stuntAt + Quaternion.Euler(0, stuntTurn, 0) * new Vector3(3.6f, 0, -14f));
        b.transform.SetPositionAndRotation(at + Vector3.up * 0.08f, Quaternion.Euler(0, stuntTurn - 12f, 0));
        NamcheBike b2 = b.GetComponent<NamcheBike>();
        b2.power = 12500f;
        b2.maxPull = 1650f;                                                   // pulls harder, but is slower at the top
    }

    // ------------------------------------------------------------------ the picture for the mini map
    static Texture2D MapPicture(string name)
    {
        Step("Mini map", 0, 1);
        string path = "Assets/Namche/Loading/" + name + ".jpg";                 // drawn by map30.py from the same data as the world, so every house is where it really stands
        TextureImporter m = AssetImporter.GetAtPath(path) as TextureImporter;
        if (m == null) { Warn(path + " is missing"); return null; }
        if (m.maxTextureSize != 8192 || m.wrapMode != TextureWrapMode.Clamp)
        {
            m.maxTextureSize = 8192;
            m.wrapMode = TextureWrapMode.Clamp;
            m.mipmapEnabled = true;
            m.streamingMipmaps = false;
            m.anisoLevel = 1;
            m.textureCompression = TextureImporterCompression.Compressed;
            m.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static float Land(float x, float z)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 p = t.transform.position, s = t.terrainData.size;
            if (x >= p.x && x < p.x + s.x && z >= p.z && z < p.z + s.z) return t.terrainData.GetInterpolatedHeight((x - p.x) / s.x, (z - p.z) / s.z) + p.y;
        }
        return 9999f;
    }

    // ------------------------------------------------------------------ sky, light and birds
    static float Noise(float x, float y, int period) { return Mathf.PerlinNoise(x, y) * (1 - x / period) * (1 - y / period) + Mathf.PerlinNoise(x - period + 40, y) * (x / period) * (1 - y / period) + Mathf.PerlinNoise(x, y - period + 40) * (1 - x / period) * (y / period) + Mathf.PerlinNoise(x - period + 40, y - period + 40) * (x / period) * (y / period); }

    static void Nature()
    {
        const int n = 512;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n, v = (float)y / n, c = 0.60f * Noise(u * 4, v * 4, 4) + 0.28f * Noise(u * 10 + 0, v * 10, 10) + 0.12f * Noise(u * 26, v * 26, 26);
                float k = Mathf.Lerp(1f, 0.62f, Mathf.SmoothStep(0f, 1f, (c - 0.50f) / 0.12f));
                t.SetPixel(x, y, new Color(k, k, k, k));
            }
        t.wrapMode = TextureWrapMode.Repeat;
        t.Apply();
        t = Save(t, Gen + "/CloudShadows.asset");
        Light sun = RenderSettings.sun;
        sun.cookie = t;
        UniversalAdditionalLightData d = sun.GetUniversalAdditionalLightData();
        d.lightCookieSize = new Vector2(2600f, 2600f);
        GameObject g = new GameObject("Nature");
        NamcheNature a = g.AddComponent<NamcheNature>();
        a.sun = sun;
        Material b = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        b.SetColor("_BaseColor", new Color(0.07f, 0.07f, 0.08f));
        b.SetFloat("_Cull", 0f);
        a.birdMaterial = Save(b, Gen + "/Materials/M_Bird.mat");
        a.dustMaterial = dustMade;

        // weather: rain streaks and snowflakes drawn around the camera
        GameObject wg = new GameObject("Weather");
        NamcheWeather w = wg.AddComponent<NamcheWeather>();
        w.nature = a;
        w.rainMaterial = FallingMaterial("Rain", 16, 128, (x, y) => { float u = 1f - Mathf.Abs(x - 7.5f) / 8f, v = Mathf.Sin(y / 127f * Mathf.PI); return u * u * v; });
        w.snowMaterial = FallingMaterial("Snow", 64, 64, (x, y) => { float d = Mathf.Clamp01(1f - new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f); return d * d * (3f - 2f * d); });
    }

    static Material FallingMaterial(string n, int w, int h, System.Func<int, int, float> alpha)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, true);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(alpha(x, y))));
        t.wrapMode = TextureWrapMode.Clamp;
        t.Apply();
        Save(t, Gen + "/" + n + ".asset");
        Material m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        m.SetTexture("_BaseMap", t);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        return Save(m, Gen + "/Materials/M_" + n + ".mat");
    }

    static NamcheMenu.Shot View(float x, float y, float z, float heading, float pitch, float slide, float forward, float lens = 42f)
    {
        Quaternion q = Quaternion.Euler(0, heading, 0);
        NamcheMenu.Shot s = new NamcheMenu.Shot();
        Vector3 p = new Vector3(x, y, z);
        s.from = p - q * Vector3.right * slide;
        s.to = p + q * (Vector3.right * slide + Vector3.forward * forward);
        s.from.y = Mathf.Max(s.from.y, Land(s.from.x, s.from.z) + 1.4f);
        s.to.y = Mathf.Max(s.to.y, Land(s.to.x, s.to.z) + 1.4f);
        s.lookFrom = new Vector2(heading + 4f, pitch);
        s.lookTo = new Vector2(heading - 4f, pitch);
        s.view = lens;
        return s;
    }

    /// Screen display, menu, sounds and nature, joined to the game object.
    static void Premium(NamcheGame game, NamchePlayer player, Vector3 village, Quaternion look)
    {
        Step("Menu, sounds and map", 0, 1);
        GameObject g = game.gameObject;
        g.AddComponent<NamcheSounds>().clips = Sounds();
        NamcheHud hud = g.AddComponent<NamcheHud>();
        hud.game = game;
        hud.player = player;
        hud.map = MapPicture("Map");
        Material paper = new Material(Shader.Find("Namche/MiniMap"));
        paper.SetTexture("_Near", MapPicture("MapVillage"));
        float all = man.mapHalf * 2f;                                            // the sharp picture: 2048 m from -1225, -1194
        paper.SetVector("_NearAt", new Vector4((-1225f + man.mapHalf) / all, (-1194f + man.mapHalf) / all, 2048f / all, 2048f / all));
        hud.mapMaterial = Save(paper, Gen + "/Materials/M_MiniMap.mat");
        hud.mapMin = new Vector2(-man.mapHalf, -man.mapHalf);
        hud.mapSize = new Vector2(man.mapHalf * 2f, man.mapHalf * 2f);
        NamcheMenu menu = g.AddComponent<NamcheMenu>();
        menu.game = game;
        menu.hud = hud;
        menu.title = GameName.ToUpperInvariant();
        menu.pictures = new[] { Art("L_village.jpg"), Art("L_meadow.jpg"), Art("L_monastery.jpg"), Art("L_river.jpg"), Art("L_shrine.jpg"), Art("L_lake.jpg"), Art("L_aerial.jpg"), Art("L_cloth.jpg"), Art("L_arms.jpg") };
        NamcheMenu.Shot hero = new NamcheMenu.Shot();
        hero.from = village + look * new Vector3(4.6f, 1.15f, 7.6f);
        hero.to = village + look * new Vector3(2.4f, 1.35f, 7.0f);
        hero.from.y = Mathf.Max(hero.from.y, Land(hero.from.x, hero.from.z) + 0.9f);
        hero.to.y = Mathf.Max(hero.to.y, Land(hero.to.x, hero.to.z) + 0.9f);
        hero.lookFrom = new Vector2(101f + 180f + 14f, -1f);
        hero.lookTo = new Vector2(101f + 180f + 2f, -1f);
        hero.view = 46f;
        menu.shots = new[]
        {
            View(-600f, 559f, -165f, 101f, -3f, 7f, 6f, 45f), hero,
            View(-36f, 544f, -362f, 112f, -6f, 5f, 5f, 45f), View(2936f, 242f, 2306f, 22f, -6f, 4f, 5f, 45f),
            View(5064f, 874f, 3112f, 166f, -8f, 4f, 4f, 45f), View(-285f, 819f, 818f, 108f, -6f, 8f, 8f, 45f),
            View(395f, 72f, -1290f, 47f, -2f, 8f, 10f, 45f), View(-1900f, 1450f, -2500f, 62f, 8f, 90f, 160f, 45f),
        };
        game.hud = hud;
        game.menu = menu;
        NamcheVoice voice = player.gameObject.AddComponent<NamcheVoice>();
        voice.player = player;
        voice.bells = new[] { new Vector3(-10f, 552f, -372f), new Vector3(5067f, 876f, 3100f) };
        Material none = new Material(Shader.Find("Universal Render Pipeline/Unlit"));                // worn by the backpack in a car: every pixel is cut away
        none.SetColor("_BaseColor", new Color(0, 0, 0, 0));
        none.SetFloat("_AlphaClip", 1f);
        none.SetFloat("_Cutoff", 0.9f);
        none.EnableKeyword("_ALPHATEST_ON");
        none.SetOverrideTag("RenderType", "TransparentCutout");
        none.renderQueue = (int)RenderQueue.AlphaTest;
        player.body.hidden = Save(none, Gen + "/Materials/M_Hidden.mat");
        Nature();
    }
}
