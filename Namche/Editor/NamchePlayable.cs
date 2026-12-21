using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// The second half of the setup: climber, bike, game rules and the Windows build.
public static partial class NamcheSetup
{
    /// The name on the window, the .exe and the title shown when the game starts.
    public const string GameName = "Everest Camp";

    [MenuItem("Namche/Make a Windows game (.exe)")]
    public static void MakeGame()
    {
        string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "EverestCamp_Windows");
        if (BuildGame(dir)) EditorUtility.RevealInFinder(Path.Combine(dir, GameName + ".exe"));
    }

    public static bool BuildGame(string dir)
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "Namche/Namche.unity"))) { Debug.LogError("[Namche] build the map first"); return false; }
        PlayerSettings.productName = GameName;
        // no static batching: the SRP batcher already draws these cheaply. If the build crashes with "Failed to create 2D texture", run it with -batchmode -nographics
        System.Reflection.MethodInfo batching = typeof(PlayerSettings).GetMethod("SetBatchingForPlatform", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (batching != null) batching.Invoke(null, new object[] { BuildTarget.StandaloneWindows64, 0, 0 });
        else Debug.LogWarning("[Namche] could not turn static batching off");
        BuildPlayerOptions o = new BuildPlayerOptions();
        o.scenes = Scenes();
        o.locationPathName = Path.Combine(dir, GameName + ".exe");
        o.target = BuildTarget.StandaloneWindows64;
        o.options = BuildOptions.CompressWithLz4;
        BuildSummary s = BuildPipeline.BuildPlayer(o).summary;
        Debug.Log("[Namche] Windows game: " + s.result + ", " + s.totalSize / 1000000 + " MB, " + s.totalErrors + " error(s)");
        return s.result == BuildResult.Succeeded;
    }

    static Material LitMaterial(string name, string prefix, bool emission)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", Tex(prefix + "_D"));
        m.SetColor("_BaseColor", Color.white);
        if (File.Exists(Path.Combine(Application.dataPath, "Namche/Textures/" + prefix + "_N.jpg")))
        {
            m.SetTexture("_BumpMap", Tex(prefix + "_N"));
            m.EnableKeyword("_NORMALMAP");
        }
        Texture2D k = Tex(prefix + "_Mask");
        m.SetTexture("_MetallicGlossMap", k);
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.SetTexture("_OcclusionMap", k);
        m.EnableKeyword("_OCCLUSIONMAP");
        m.SetFloat("_Smoothness", 1f);
        if (emission)
        {
            m.SetTexture("_EmissionMap", Tex(prefix + "_E"));
            m.SetColor("_EmissionColor", Color.white * 2f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        return Save(m, Gen + "/Materials/" + name + ".mat");
    }

    static GameObject Bring(string file, bool rig)
    {
        string path = Root + "/Models/" + file + ".fbx";
        ModelImporter m = AssetImporter.GetAtPath(path) as ModelImporter;
        if (m == null) { Warn("model not found by Unity: " + file); return null; }
        if (m.userData != "namche2")
        {
            m.globalScale = 1f;
            m.useFileScale = true;
            m.importCameras = m.importLights = m.importAnimation = false;
            m.animationType = rig ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            m.optimizeGameObjects = false;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.CalculateMikk;
            m.isReadable = false;
            m.userData = "namche2";
            m.SaveAndReimport();
        }
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (LODGroup l in g.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(l);
        foreach (Animator a in g.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
        return g;
    }

    static Transform Find(GameObject g, string name)
    {
        foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        Warn(g.name + " has no part called " + name);
        return null;
    }

    static void Face(GameObject g, Transform front, Transform back)      // turn the model so it looks along +Z
    {
        Vector3 f = front.position - back.position;
        f.y = 0f;
        g.transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(f, Vector3.forward, Vector3.up), Vector3.up) * g.transform.rotation;
    }

    static void SetLayer(GameObject g, int layer) { foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }

    static GameObject Climber()
    {
        GameObject model = Bring("SK_Climber", true);
        if (model == null) return null;
        Dictionary<string, Material> mats = new Dictionary<string, Material>();
        foreach (string k in new[] { "Head", "Jacket", "Clothing", "Pack", "Gear" }) mats["M_Climber_" + k] = LitMaterial("M_Climber_" + k, "T_Climber_" + k, false);
        Material hair = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        hair.SetTexture("_BaseMap", Tex("T_Climber_Hair_D"));
        hair.SetFloat("_Smoothness", 0.35f);
        hair.SetFloat("_AlphaClip", 1f);
        hair.SetFloat("_Cutoff", 0.35f);
        hair.SetFloat("_Cull", 0f);
        hair.EnableKeyword("_ALPHATEST_ON");
        hair.SetOverrideTag("RenderType", "TransparentCutout");
        hair.renderQueue = (int)RenderQueue.AlphaTest;
        mats["M_Climber_Hair"] = Save(hair, Gen + "/Materials/M_Climber_Hair.mat");

        Face(model, Find(model, "ToeL"), Find(model, "FootL"));
        GameObject player = new GameObject("Player");
        GameObject body = new GameObject("Climber");
        body.transform.SetParent(player.transform, false);
        model.transform.SetParent(body.transform, true);
        NamcheBody nb = body.AddComponent<NamcheBody>();
        LOD[] lods = new LOD[3];
        float[] until = { 0.42f, 0.14f, 0.008f };
        List<GameObject> axes = new List<GameObject>();
        for (int i = 0; i < 3; i++)
        {
            List<Renderer> rs = new List<Renderer>();
            foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.name.EndsWith("_LOD" + i)) continue;
                Material[] a = r.sharedMaterials;
                for (int k = 0; k < a.Length; k++)
                {
                    string n = a[k] == null ? "" : a[k].name.Split('.')[0];
                    if (!mats.TryGetValue(n, out a[k])) Warn("the climber has an unknown material: " + n);
                }
                r.sharedMaterials = a;
                r.quality = SkinQuality.Bone4;
                r.skinnedMotionVectors = false;
                Bounds b = r.localBounds;
                b.Expand(1.6f);                                  // arms and legs move outside the rest pose
                r.localBounds = b;
                rs.Add(r);
                if (r.name.StartsWith("Axe")) axes.Add(r.gameObject);
            }
            if (rs.Count != 2) Warn("the climber's detail level " + i + " has " + rs.Count + " parts, expected 2");
            lods[i] = new LOD(until[i], rs.ToArray());
        }
        nb.iceAxe = axes.ToArray();
        LODGroup lg = body.AddComponent<LODGroup>();
        lg.SetLODs(lods);
        lg.RecalculateBounds();
        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.3f;
        cc.center = new Vector3(0, 0.95f, 0);
        cc.slopeLimit = 50f;
        cc.stepOffset = 0.4f;
        cc.skinWidth = 0.04f;
        cc.minMoveDistance = 0f;
        player.AddComponent<NamchePlayer>().body = nb;
        SetLayer(player, NamchePlayer.ActorLayer);
        return player;
    }

    static Transform Pivot(string name, Transform parent, Vector3 at)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = at;
        return t;
    }

    static GameObject Bike(string called = "Crossfire bike", string material = "M_Bike", string picture = null, string shown = NameBike)
    {
        GameObject model = Bring("SK_Bike", false);
        if (model == null) return null;
        Material mat = LitMaterial(material, "T_Bike", true);
        if (picture != null) { mat.SetTexture("_BaseMap", Tex(picture)); EditorUtility.SetDirty(mat); }
        Face(model, Find(model, "Bike_WheelF_LOD0"), Find(model, "Bike_WheelR_LOD0"));
        GameObject bike = new GameObject(called);
        Vector3 hubF = new Vector3(0, 0.345f, 0.735f), hubR = new Vector3(0, 0.325f, -0.715f), steerAt = new Vector3(0, 0.895f, 0.404f), swingAt = new Vector3(0, 0.425f, -0.135f);
        Transform steer = Pivot("Steering", bike.transform, steerAt), swing = Pivot("Swingarm", bike.transform, swingAt), frame = Pivot("Frame", bike.transform, Vector3.zero);
        Transform low = Pivot("Fork legs", steer, hubF - steerAt), wf = Pivot("Front wheel", steer, hubF - steerAt), wr = Pivot("Rear wheel", swing, hubR - swingAt);
        List<Renderer>[] rs = { new List<Renderer>(), new List<Renderer>() };
        foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = r.name;
            Transform to = n.Contains("WheelF") ? wf : n.Contains("WheelR") ? wr : n.Contains("ForkLow") ? low : n.Contains("Fork") ? steer : n.Contains("Swingarm") ? swing : frame;
            if ((r.transform.position - to.position).magnitude > 0.01f) Warn("bike part " + n + " is " + (r.transform.position - to.position).magnitude.ToString("F2") + " m out of place");
            r.transform.SetParent(to, true);
            r.sharedMaterial = mat;
            rs[n.EndsWith("LOD1") ? 1 : 0].Add(r);
        }
        Object.DestroyImmediate(model);
        if (rs[0].Count != 6 || rs[1].Count != 6) Warn("the bike has " + rs[0].Count + " + " + rs[1].Count + " parts, expected 6 + 6");
        LODGroup lg = bike.AddComponent<LODGroup>();
        lg.SetLODs(new[] { new LOD(0.18f, rs[0].ToArray()), new LOD(0.006f, rs[1].ToArray()) });
        lg.RecalculateBounds();

        Rigidbody rb = bike.AddComponent<Rigidbody>();
        rb.mass = 117f;
        rb.useGravity = true;
        CapsuleCollider c = bike.AddComponent<CapsuleCollider>();
        c.direction = 2;
        c.center = new Vector3(0, 0.66f, -0.02f);
        c.radius = 0.21f;
        c.height = 1.75f;
        PhysicsMaterial pm = new PhysicsMaterial("Bike");
        pm.dynamicFriction = pm.staticFriction = 0.15f;
        pm.frictionCombine = PhysicsMaterialCombine.Minimum;
        c.sharedMaterial = Save(pm, Gen + "/" + material + ".physicMaterial");

        NamcheBike b = bike.AddComponent<NamcheBike>();
        b.rideName = shown;
        b.steer = steer; b.forkLow = low; b.frontWheel = wf; b.rearWheel = wr; b.swingarm = swing;
        b.gripL = Pivot("Grip L", steer, new Vector3(-0.32f, 1.135f, 0.237f) - steerAt);
        b.gripR = Pivot("Grip R", steer, new Vector3(0.32f, 1.135f, 0.237f) - steerAt);
        b.pegL = Pivot("Peg L", bike.transform, new Vector3(-0.20f, 0.37f, -0.095f));
        b.pegR = Pivot("Peg R", bike.transform, new Vector3(0.20f, 0.37f, -0.095f));
        b.dust = Dust(Pivot("Dust", bike.transform, new Vector3(0, 0.06f, -0.85f)).gameObject);
        Light l = Pivot("Headlight", steer, new Vector3(0, 0.95f, 0.66f) - steerAt).gameObject.AddComponent<Light>();
        l.transform.localRotation = Quaternion.Euler(9f, 0, 0);
        l.type = LightType.Spot;
        l.range = 60f;
        l.spotAngle = 62f;
        l.intensity = 60f;
        l.color = new Color(0.92f, 0.96f, 1f);
        l.shadows = LightShadows.None;
        l.enabled = false;
        SetLayer(bike, NamchePlayer.ActorLayer);
        return bike;
    }

    static ParticleSystem Dust(GameObject g)
    {
        if (dustMade != null) return DustOn(g);
        Texture2D t = new Texture2D(64, 64, TextureFormat.RGBA32, true);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float d = Mathf.Clamp01(1f - new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f), n = Mathf.PerlinNoise(x * 0.11f, y * 0.11f);
                t.SetPixel(x, y, new Color(1, 1, 1, d * d * (0.45f + 0.55f * n)));
            }
        t.Apply();
        Save(t, Gen + "/Dust.asset");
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
        dustMade = Save(m, Gen + "/Materials/M_Dust.mat");
        return DustOn(g);
    }

    static Material dustMade;                                             // one material shared by every vehicle

    static ParticleSystem DustOn(GameObject g)
    {
        ParticleSystem p = g.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule a = p.main;
        a.simulationSpace = ParticleSystemSimulationSpace.World;
        a.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
        a.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2f);
        a.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
        a.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        a.startColor = new Color(0.52f, 0.43f, 0.32f, 0.30f);
        a.maxParticles = 90;
        ParticleSystem.EmissionModule e = p.emission;
        e.rateOverTime = 0f;
        ParticleSystem.ShapeModule s = p.shape;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = 28f;
        s.radius = 0.08f;
        g.transform.localRotation = Quaternion.Euler(-125f, 0, 0);
        ParticleSystem.SizeOverLifetimeModule z = p.sizeOverLifetime;
        z.enabled = true;
        z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.4f, 1, 2.6f));
        ParticleSystem.ColorOverLifetimeModule c = p.colorOverLifetime;
        c.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
        c.color = gr;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = dustMade;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return p;
    }

    /// An open, fairly flat place near a point, big enough for the climber and the bike.
    static Vector3 OpenSpot(Vector3 near, float room, float above = -9999f, float flat = 0.985f, float reach = 90f)
    {
        Collider[] hits = new Collider[1];
        for (float r = 0f; r < reach; r += 3f)
            for (int a = 0; a < 16; a++)
            {
                Vector3 p = near + Quaternion.Euler(0, a * 22.5f, 0) * Vector3.forward * r;
                RaycastHit h;
                if (!Physics.Raycast(new Vector3(p.x, 3000f, p.z), Vector3.down, out h, 6000f, NamchePlayer.SolidMask)) continue;
                if (!(h.collider is TerrainCollider) || h.normal.y < flat || h.point.y < above) continue;
                if (Physics.OverlapBoxNonAlloc(h.point + Vector3.up * (room * 0.2f + 1.6f), new Vector3(room, 1.2f, room), hits, Quaternion.identity, NamchePlayer.SolidMask) == 0) return h.point;
            }
        Warn("no open place found for the player");
        return near;
    }

    static float Ground(Vector3 p)
    {
        RaycastHit h;
        return Physics.Raycast(new Vector3(p.x, 3000f, p.z), Vector3.down, out h, 6000f, NamchePlayer.SolidMask) ? h.point.y : p.y;
    }

    static void Playable()
    {
        Step("Climber and bike", 0, 1);
        GameObject player = Climber(), bike = Bike();
        if (player == null || bike == null) return;
        Physics.SyncTransforms();
        Vector3 at = OpenSpot(new Vector3(-196f, 467f, -190f), 4f);
        Quaternion look = Quaternion.Euler(0, 101f, 0);
        player.transform.SetPositionAndRotation(at + Vector3.up * 0.05f, look);
        Vector3 b = at + look * new Vector3(1.3f, 0, 1.6f);
        b.y = Ground(b) + 0.08f;
        bike.transform.SetPositionAndRotation(b, Quaternion.Euler(0, 130f, 0));
        NamchePlayer p = player.GetComponent<NamchePlayer>();
        p.bike = bike.GetComponent<NamcheBike>();
        p.cam = Camera.main;
        p.cam.transform.SetPositionAndRotation(at + look * new Vector3(0.4f, 1.9f, -3.3f), Quaternion.Euler(8f, 101f, 0));
        p.cam.fieldOfView = 55f;
        UniversalAdditionalCameraData cd = p.cam.GetUniversalAdditionalCameraData();
        cd.antialiasing = AntialiasingMode.TemporalAntiAliasing;   // NamcheGame switches Low to SMAA
        cd.antialiasingQuality = AntialiasingQuality.High;
        GameObject game = new GameObject("Game");
        NamcheGame ng = game.AddComponent<NamcheGame>();
        ng.player = p;
        ng.title = GameName;
        Stunts();
        ng.places = Places(at);
        Vehicles(at, look);
        Premium(ng, p, at, look);

        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
        {
            urp.supportsCameraDepthTexture = true;                // the water and the air pass need it
            urp.supportsCameraOpaqueTexture = false;              // nothing needs this copy
            NamcheGame.Upscaler(urp, true);                       // STP: sharp and stable when the resolution drops; NamcheGame uses FSR on Low
            SerializedObject so = new SerializedObject(urp);
            SerializedProperty q = so.FindProperty("m_SoftShadowQuality");
            if (q != null) q.intValue = 2;                        // medium; each level sets its own on the sun
            SerializedProperty ls = so.FindProperty("m_AdditionalLightShadowsSupported");
            if (ls != null) ls.boolValue = true;                  // headlights cast shadows on High and Ultra
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
        }
        Material air = Save(new Material(Shader.Find("Namche/Atmosphere")), Gen + "/Materials/M_Atmosphere.mat");
        foreach (string id in AssetDatabase.FindAssets("t:UniversalRendererData"))
        {
            UniversalRendererData data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(id));
            // ambient occlusion from the depth picture: add it when the template did not, so every level above Low has it
            ScriptableRendererFeature ao = null;
            foreach (ScriptableRendererFeature f in data.rendererFeatures) if (f != null && f.name.Contains("Occlusion")) ao = f;
            if (ao == null)
            {
                System.Type t = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
                if (t != null) { ao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(t); ao.name = "ScreenSpaceAmbientOcclusion"; AddFeature(data, ao); }
                else Warn("could not add ambient occlusion: this URP version has no ScreenSpaceAmbientOcclusion");
            }
            if (ao != null)
            {
                SerializedObject o = new SerializedObject(ao);
                System.Action<string, float> set = (n, v) => { SerializedProperty q = o.FindProperty("m_Settings." + n); if (q == null) return; if (q.propertyType == SerializedPropertyType.Float) q.floatValue = v; else if (q.propertyType == SerializedPropertyType.Boolean) q.boolValue = v > 0f; else q.intValue = (int)v; };
                set("Downsample", 0); set("AfterOpaque", 0); set("Source", 0); set("NormalSamples", 0); set("Intensity", 0.9f); set("DirectLightingStrength", 0.15f); set("Radius", 0.6f); set("Samples", 1); set("BlurQuality", 1); set("Falloff", 90f);
                o.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ao);
            }
            // the air: haze, blue distance and sun glow over everything solid, before water and glass
            for (int i = data.rendererFeatures.Count - 1; i >= 0; i--)
                if (data.rendererFeatures[i] != null && data.rendererFeatures[i].name == "Namche Air") RemoveFeature(data, i);
            FullScreenPassRendererFeature fs = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            fs.name = "Namche Air";
            fs.passMaterial = air;
            fs.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
            fs.requirements = ScriptableRenderPassInput.Depth;
            fs.fetchColorBuffer = true;
            AddFeature(data, fs);
        }
    }

    /// Adds a feature the way URP's own inspector does, so it survives saving and reloading.
    static void AddFeature(ScriptableRendererData data, ScriptableRendererFeature f)
    {
        AssetDatabase.AddObjectToAsset(f, data);
        long local;
        string guid;
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out guid, out local);
        SerializedObject so = new SerializedObject(data);
        SerializedProperty list = so.FindProperty("m_RendererFeatures"), map = so.FindProperty("m_RendererFeatureMap");
        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = f;
        map.arraySize++;
        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = local;
        so.ApplyModifiedPropertiesWithoutUndo();
        data.SetDirty();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
    }

    static void RemoveFeature(ScriptableRendererData data, int i)
    {
        ScriptableRendererFeature f = data.rendererFeatures[i];
        SerializedObject so = new SerializedObject(data);
        so.FindProperty("m_RendererFeatures").DeleteArrayElementAtIndex(i);
        so.FindProperty("m_RendererFeatureMap").DeleteArrayElementAtIndex(i);
        so.ApplyModifiedPropertiesWithoutUndo();
        if (f != null) Object.DestroyImmediate(f, true);
        data.SetDirty();
        EditorUtility.SetDirty(data);
    }
}
