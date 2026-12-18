using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// The loading screen, the places you can travel to, and the stunt field with ramps, crates and barrels.
public static partial class NamcheSetup
{
    static string[] Scenes()
    {
        string load = Root + "/Loading.unity", map = Root + "/Namche.unity";
        return File.Exists(Path.Combine(Application.dataPath, "Namche/Loading.unity")) ? new[] { load, map } : new[] { map };
    }

    static Texture2D Art(string file)
    {
        string path = Root + "/Loading/" + file;
        TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
        if (t == null) { Warn("loading picture not found: " + file); return null; }
        if (t.userData != "namche3")
        {
            t.textureType = TextureImporterType.Default;
            t.npotScale = TextureImporterNPOTScale.None;
            t.mipmapEnabled = false;
            t.alphaIsTransparency = file.EndsWith(".png");
            t.wrapMode = TextureWrapMode.Clamp;
            t.maxTextureSize = 2048;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.userData = "namche3";
            t.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static NamcheLoading.Slide Picture(string back, string front, float x, float height, float drop, bool left)
    {
        NamcheLoading.Slide s = new NamcheLoading.Slide();
        s.back = Art("L_" + back + ".jpg");
        s.front = front == null ? null : Art("F_" + front + ".png");
        s.frontX = x;
        s.frontHeight = height;
        s.frontDrop = drop;
        s.fromLeft = left;
        return s;
    }

    /// A small scene of its own that shows first and loads the map behind the pictures.
    static void LoadingScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject c = new GameObject("Camera");
        Camera cam = c.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 0;
        c.AddComponent<AudioListener>();
        new GameObject("Sounds").AddComponent<NamcheSounds>().clips = Sounds();
        NamcheLoading l = new GameObject("Loading screen").AddComponent<NamcheLoading>();
        l.title = GameName.ToUpperInvariant();
        l.slides = new[]
        {
            Picture("village", "hero", 0.70f, 1.35f, 0.33f, false),
            Picture("meadow", "rider", 0.67f, 1.00f, 0.00f, true),
            Picture("aerial", "portrait", 0.73f, 1.00f, 0.00f, false),
            Picture("river", "rider_side", 0.65f, 0.80f, 0.00f, true),
            Picture("monastery", null, 0f, 1f, 0f, false),
            Picture("shrine", "hero", 0.74f, 1.20f, 0.28f, true),
            Picture("lake", "rider", 0.68f, 0.95f, 0.00f, false),
        };
        EditorSceneManager.SaveScene(scene, Root + "/Loading.unity");
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
        foreach (string s in Scenes()) list.Add(new EditorBuildSettingsScene(s, true));
        EditorBuildSettings.scenes = list.ToArray();
        EditorSceneManager.OpenScene(Root + "/Namche.unity", OpenSceneMode.Single);
    }

    static NamcheGame.Place Spot(string name, Vector3 at, float heading)
    {
        NamcheGame.Place p = new NamcheGame.Place();
        p.name = name;
        p.at = at;
        p.heading = heading;
        return p;
    }

    static NamcheGame.Place[] Places(Vector3 village)
    {
        return new[]
        {
            Spot("Namche village", village, 101f),
            Spot("Stunt meadow", OnLand(stuntAt + Quaternion.Euler(0, stuntTurn, 0) * new Vector3(-1.4f, 0, -16f)), stuntTurn),
            Spot("Monastery", OpenSpot(new Vector3(-36f, 544f, -362f), 2.5f), 112f),
            Spot("Autumn river", OpenSpot(new Vector3(2932f, 240f, 2296f), 2.5f), 22f),
            Spot("Ridge shrine", OpenSpot(new Vector3(5064f, 870f, 3112f), 2.5f), 166f),
            Spot("Lake", OpenSpot(new Vector3(395f, 70f, -1290f), 1.2f, 37.2f, 0.93f, 600f), 47f),
        };
    }

    static Vector3 OnLand(Vector3 p) { p.y = Ground(p); return p; }

    static Vector3 stuntAt;
    static float stuntTurn;

    static GameObject Cube(string name, Transform parent, Vector3 at, Vector3 size, Quaternion turn, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        g.transform.localRotation = turn;
        g.transform.localScale = size;
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    static void Ramp(Transform parent, Vector3 at, float heading, float length, float width, float angle, Material top, Material frame)
    {
        Transform r = new GameObject("Ramp").transform;
        r.SetParent(parent, false);
        r.SetPositionAndRotation(at, Quaternion.Euler(0, heading, 0));
        Quaternion q = Quaternion.Euler(-angle, 0, 0);
        float rise = Mathf.Sin(angle * Mathf.Deg2Rad) * length, run = Mathf.Cos(angle * Mathf.Deg2Rad) * length;
        Cube("Deck", r, new Vector3(0, rise * 0.5f - 0.06f, run * 0.5f) - q * Vector3.forward * 0.9f, new Vector3(width, 0.12f, length + 1.8f), q, top);   // starts below the grass, so no wheel can catch the edge
        for (int i = 1; i <= 3; i++)
        {
            float h = rise * i / 3f, z = run * i / 3f - 0.12f;
            foreach (float x in new[] { -0.46f, 0.46f }) Cube("Post", r, new Vector3(x * width, h * 0.5f - 0.5f, z), new Vector3(0.14f, h + 0.75f, 0.14f), Quaternion.identity, frame);
            Object.DestroyImmediate(Cube("Beam", r, new Vector3(0, h - 0.24f, z), new Vector3(width, 0.12f, 0.12f), Quaternion.identity, frame).GetComponent<Collider>());
        }
    }

    static void Crate(Transform parent, Vector3 at, float turn, Material wood, Material edge)
    {
        const float s = 0.8f;
        GameObject g = new GameObject("Crate");
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, turn, 0));
        Object.DestroyImmediate(Cube("Box", g.transform, Vector3.zero, Vector3.one * (s * 0.94f), Quaternion.identity, wood).GetComponent<Collider>());
        foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
            {
                Object.DestroyImmediate(Cube("Edge", g.transform, new Vector3(x, 0, z) * (s * 0.455f), new Vector3(0.075f, s, 0.075f), Quaternion.identity, edge).GetComponent<Collider>());
                Object.DestroyImmediate(Cube("Edge", g.transform, new Vector3(0, x, z) * (s * 0.455f), new Vector3(s, 0.075f, 0.075f), Quaternion.identity, edge).GetComponent<Collider>());
            }
        g.AddComponent<BoxCollider>().size = Vector3.one * s;
        Rigidbody rb = g.AddComponent<Rigidbody>();
        rb.mass = 22f;
        NamcheBreakable b = g.AddComponent<NamcheBreakable>();
        b.planks = wood;
        b.size = Vector3.one * s;
    }

    static void Barrel(Transform parent, Vector3 at, Material m, Material band)
    {
        GameObject g = new GameObject("Barrel");
        g.transform.SetParent(parent, false);
        g.transform.position = at;
        for (int i = 0; i < 4; i++)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(c.GetComponent<Collider>());
            c.transform.SetParent(g.transform, false);
            c.transform.localPosition = i == 0 ? Vector3.zero : Vector3.up * ((i - 2) * 0.28f);
            c.transform.localScale = i == 0 ? new Vector3(0.56f, 0.44f, 0.56f) : new Vector3(0.60f, 0.02f, 0.60f);
            c.GetComponent<MeshRenderer>().sharedMaterial = i == 0 ? m : band;
        }
        MeshCollider mc = g.AddComponent<MeshCollider>();
        mc.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        mc.convex = true;
        g.transform.localScale = Vector3.one;
        // the collider uses the plain cylinder, so shrink it through a child instead of the parent
        Object.DestroyImmediate(mc);
        GameObject s = new GameObject("Shape");
        s.transform.SetParent(g.transform, false);
        s.transform.localScale = new Vector3(0.58f, 0.44f, 0.58f);
        MeshCollider k = s.AddComponent<MeshCollider>();
        k.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        k.convex = true;
        g.AddComponent<Rigidbody>().mass = 28f;
        g.AddComponent<NamcheBreakable>().breaks = false;
    }

    static Material Use(string name)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Materials/" + name + ".mat");
        if (m == null) Warn("material not found: " + name);
        return m;
    }

    /// Ramps, crate towers, barrels and loose rocks on the flower meadow.
    static void Stunts()
    {
        Step("Stunt meadow", 0, 1);
        Material wood = Use("M_Wood"), dark = Use("M_DarkWood"), blue = Use("M_MetalBlue"), rust = Use("M_MetalRust");
        Physics.SyncTransforms();
        stuntAt = OpenSpot(new Vector3(-285f, 819f, 818f), 9f);
        stuntTurn = 108f;
        Transform all = new GameObject("Stunt meadow").transform;
        Quaternion q = Quaternion.Euler(0, stuntTurn, 0);
        System.Func<float, float, Vector3> at = (x, z) => OnLand(stuntAt + q * new Vector3(x, 0, z));
        Ramp(all, at(0, 8), stuntTurn, 6f, 4.6f, 16f, wood, dark);
        Ramp(all, at(10, 26), stuntTurn, 8f, 5f, 21f, wood, dark);
        Ramp(all, at(-11, 40), stuntTurn + 180f, 6f, 4.6f, 16f, wood, dark);
        float top = -9999f;
        for (int i = 0; i < 8; i++) top = Mathf.Max(top, at(-9.8f + i % 4 * 1.4f, 17.2f + i / 4 * 1.6f).y);
        top += 0.06f;
        Vector3 mid = at(-7.7f, 18f);
        mid.y = top - 0.5f;
        Cube("Base", all, mid, new Vector3(4.6f, 1f, 1.8f), q, dark);
        for (int row = 0; row < 4; row++)                                             // a tower to ride into
            for (int i = 0; i < 4 - row; i++)
            {
                Vector3 foot = at(-9f + (i + row * 0.5f) * 0.86f, 18f);
                foot.y = top + 0.41f + row * 0.805f;
                Crate(all, foot, stuntTurn, wood, dark);
            }
        for (int i = 0; i < 6; i++) Crate(all, at(4f + i % 3 * 1.6f, 44f + i / 3 * 1.5f) + Vector3.up * 0.45f, i * 31f, wood, dark);
        for (int i = 0; i < 7; i++) Barrel(all, at(-4f + i * 1.15f, 32f + i % 2 * 0.9f) + Vector3.up * 0.48f, i % 3 == 0 ? rust : blue, dark);
        string[] rocks = { "SM_MossRock_A", "SM_MossRock_B", "SM_MossRock_C", "SM_MossRock_D" };
        for (int i = 0; i < 6; i++)
        {
            List<Part> parts;
            if (!partCache.TryGetValue(rocks[i % 4], out parts) || parts.Count < 2) continue;
            Part look = parts[Mathf.Max(0, parts.Count - 2)], shape = parts[parts.Count - 1];
            GameObject g = new GameObject("Loose rock");
            g.transform.SetParent(all, false);
            float big = look.mesh.bounds.size.magnitude, s = Random.Range(0.9f, 1.4f) / big;
            g.transform.position = at(-16f + i * 5.5f, 56f + i % 2 * 3f) + Vector3.up * 0.6f;
            g.transform.rotation = Quaternion.Euler(0, i * 67f, 0);
            g.transform.localScale = Vector3.one * s;
            g.AddComponent<MeshFilter>().sharedMesh = look.mesh;
            g.AddComponent<MeshRenderer>().sharedMaterials = look.mats;
            MeshCollider c = g.AddComponent<MeshCollider>();
            c.sharedMesh = shape.mesh;
            c.convex = true;
            g.AddComponent<Rigidbody>().mass = 60f;
            g.AddComponent<NamcheBreakable>().breaks = false;
        }
        Physics.SyncTransforms();
    }
}
