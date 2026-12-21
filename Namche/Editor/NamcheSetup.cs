using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// Menu: Namche > Build the map. Safe to run again: it replaces what it made before.
public static partial class NamcheSetup
{
    const string Root = "Assets/Namche";
    const string Gen = Root + "/Generated";

#pragma warning disable 0649
    [Serializable] class Tile { public int x, z, trees; public string[] layers; }
    [Serializable] class Layer { public string name; public float size; }
    [Serializable] class Model { public string name, kind; public int lods; public int[] tris; public float[] min, max, position; }
    [Serializable] class Mat { public string name, type, albedo, normal, mask; public float[] color; public float smoothness, metallic; }
    [Serializable]
    class Manifest
    {
        public int tileCount, heightRes, alphaRes, villageCount, villageBase;   // villageBase: rows after this are landmarks outside the village
        public float tileSize, mapHalf, heightMin, heightRange;
        public Tile[] tiles; public Layer[] layers; public string[] treeNames; public Model[] models; public Mat[] materials;
    }
#pragma warning restore 0649

    static Manifest man;
    static List<string> problems;

    static void Warn(string t) { problems.Add(t); Debug.LogWarning("[Namche] " + t); }
    static string Data(string f) { return Path.Combine(Application.dataPath, "Namche/Data~/" + f); }

    // ------------------------------------------------------------------ menu
    [MenuItem("Namche/Build the map (full)")]
    public static void BuildFull() { Build(1f); }

    [MenuItem("Namche/Build the map (light, for small PCs)")]
    public static void BuildLight() { Build(0.15f); }

    [MenuItem("Namche/Go to/Village")] static void G1() { Go(-600, 555, -165, 101, -3); }
    [MenuItem("Namche/Go to/Monastery")] static void G2() { Go(-36, 544, -362, 112, -6); }
    [MenuItem("Namche/Go to/Ridge shrine")] static void G3() { Go(5064, 874, 3112, 166, -8); }
    [MenuItem("Namche/Go to/Autumn river")] static void G4() { Go(2936, 242, 2306, 22, -6); }
    [MenuItem("Namche/Go to/Flower meadow")] static void G5() { Go(-285, 819, 818, 108, -6); }
    [MenuItem("Namche/Go to/Lake")] static void G6() { Go(395, 72, -1290, 47, -2); }
    [MenuItem("Namche/Go to/View from the air")] static void G7() { Go(-1900, 1450, -2500, 62, 8); }

    static void Go(float x, float y, float z, float heading, float pitch)
    {
        SceneView v = SceneView.lastActiveSceneView;
        if (v == null) return;
        Quaternion q = Quaternion.Euler(pitch, heading, 0);
        v.cameraSettings.dynamicClip = false;
        v.cameraSettings.nearClip = 0.3f;
        v.cameraSettings.farClip = 25000f;
        v.LookAt(new Vector3(x, y, z) + q * Vector3.forward * 10f, q, 5f, false, true);
        v.Repaint();
    }

    public static void Build(float density)
    {
        problems = new List<string>();
        if (GraphicsSettings.currentRenderPipeline == null || Shader.Find("Universal Render Pipeline/Lit") == null)
        {
            EditorUtility.DisplayDialog("Namche", "This map needs a project that uses the Universal Render Pipeline (URP).\n\nMake a new project from the 'Universal 3D' template and try again.", "OK");
            return;
        }
        if (!Directory.Exists(Data("")))
        {
            EditorUtility.DisplayDialog("Namche", "The folder must sit directly in Assets, as Assets/Namche, with its 'Data~' folder inside. 'Data~' is hidden in Unity, so copy the folder in Windows Explorer instead of dragging it into Unity.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        man = JsonUtility.FromJson<Manifest>(File.ReadAllText(Data("manifest.json")));
        try
        {
            foreach (string f in new[] { Gen, Gen + "/Materials", Gen + "/Prefabs", Gen + "/Terrain", Gen + "/Lite" }) MakeFolder(f);
            ImportTextures();
            Tidy();
            ImportModels();
            Tidy();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Dictionary<string, Material> mats = Materials();
            Dictionary<string, GameObject> prefabs = Prefabs(mats);
            Tidy();
            Terrains(prefabs, density);
            Tidy();
            Village(prefabs);
            Water(mats);
            Instances(prefabs, density);
            SunAndCamera(mats);
            Tidy();
            Playable();
            Tidy();
            Rooms(mats);
            Tidy();
            ExtraWorld();                                                   // the airstrip is pressed into the land before people stand on it
            Villagers(mats);
            KhumbuInstaller.Install();                                      // the domestic flight service: gate, stand, runway and boarding
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, Root + "/Namche.unity");
            LoadingScene();
            G1();
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        Debug.Log("[Namche] finished, " + problems.Count + " problem(s).");
        foreach (string p in problems) Debug.LogWarning("[Namche]  - " + p);
    }

    static void Step(string what, int i, int n)
    {
        if (EditorUtility.DisplayCancelableProgressBar("Building the Namche map", what + "  " + i + " / " + n, n == 0 ? 1f : (float)i / n))
            throw new OperationCanceledException("Cancelled. Run the menu item again to start over.");
    }

    /// Lets go of everything imported so far that the scene does not use, so that a PC with 12 GB of memory gets through.
    static void Tidy()
    {
        AssetDatabase.SaveAssets();
        EditorUtility.UnloadUnusedAssetsImmediate(true);
        GC.Collect();
    }

    static void MakeFolder(string p)
    {
        if (!AssetDatabase.IsValidFolder(p)) AssetDatabase.CreateFolder(Path.GetDirectoryName(p).Replace('\\', '/'), Path.GetFileName(p));
    }

    static T Save<T>(T asset, string path) where T : UnityEngine.Object
    {
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    // ------------------------------------------------------------------ imports
    static void ImportTextures()
    {
        HashSet<string> leaves = new HashSet<string>();
        foreach (Mat m in man.materials) if (m.type == "leaf") leaves.Add(m.albedo);
        leaves.Add("T_Climber_Hair_D");
        string[] files = Directory.GetFiles(Path.Combine(Application.dataPath, "Namche/Textures"));
        List<string> todo = new List<string>();
        foreach (string f in files) if (!f.EndsWith(".meta")) todo.Add(Root + "/Textures/" + Path.GetFileName(f));
        AssetDatabase.StartAssetEditing();
        try
        {
            for (int i = 0; i < todo.Count; i++)
            {
                Step("Textures", i, todo.Count);
                string n = Path.GetFileNameWithoutExtension(todo[i]);
                TextureImporter t = AssetImporter.GetAtPath(todo[i]) as TextureImporter;
                if (t == null) { Warn("texture not found by Unity: " + n); continue; }
                bool normal = n.EndsWith("_N"), mask = n.EndsWith("_Mask"), leaf = leaves.Contains(n), sky = n == "Sky";
                TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                int size = sky ? 4096 : SizeOf(t);
                string tag = "ultra1 " + size;
                if (t.userData == tag && t.textureType == type) continue;
                t.textureType = type;
                t.sRGBTexture = !(normal || mask);
                t.alphaIsTransparency = leaf;
                t.mipMapsPreserveCoverage = leaf;
                t.alphaTestReferenceValue = 0.35f;
                t.mipmapEnabled = !sky;
                t.streamingMipmaps = !sky;
                t.wrapMode = leaf ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                t.anisoLevel = sky ? 1 : 12;
                t.maxTextureSize = size;
                if (!sky) Sharp(t, size);
                t.userData = tag;
                t.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh();
    }

    static void ImportModels()
    {
        AssetDatabase.StartAssetEditing();
        try
        {
            for (int i = 0; i < man.models.Length; i++)
            {
                Model d = man.models[i];
                Step("Models", i, man.models.Length);
                ModelImporter m = AssetImporter.GetAtPath(Root + "/Models/" + d.name + ".fbx") as ModelImporter;
                if (m == null) { Warn("model not found by Unity: " + d.name); continue; }
                if (m.userData == "namche1") continue;
                m.globalScale = 1f;
                m.useFileScale = true;
                m.importCameras = false;
                m.importLights = false;
                m.importAnimation = false;
                m.animationType = ModelImporterAnimationType.None;
                m.importNormals = ModelImporterNormals.Import;
                m.importTangents = ModelImporterTangents.CalculateMikk;
                m.indexFormat = ModelImporterIndexFormat.Auto;
                m.isReadable = d.kind == "nature";              // rocks get colliders while playing
                m.generateSecondaryUV = false;
                m.addCollider = false;
                m.userData = "namche1";
                m.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh();
    }

    static Texture2D Tex(string n)
    {
        if (string.IsNullOrEmpty(n)) return null;
        foreach (string e in new[] { ".jpg", ".png", ".hdr" })
        {
            Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + n + e);
            if (t != null) return t;
        }
        Warn("texture missing: " + n);
        return null;
    }

    // ------------------------------------------------------------------ materials
    static Dictionary<string, Material> Materials()
    {
        Dictionary<string, Material> all = new Dictionary<string, Material>();
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (Mat d in man.materials)
        {
            Material m = new Material(lit);
            m.enableInstancing = true;
            // solid colours are stored as linear values
            m.SetColor("_BaseColor", d.type == "solid" ? new Color(d.color[0], d.color[1], d.color[2], 1f).gamma : d.type == "leaf" ? new Color(1.45f, 1.45f, 1.45f, 1f) : Color.white);   // leaves let some light through
            m.SetFloat("_Smoothness", d.type == "solid" ? d.smoothness : d.mask != "" ? 1f : 0.2f);
            m.SetFloat("_Metallic", d.metallic);
            if (d.albedo != "") m.SetTexture("_BaseMap", Tex(d.albedo));
            if (d.normal != "")
            {
                m.SetTexture("_BumpMap", Tex(d.normal));
                m.EnableKeyword("_NORMALMAP");
            }
            if (d.mask != "")
            {
                Texture2D k = Tex(d.mask);
                m.SetTexture("_MetallicGlossMap", k);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_OcclusionMap", k);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            if (d.type == "leaf")
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.35f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (d.type == "leaf" || d.name == "M_Flags")
            {
                m.SetFloat("_Cull", 0f);
                m.doubleSidedGI = true;
            }
            if (d.type == "leaf" || d.name == "M_Flags")
            {
                bool ground = Has(d.name, "Grass", "Daisy", "Flower", "Dandelion", "Fern", "Shrub"), flags = d.name == "M_Flags", far = d.name.EndsWith("_Imp");
                m = new Material(Shader.Find("Namche/Foliage"));
                m.enableInstancing = true;
                m.SetTexture("_BaseMap", Tex(d.albedo));
                m.SetColor("_BaseColor", flags ? Color.white : far ? new Color(0.66f, 0.74f, 0.70f, 1f) : ground ? new Color(0.95f, 0.95f, 0.95f, 1f) : new Color(0.60f, 0.64f, 0.56f, 1f));                  // the green of high firs, not of a lawn
                m.SetFloat("_Cutoff", flags ? 0f : 0.35f);
                m.SetFloat("_Bend", Has(d.name, "Shrub") ? 0.10f : ground ? 0.28f : 0f);
                m.SetFloat("_Flutter", flags ? 0.035f : far ? 0f : ground ? 0.006f : 0.022f);
                m.SetFloat("_Through", flags ? 0.8f : 0.6f);
                m.SetFloat("_Soft", flags ? 0.1f : ground ? 0.7f : 0.45f);
                bool fir = Has(d.name, "Fir_", "Larch_", "Sapling_");
                m.SetFloat("_Tree", !fir ? 0f : far ? 2f : Has(d.name, "Sapling") ? 0f : 1f);
                m.SetFloat("_Fall", Has(d.name, "Larch") ? 1f : 0f);
                if (Has(d.name, "Larch")) m.SetColor("_BaseColor", far ? new Color(0.92f, 0.86f, 0.80f, 1f) : new Color(0.86f, 0.76f, 0.66f, 1f));
            }
            all[d.name] = Save(m, Gen + "/Materials/" + d.name + ".mat");
        }
        foreach (string n in new[] { "M_Lake", "M_River" })
        {
            Material w = new Material(Shader.Find("Namche/Water"));
            w.SetTexture("_BumpMap", Tex("T_Water_N"));
            w.SetVector("_Flow", n == "M_Lake" ? new Vector4(0.008f, 0.004f, 0, 0) : new Vector4(0f, -0.08f, 0, 0));
            w.SetFloat("_Depth", n == "M_Lake" ? 5f : 2.2f);
            w.SetFloat("_Ripple", n == "M_Lake" ? 0.3f : 0.45f);
            all[n] = Save(w, Gen + "/Materials/" + n + ".mat");
            all["M_Water"] = all[n];                             // the name used inside the model files
        }
        return all;
    }

    // ------------------------------------------------------------------ prefabs
    class Part { public int lod; public Mesh mesh; public Matrix4x4 local; public Material[] mats; }

    static List<Part> Parts(Model d, Dictionary<string, Material> mats)
    {
        List<Part> list = new List<Part>();
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/" + d.name + ".fbx");
        if (src == null) { Warn("model did not import: " + d.name); return list; }
        foreach (MeshFilter f in src.GetComponentsInChildren<MeshFilter>(true))
        {
            Part p = new Part();
            Match m = Regex.Match(f.sharedMesh.name, @"_LOD(\d)");
            if (!m.Success) m = Regex.Match(f.name, @"_LOD(\d)");
            p.lod = m.Success ? int.Parse(m.Groups[1].Value) : 0;
            p.mesh = f.sharedMesh;
            p.local = Matrix4x4.identity;                        // the mesh itself faces the right way; Unity adds a half turn to the object, which must be ignored
            Material[] a = f.GetComponent<MeshRenderer>().sharedMaterials;
            p.mats = new Material[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                string s = a[i] == null ? "" : Regex.Replace(a[i].name, @"(\.\d+| \(Instance\)| \d+)$", "");
                if (!mats.TryGetValue(s, out p.mats[i])) Warn(d.name + " has an unknown material: '" + s + "'");
            }
            list.Add(p);
        }
        list.Sort((a, b) => a.lod.CompareTo(b.lod));
        if (list.Count != d.lods) Warn(d.name + " has " + list.Count + " detail levels, expected " + d.lods);
        if (list.Count > 0)
        {
            Bounds b = list[0].mesh.bounds;
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                c = list[0].local.MultiplyPoint3x4(c);
                lo = Vector3.Min(lo, c);
                hi = Vector3.Max(hi, c);
            }
            for (int i = 0; i < 3; i++)
                if (Mathf.Abs(lo[i] - d.min[i]) > 0.05f + 0.02f * (d.max[i] - d.min[i]) || Mathf.Abs(hi[i] - d.max[i]) > 0.05f + 0.02f * (d.max[i] - d.min[i]))
                {
                    Warn(d.name + " has the wrong size or direction: " + lo + " to " + hi + ", expected (" + string.Join(", ", Array.ConvertAll(d.min, v => v.ToString("F2"))) + ") to (" + string.Join(", ", Array.ConvertAll(d.max, v => v.ToString("F2"))) + ")");
                    break;
                }
        }
        return list;
    }

    static Dictionary<string, List<Part>> partCache;

    static Dictionary<string, GameObject> Prefabs(Dictionary<string, Material> mats)
    {
        partCache = new Dictionary<string, List<Part>>();
        Dictionary<string, GameObject> all = new Dictionary<string, GameObject>();
        for (int k = 0; k < man.models.Length; k++)
        {
            Model d = man.models[k];
            Step("Prefabs", k, man.models.Length);
            List<Part> parts = Parts(d, mats);
            LightLevels(d, parts);
            partCache[d.name] = parts;
            if (parts.Count == 0 || d.kind == "nature") continue;
            GameObject root = new GameObject(d.name);
            List<LOD> lods = new List<LOD>();
            float[] tree = { 0.45f, 0.22f, 0.09f, 0.004f }, build = { 0.35f, 0.10f, 0.008f, 0.004f };
            for (int i = 0; i < parts.Count; i++)
            {
                GameObject g = new GameObject(d.name + "_LOD" + i);
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = parts[i].local.GetColumn(3);
                g.transform.localRotation = parts[i].local.rotation;
                g.transform.localScale = parts[i].local.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = parts[i].mesh;
                MeshRenderer r = g.AddComponent<MeshRenderer>();
                r.sharedMaterials = parts[i].mats;
                float until = i == parts.Count - 1 ? (d.kind == "tree" ? (d.name.Contains("Sapling") ? 0.04f : 0.004f) : 0.006f) : (d.kind == "tree" ? tree : build)[i];
                lods.Add(new LOD(until, new Renderer[] { r }));
                if (d.kind == "village" && i == Mathf.Min(1, parts.Count - 1) && !d.name.Contains("Flag"))
                {
                    MeshCollider c = root.AddComponent<MeshCollider>();      // walls, floors and bridge decks are walkable
                    c.sharedMesh = parts[0].tris() < 8000 ? parts[0].mesh : parts[i].mesh;
                }
            }
            if (d.kind != "water")
            {
                LODGroup lg = root.AddComponent<LODGroup>();
                lg.SetLODs(lods.ToArray());
                lg.RecalculateBounds();
            }
            if (d.kind == "tree" && !d.name.Contains("Sapling"))             // young trees bend instead of stopping you
            {
                CapsuleCollider c = root.AddComponent<CapsuleCollider>();    // trunk only
                c.radius = 0.28f;
                c.height = Mathf.Min(6f, d.max[1]);
                c.center = new Vector3(0, c.height / 2f, 0);
            }
            string path = Gen + "/Prefabs/" + d.name + ".prefab";
            all[d.name] = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
        }
        return all;
    }

    static int tris(this Part p)
    {
        long n = 0;
        for (int i = 0; i < p.mesh.subMeshCount; i++) n += p.mesh.GetIndexCount(i);
        return (int)(n / 3);
    }

    // ------------------------------------------------------------------ terrain and trees
    static void ReadFully(Stream s, byte[] b)
    {
        int o = 0;
        while (o < b.Length)
        {
            int n = s.Read(b, o, b.Length - o);
            if (n <= 0) throw new EndOfStreamException("A terrain file is incomplete. Copy the Namche folder again.");
            o += n;
        }
    }

    static readonly string[] GroundKinds = { "snow", "rock", "scree", "grass", "drygrass", "forest", "autumn", "riverbed", "path" };      // the order in the Ground pictures and the shader

    /// A picture with several textures side by side, as one texture array.
    static Texture2DArray Slices(string n, int columns, int rows, bool colour)
    {
        string path = Root + "/Ground/" + n + ".jpg";
        TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
        if (t == null) throw new Exception("Ground/" + n + ".jpg is missing. Copy the Namche folder again.");
        if (t.userData != "namche1")
        {
            TextureImporterSettings s = new TextureImporterSettings();
            t.ReadTextureSettings(s);
            s.textureShape = TextureImporterShape.Texture2DArray;
            s.flipbookColumns = columns;
            s.flipbookRows = rows;
            t.SetTextureSettings(s);
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = colour;
            t.mipmapEnabled = true;
            t.wrapMode = TextureWrapMode.Repeat;
            t.anisoLevel = 6;
            t.maxTextureSize = 8192;
            t.textureCompression = TextureImporterCompression.Compressed;
            TextureImporterPlatformSettings pc = t.GetPlatformTextureSettings("Standalone");
            pc.overridden = true;
            pc.maxTextureSize = 8192;
            pc.format = TextureImporterFormat.BC7;
            t.SetPlatformTextureSettings(pc);
            t.userData = "namche1";
            t.SaveAndReimport();
        }
        Texture2DArray a = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
        if (a == null) throw new Exception("Ground/" + n + ".jpg did not import as a texture array.");
        Debug.Log("[Namche] " + n + ": " + a.depth + " x " + a.width + " " + a.format);
        return a;
    }

    static void Terrains(Dictionary<string, GameObject> prefabs, float density)
    {
        Dictionary<string, TerrainLayer> layers = new Dictionary<string, TerrainLayer>();
        foreach (Layer d in man.layers)
        {
            TerrainLayer t = new TerrainLayer();
            t.diffuseTexture = Tex("T_L_" + d.name + "_D");
            float size = d.size * (Has(d.name, "rock", "snow", "scree") ? 2.4f : 1.15f);   // larger tiles hide the repeating pattern from far away
            t.tileSize = new Vector2(size, size);
            t.normalScale = 1.7f;                              // pebbles, ruts and cracks catch the light
            t.metallic = 0f;
            t.smoothness = 0f;
            layers[d.name] = Save(t, Gen + "/Terrain/" + d.name + ".terrainlayer");
        }
        Shader ground = Shader.Find("Namche/Ground");
        Texture2DArray nd = UltraGround ? GroundArray(true) : Slices("Near_D", 3, 3, true), nn = UltraGround ? GroundArray(false) : Slices("Near_N", 3, 3, false), fd = Slices("Far_D", 3, 2, true), fn = Slices("Far_N", 3, 2, false);

        List<TreePrototype> protos = new List<TreePrototype>();
        foreach (string n in man.treeNames)
        {
            TreePrototype p = new TreePrototype();
            if (!prefabs.ContainsKey(n)) throw new Exception("The tree model " + n + " is missing, so the forest cannot be planted.");
            p.prefab = prefabs[n];
            protos.Add(p);
        }
        int hr = man.heightRes, ar = man.alphaRes;
        GameObject parent = new GameObject("Terrain");
        Terrain[,] grid = new Terrain[man.tileCount, man.tileCount];
        for (int k = 0; k < man.tiles.Length; k++)
        {
            Tile d = man.tiles[k];
            Step("Terrain and forest", k, man.tiles.Length);
            byte[] hb = new byte[hr * hr * 2], sb = new byte[ar * ar * d.layers.Length];
            using (FileStream f = File.OpenRead(Data("tile_" + d.x + "_" + d.z + ".gz")))
            using (GZipStream g = new GZipStream(f, CompressionMode.Decompress)) { ReadFully(g, hb); ReadFully(g, sb); }
            TerrainData td = new TerrainData();
            td.heightmapResolution = hr;
            td.alphamapResolution = ar;
            td.baseMapResolution = 1024;
            td.SetDetailResolution(16, 8);
            td.size = new Vector3(man.tileSize, man.heightRange, man.tileSize);
            string path = Gen + "/Terrain/Tile_" + d.x + "_" + d.z + ".asset";
            Save(td, path);                                     // must be an asset before layers and masks are written
            float[,] hm = new float[hr, hr];
            for (int r = 0, i = 0; r < hr; r++)
                for (int c = 0; c < hr; c++, i += 2) hm[r, c] = (hb[i] | hb[i + 1] << 8) / 65535f;
            td.SetHeights(0, 0, hm);
            TerrainLayer[] tl = new TerrainLayer[d.layers.Length];
            for (int i = 0; i < tl.Length; i++) tl[i] = layers[d.layers[i]];
            td.terrainLayers = tl;
            float[,,] am = new float[ar, ar, tl.Length];
            for (int r = 0, i = 0; r < ar; r++)
                for (int c = 0; c < ar; c++)
                    for (int l = 0; l < tl.Length; l++, i++) am[r, c, l] = sb[i] / 255f;
            td.SetAlphamaps(0, 0, am);
            Material tm = new Material(ground);                // every tile knows its own kinds of ground and where they lie
            tm.enableInstancing = true;
            tm.SetTexture("_NearD", nd); tm.SetTexture("_NearN", nn); tm.SetTexture("_FarD", fd); tm.SetTexture("_FarN", fn);
            Texture2D[] amounts = td.alphamapTextures;
            for (int i = 0; i < 3; i++)
            {
                tm.SetTexture("_W" + i, i < amounts.Length ? amounts[i] : Texture2D.blackTexture);
                Vector4 v = Vector4.zero;
                for (int l = 0; l < 4 && i * 4 + l < tl.Length; l++) v[l] = Array.IndexOf(GroundKinds, d.layers[i * 4 + l]);
                tm.SetVector("_I" + i, v);
            }
            tm = Save(tm, Gen + "/Materials/M_Ground_" + d.x + "_" + d.z + ".mat");

            td.treePrototypes = protos.ToArray();
            td.RefreshPrototypes();
            byte[] tb = File.ReadAllBytes(Data("trees_" + d.x + "_" + d.z + ".bytes"));
            if (tb.Length != d.trees * 24) Warn("the tree file of tile " + d.x + "_" + d.z + " has the wrong length");
            float[] tf = new float[tb.Length / 4];
            Buffer.BlockCopy(tb, 0, tf, 0, tb.Length);
            TreeInstance[] ti = new TreeInstance[Mathf.RoundToInt(tf.Length / 6 * Mathf.Max(density, 0.42f))];
            for (int i = 0, o = 0; i < ti.Length; i++, o += 6)
            {
                ti[i].prototypeIndex = (int)tf[o];
                ti[i].position = new Vector3(tf[o + 1], tf[o + 2], tf[o + 3]);
                ti[i].rotation = tf[o + 4];
                ti[i].widthScale = ti[i].heightScale = tf[o + 5];
                ti[i].color = Color.white;
                ti[i].lightmapColor = Color.white;
            }
            td.SetTreeInstances(ti, false);
            EditorUtility.SetDirty(td);

            GameObject go = Terrain.CreateTerrainGameObject(td);
            go.name = "Tile_" + d.x + "_" + d.z;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = new Vector3(-man.mapHalf + d.x * man.tileSize, man.heightMin, -man.mapHalf + d.z * man.tileSize);
            Terrain t = go.GetComponent<Terrain>();
            t.materialTemplate = tm;
            t.drawInstanced = true;
            t.allowAutoConnect = true;
            t.groupingID = 0;
            t.heightmapPixelError = 4f;
            t.basemapDistance = 20000f;                         // the ground shader does its own far view
            t.drawTreesAndFoliage = false;                      // "Rocks and plants" draws the trees, many times faster
            t.treeBillboardDistance = 5000f;                    // the trees bring their own far-away version
            t.treeMaximumFullLODCount = 100000;
            grid[d.x, d.z] = t;
            hb = sb = tb = null; hm = null; am = null; tf = null; ti = null;
            GC.Collect();
        }
        int n1 = man.tileCount;
        for (int x = 0; x < n1; x++)
            for (int z = 0; z < n1; z++)
                grid[x, z].SetNeighbors(x > 0 ? grid[x - 1, z] : null, z < n1 - 1 ? grid[x, z + 1] : null, x < n1 - 1 ? grid[x + 1, z] : null, z > 0 ? grid[x, z - 1] : null);
    }

    // ------------------------------------------------------------------ village, water, rocks and plants
    static void Village(Dictionary<string, GameObject> prefabs)
    {
        string[] lines = File.ReadAllLines(Data("village.csv"));
        GameObject parent = new GameObject("Village"), far = null;
        Dictionary<string, Transform> groups = new Dictionary<string, Transform>(), farGroups = new Dictionary<string, Transform>();
        int done = 0, row = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            if (i % 100 == 0) Step("Village", i, lines.Length);
            string[] c = lines[i].Split(',');
            float[] v = new float[8];
            for (int k = 0; k < 8; k++) v[k] = float.Parse(c[k + 1], CultureInfo.InvariantCulture);
            GameObject src;
            if (!prefabs.TryGetValue(c[0], out src)) { Warn("village piece missing: " + c[0]); continue; }
            // hamlets, huts, gompas and ruins out in the valleys go under Landmarks, so rooms and house details stay in the village
            bool landmark = man.villageBase > 0 && row++ >= man.villageBase;
            if (landmark && far == null) far = new GameObject("Landmarks");
            Dictionary<string, Transform> gs = landmark ? farGroups : groups;
            Transform g;
            if (!gs.TryGetValue(c[0], out g))
            {
                g = new GameObject(c[0].Substring(3)).transform;
                g.SetParent((landmark ? far : parent).transform, false);
                gs[c[0]] = g;
            }
            GameObject o = (GameObject)PrefabUtility.InstantiatePrefab(src);
            o.transform.SetParent(g, false);
            o.transform.position = new Vector3(v[0], v[1], v[2]);
            o.transform.rotation = new Quaternion(v[3], v[4], v[5], v[6]);
            o.transform.localScale = Vector3.one * v[7];
            done++;
        }
        if (done != man.villageCount) Warn("placed " + done + " village pieces, expected " + man.villageCount);
    }

    static void Water(Dictionary<string, Material> mats)
    {
        GameObject parent = new GameObject("Water");
        foreach (Model d in man.models)
        {
            if (d.kind != "water" || partCache[d.name].Count == 0) continue;
            Part p = partCache[d.name][0];
            GameObject g = new GameObject(d.name.Substring(3));
            g.transform.SetParent(parent.transform, false);
            g.transform.position = new Vector3(d.position[0], d.position[1], d.position[2]);
            g.transform.rotation = p.local.rotation;
            g.transform.localScale = p.local.lossyScale;
            g.AddComponent<MeshFilter>().sharedMesh = p.mesh;
            MeshRenderer r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mats[d.name == "SM_Lake" ? "M_Lake" : "M_River"];
            r.shadowCastingMode = ShadowCastingMode.Off;
            g.AddComponent<MeshCollider>().sharedMesh = p.mesh;      // only used to find the water level
            g.layer = NamchePlayer.WaterLayer;
        }
    }

    static bool Has(string s, params string[] any)
    {
        foreach (string a in any) if (s.Contains(a)) return true;
        return false;
    }

    static void Instances(Dictionary<string, GameObject> prefabs, float density)
    {
        GameObject g = new GameObject("Rocks and plants");
        g.SetActive(false);
        NamcheInstances inst = g.AddComponent<NamcheInstances>();
        inst.density = Mathf.Max(density, 0.25f);
        foreach (Model d in man.models)
        {
            if (d.kind != "nature") continue;
            TextAsset data = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Instances/" + d.name + ".bytes");
            if (data == null)
            {
                if (File.Exists(Path.Combine(Application.dataPath, "Namche/Instances/" + d.name + ".bytes"))) Warn("placement file did not import: " + d.name);
                continue;                                       // a spare model that the map does not use
            }
            List<Part> parts = partCache[d.name];
            if (parts.Count == 0) continue;
            bool plant = Has(d.name, "Grass", "Daisy", "Flower", "Dandelion", "Fern"), small = Has(d.name, "SmallRock", "Shrub"), cliff = Has(d.name, "Cliff", "Slab");
            int first = parts.Count > 1 && Has(d.name, "Grass", "Daisy", "Flower", "Boulder", "Cliff", "Log", "Stump", "Rock", "Shrub") ? 1 : 0;   // the heaviest level is for close-up film shots
            if (plant) first = Mathf.Max(0, parts.Count - 3);
            float[] until = plant ? new[] { 5f, 16f, 999f } : small ? new[] { 9f, 35f, 999f } : cliff ? new[] { 25f, 140f, 999f } : new[] { 15f, 70f, 999f };
            NamcheInstances.Kind k = new NamcheInstances.Kind();
            k.name = d.name;
            k.data = data;
            k.cullDistance = plant ? 65f : small ? 170f : cliff ? 1500f : 1300f;
            k.cellSize = plant ? 12f : small ? 48f : 100f;
            k.collision = parts[Mathf.Max(0, parts.Count - 2)].mesh;
            k.castShadows = !plant;
            k.solid = !plant && !Has(d.name, "Shrub");
            k.lods = new NamcheInstances.Lod[parts.Count - first];
            for (int i = 0; i < k.lods.Length; i++)
            {
                Part p = parts[i + first];
                if (p.local != Matrix4x4.identity && !Near(p.local)) Warn(d.name + " is rotated inside its file; its instances may face the wrong way");
                NamcheInstances.Lod l = new NamcheInstances.Lod();
                l.mesh = p.mesh;
                l.materials = p.mats;
                l.untilDistance = until[Mathf.Min(i, 2)];
                k.lods[i] = l;
            }
            inst.kinds.Add(k);
        }
        foreach (string n in man.treeNames)                     // the terrain only keeps the solid trunks; the trees are drawn here
        {
            List<Part> parts = partCache[n];
            bool sapling = n.Contains("Sapling");
            float[] until = sapling ? new[] { 8f, 22f, 90f } : new[] { 13f, 38f, 115f, 99999f };
            NamcheInstances.Tree t = new NamcheInstances.Tree();
            t.cullDistance = sapling ? 90f : 99999f;
            t.lods = new NamcheInstances.Lod[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                NamcheInstances.Lod l = new NamcheInstances.Lod();
                l.mesh = parts[i].mesh;
                l.materials = parts[i].mats;
                l.untilDistance = until[Mathf.Min(i, until.Length - 1)];
                t.lods[i] = l;
            }
            inst.trees.Add(t);
        }
        g.SetActive(true);
    }

    static bool Near(Matrix4x4 m)
    {
        for (int i = 0; i < 16; i++) if (Mathf.Abs(m[i] - Matrix4x4.identity[i]) > 0.001f) return false;
        return true;
    }

    // ------------------------------------------------------------------ light and camera
    static void SunAndCamera(Dictionary<string, Material> mats)
    {
        Material sky = new Material(Shader.Find("Namche/Sky"));      // photographed sky by day, coloured air, stars and clouds through the day
        sky.SetTexture("_MainTex", Tex("Sky"));
        sky.SetFloat("_Rotation", 256.2f);                      // puts the sun of the photo where the light comes from
        sky.SetFloat("_Exposure", 1.15f);
        sky = Save(sky, Gen + "/Materials/M_Sky.mat");
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1.35f;
        GameObject s = new GameObject("Sun");
        Light l = s.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 2.7f;
        l.color = new Color(1f, 0.92f, 0.80f);
        l.shadows = LightShadows.Soft;
        s.transform.rotation = Quaternion.Euler(38f, 48f, 0f);
        RenderSettings.sun = l;
        RenderSettings.fog = false;                                  // the full-screen air pass (NamcheAtmosphere) draws the haze
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.00009f;
        RenderSettings.fogColor = new Color(0.66f, 0.73f, 0.82f);
        GameObject vg = new GameObject("Film look");
        Volume vol = vg.AddComponent<Volume>();
        vol.isGlobal = true;
        VolumeProfile look = Save(ScriptableObject.CreateInstance<VolumeProfile>(), Gen + "/FilmLook.asset");
        Tonemapping tone = look.Add<Tonemapping>(true);
        tone.mode.value = TonemappingMode.ACES;
        ColorAdjustments grade = look.Add<ColorAdjustments>(true);
        grade.postExposure.value = 0.32f;
        grade.contrast.value = 20f;
        grade.saturation.value = 4f;                                   // richer cloth, roofs and prayer flags
        WhiteBalance white = look.Add<WhiteBalance>(true);
        white.temperature.value = 3f;
        SplitToning split = look.Add<SplitToning>(true);                       // cool shadows, warm light
        split.shadows.value = new Color(0.43f, 0.49f, 0.57f);
        split.highlights.value = new Color(0.57f, 0.52f, 0.45f);
        split.balance.value = 8f;
        ShadowsMidtonesHighlights tones = look.Add<ShadowsMidtonesHighlights>(true);   // deep blue-grey shade, clean midtones
        tones.shadows.value = new Vector4(0.96f, 0.98f, 1.06f, -0.04f);
        tones.highlights.value = new Vector4(1.03f, 1.0f, 0.96f, 0.02f);
        Vignette corners = look.Add<Vignette>(true);
        corners.intensity.value = 0.24f;
        corners.smoothness.value = 0.45f;
        Bloom bloom = look.Add<Bloom>(true);
        bloom.threshold.value = 0.95f;
        bloom.intensity.value = 0.38f;
        bloom.scatter.value = 0.68f;
        SunGlare(l);
        foreach (VolumeComponent vc in look.components) AssetDatabase.AddObjectToAsset(vc, look);
        EditorUtility.SetDirty(look);
        vol.sharedProfile = look;
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
        {
            urp.shadowDistance = Mathf.Max(urp.shadowDistance, 400f);
            urp.shadowCascadeCount = 4;
            SerializedObject so = new SerializedObject(urp);                 // crisp, soft-edged sun shadows
            foreach (var kv in new (string, int)[] { ("m_MainLightShadowmapResolution", 4096), ("m_SoftShadowQuality", 3) }) { SerializedProperty sp = so.FindProperty(kv.Item1); if (sp != null) sp.intValue = kv.Item2; }
            SerializedProperty soft = so.FindProperty("m_SoftShadowsSupported");
            if (soft != null) soft.boolValue = true;
            SerializedProperty hdr = so.FindProperty("m_SupportsHDR");
            if (hdr != null) hdr.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            Debug.Log("[Namche] set the shadow distance to " + urp.shadowDistance + " m in " + urp.name);
        }
        GameObject c = new GameObject("Main Camera");
        c.tag = "MainCamera";
        Camera cam = c.AddComponent<Camera>();
        c.AddComponent<AudioListener>();
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 21250f;
        cam.fieldOfView = 45f;
        c.transform.position = new Vector3(-600f, 555f, -165f);
        c.transform.rotation = Quaternion.Euler(-3f, 101f, 0f);

        // the clock: sun, moon, sky colours, haze and exposure for every hour
        GameObject clock = new GameObject("Sky and time");
        NamcheSky ns = clock.AddComponent<NamcheSky>();
        ns.sun = l;
        ns.sky = sky;
        ns.look = vol;
        List<Material> glow = new List<Material>();
        foreach (string n in new[] { "M_Glass" })
        {
            Material g;
            if (mats.TryGetValue(n, out g) && g != null) glow.Add(g);
        }
        ns.glowAtNight = glow.ToArray();
        // warm light spilling from the doors of the lodges and houses near the square after dark
        List<Light> lamps = new List<Light>();
        GameObject village = GameObject.Find("Village");
        if (village != null)
        {
            Vector3 square = new Vector3(-196f, 467f, -190f);
            List<Transform> fronts = new List<Transform>();
            foreach (Transform grp in village.transform)
                if (grp.name.StartsWith("House_") || grp.name == "Lodge") foreach (Transform h in grp) fronts.Add(h);
            foreach (Transform h in fronts.OrderBy(h => (h.position - square).sqrMagnitude).Take(18))
            {
                GameObject lg = new GameObject("Porch lamp");
                lg.transform.SetParent(clock.transform, false);
                lg.transform.position = Porch(h) + Vector3.up * 2.3f - h.right * 0.6f;
                Light pl = lg.AddComponent<Light>();
                pl.type = LightType.Point;
                pl.range = 9f;
                pl.intensity = 6f;
                pl.color = new Color(1f, 0.66f, 0.36f);
                pl.shadows = LightShadows.None;
                pl.enabled = false;
                lamps.Add(pl);
            }
        }
        ns.lamps = lamps.ToArray();
        ns.Preview();
        DynamicGI.UpdateEnvironment();
    }
}
