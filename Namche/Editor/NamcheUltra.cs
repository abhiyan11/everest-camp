using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// Ultra detail, when Tools/ultra-textures has been run: 8K surfaces, 4K ground, real materials on everything namche-gen made
/// in flat colours, rounder boulders in the walls and scanned props. Without those files the map builds as before.
public static partial class NamcheSetup
{
    static bool HasTex(string n) { return File.Exists(Path.Combine(Application.dataPath, "Namche/Textures/" + n + ".jpg")) || File.Exists(Path.Combine(Application.dataPath, "Namche/Textures/" + n + ".png")); }
    static bool UltraGround { get { return File.Exists(Path.Combine(Application.dataPath, "Namche/Ground/Ultra/path_N.jpg")); } }

    /// The size to import a picture at: its own, up to 8K.
    static int SizeOf(TextureImporter t)
    {
        int w, h;
        t.GetSourceTextureWidthAndHeight(out w, out h);
        return Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(w, h)), 256, 8192);
    }

    static void Sharp(TextureImporter t, int size)
    {
        if (size < 4096) return;
        TextureImporterPlatformSettings pc = t.GetPlatformTextureSettings("Standalone");
        pc.overridden = true;
        pc.maxTextureSize = size;
        pc.format = TextureImporterFormat.BC7;                             // no blocks in close-ups
        pc.compressionQuality = 50;
        t.SetPlatformTextureSettings(pc);
    }

    /// One 4K texture array from the nine separate ground pictures.
    static Texture2DArray GroundArray(bool colour)
    {
        string end = colour ? "_D" : "_N", path = Gen + "/Terrain/Ultra" + end + ".asset";
        Texture2DArray had = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
        if (had != null && had.width == 4096) return had;
        Step("4K ground", 0, 1);
        Texture2DArray a = null;
        for (int i = 0; i < GroundKinds.Length; i++)
        {
            string f = Root + "/Ground/Ultra/" + GroundKinds[i] + end + ".jpg";
            TextureImporter t = (TextureImporter)AssetImporter.GetAtPath(f);
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = colour;
            t.mipmapEnabled = true;
            t.isReadable = true;
            t.streamingMipmaps = false;
            t.maxTextureSize = 4096;
            Sharp(t, 4096);
            t.SaveAndReimport();
            Texture2D s = AssetDatabase.LoadAssetAtPath<Texture2D>(f);
            if (a == null) a = new Texture2DArray(s.width, s.height, GroundKinds.Length, s.format, true, !colour) { name = "Ultra" + end, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            Graphics.CopyTexture(s, 0, a, i);
            Resources.UnloadAsset(s);
        }
        a = Save(a, path);
        SerializedObject so = new SerializedObject(a);
        SerializedProperty r = so.FindProperty("m_IsReadable");            // one copy in the graphics card is enough
        if (r != null) { r.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
        AssetDatabase.SaveAssets();
        Debug.Log("[Namche] ultra ground" + end + ": " + a.depth + " x " + a.width + " " + a.format);
        return a;
    }

    /// Dresses a material in a set of pictures. own: keep the material's own colour and take only the relief and the shine.
    static void Skin(Material m, string set, float tile, float bump, bool own = false, Color? tint = null)
    {
        if (m == null || !HasTex("T_" + set + "_D")) return;
        if (!own) { m.SetTexture("_BaseMap", Tex("T_" + set + "_D")); m.SetColor("_BaseColor", tint ?? Color.white); }
        m.SetTextureScale("_BaseMap", Vector2.one * tile);
        if (HasTex("T_" + set + "_N")) { m.SetTexture("_BumpMap", Tex("T_" + set + "_N")); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
        if (HasTex("T_" + set + "_Mask"))
        {
            Texture2D k = Tex("T_" + set + "_Mask");
            m.SetTexture("_MetallicGlossMap", k);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetTexture("_OcclusionMap", k);
            m.EnableKeyword("_OCCLUSIONMAP");
            m.SetFloat("_Smoothness", 1f);
        }
        EditorUtility.SetDirty(m);
    }

    /// Real surfaces for everything namche-gen paints in one flat colour.
    static void UltraMaterials(Dictionary<string, Material> mats)
    {
        Material M(string n) { Material m; mats.TryGetValue(n, out m); return m; }
        Skin(M("M_X_RoofBlue"), "MetalBlue", 0.5f, 1f);
        Skin(M("M_X_RoofGreen"), "MetalGreen", 0.5f, 1f);
        Skin(M("M_X_RoofRed"), "MetalRust", 0.5f, 1f, false, new Color(1f, 0.55f, 0.48f));
        Skin(M("M_X_Asphalt"), "Asphalt", 0.25f, 1f);
        Skin(M("M_X_Road"), "Flagstone", 0.8f, 1.5f, false, new Color(0.70f, 0.80f, 0.95f));
        Skin(M("M_X_Paving"), "Flagstone", 0.9f, 1.5f, false, new Color(0.72f, 0.82f, 0.97f));
        Skin(M("M_X_Verge"), "Trail", 0.4f, 1.2f);
        Skin(M("M_X_Soil"), "Trail", 0.5f, 1.2f, false, new Color(0.62f, 0.47f, 0.36f));
        Skin(M("M_X_Boulder"), "RockSkin", 0.62f, 1.6f, false, new Color(1.30f, 1.26f, 1.20f));
        foreach (string n in mats.Keys.Where(k => k.StartsWith("M_X_Cloth_")).ToArray()) Skin(mats[n], "Denim", 3f, 0.7f, true);
        foreach (string n in new[] { "M_X_Paint_Red", "M_X_Paint_Yellow", "M_X_Paint_Orange", "M_X_Paint_Green" }) Skin(M(n), "PlasterWorn", 0.6f, 0.5f, true);
        foreach (string n in new[] { "Blue", "White", "Red", "Green", "Yellow" })
        {
            Material f = M("M_X_Flag_" + n);
            if (f == null) continue;
            f.shader = Shader.Find("Namche/Flag");
            f.SetTexture("_BaseMap", Tex("T_Flags_D"));
            f.SetTexture("_BumpMap", Tex("T_Flags_N"));
            f.SetColor("_BaseColor", Color.white);
            f.SetFloat("_Slice", Array.IndexOf(new[] { "Blue", "White", "Red", "Green", "Yellow" }, n));
            EditorUtility.SetDirty(f);
        }
    }

    /// The flags of namche-gen are measured in metres; the flag shader wants 0 to 1 over each print, with 1 where the cloth is tied.
    static void FlagPrint(Vector3[] at, Vector3[] up, Vector2[] uv, int from, int count)
    {
        int strip = 0;
        for (int i = from; i < from + count;)
        {
            if (i + 3 >= from + count || (up[i] - up[i + 2]).sqrMagnitude > 1e-6f || (up[i] - up[i + 3]).sqrMagnitude > 1e-6f) { uv[i++] = new Vector2(0.5f, 1f); continue; }
            if (at[i].y < at[i + 2].y - 0.05f) { uv[i] = new Vector2(0, 0); uv[i + 1] = new Vector2(1, 0); uv[i + 2] = new Vector2(1, 1); uv[i + 3] = new Vector2(0, 1); }       // hangs from a rope
            else                                                                                          // a tall banner: tied along the pole, free at the outer edge
            {
                float a = strip % 2 == 0 ? 1f : 0.5f, b = a - 0.5f, x = strip / 2 % 3 / 3f;
                uv[i] = new Vector2(x, a); uv[i + 1] = new Vector2(x, b); uv[i + 2] = new Vector2(x + 1f / 3f, b); uv[i + 3] = new Vector2(x + 1f / 3f, a);
                strip++;
            }
            i += 4;
        }
    }

    // ------------------------------------------------------------------ boulders
    static readonly Dictionary<Mesh, Mesh> finer = new Dictionary<Mesh, Mesh>();

    static float Rough3(Vector3 p) { return (Mathf.PerlinNoise(p.x + 31.4f, p.y + p.z * 0.71f) + Mathf.PerlinNoise(p.y + 17.1f, p.z + p.x * 0.63f) + Mathf.PerlinNoise(p.z + 53.7f, p.x + p.y * 0.57f)) / 1.5f - 1f; }

    /// A blocky stone mesh made round and rough: every triangle cut in four (twice), smoothed, then pushed about like weathered rock.
    static Mesh Finer(Mesh src, int rounds, float amount, string save)
    {
        Mesh done;
        if (finer.TryGetValue(src, out done) && done != null) return done;
        Vector3[] sv = src.vertices;
        Dictionary<Vector3Int, int> at = new Dictionary<Vector3Int, int>();
        List<Vector3> v = new List<Vector3>();
        int[] same = new int[sv.Length];
        for (int i = 0; i < sv.Length; i++)
        {
            Vector3Int k = Vector3Int.RoundToInt(sv[i] * 5000f);
            if (!at.TryGetValue(k, out same[i])) { at[k] = same[i] = v.Count; v.Add(sv[i]); }
        }
        List<int> t = src.triangles.Select(i => same[i]).ToList();
        for (int r = 0; r < rounds; r++)
        {
            Dictionary<long, int> mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                int m;
                if (!mid.TryGetValue(k, out m)) { mid[k] = m = v.Count; v.Add((v[a] + v[b]) * 0.5f); }
                return m;
            }
            List<int> n = new List<int>(t.Count * 4);
            for (int i = 0; i < t.Count; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                n.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
            }
            t = n;
            Vector3[] sum = new Vector3[v.Count];
            int[] count = new int[v.Count];
            for (int i = 0; i < t.Count; i += 3)
                for (int k = 0; k < 3; k++) { int a = t[i + k], b = t[i + (k + 1) % 3]; sum[a] += v[b]; count[a]++; sum[b] += v[a]; count[b]++; }
            for (int i = 0; i < v.Count; i++) if (count[i] > 0) v[i] = Vector3.Lerp(v[i], sum[i] / count[i], 0.42f);
        }
        Vector3[] nrm = Normals(v, t);
        for (int i = 0; i < v.Count; i++)
        {
            Vector3 p = v[i];
            float chip = Mathf.Abs(Rough3(p * 2.9f));                                                       // creases where the stone split
            v[i] += nrm[i] * (amount * (0.040f + 0.075f * Rough3(p * 2.6f) + 0.045f * Rough3(p * 6.1f) - 0.040f * Mathf.Exp(-chip * 9f) + 0.016f * Rough3(p * 13f) + 0.007f * Rough3(p * 31f)));
        }
        nrm = Normals(v, t);
        // stone runs on across the faces: each triangle takes its picture from the side it looks to
        Dictionary<long, int> split = new Dictionary<long, int>();
        List<Vector3> ov = new List<Vector3>(), on = new List<Vector3>();
        List<Vector2> ou = new List<Vector2>();
        int[] ot = new int[t.Count];
        for (int i = 0; i < t.Count; i += 3)
        {
            Vector3 f = nrm[t[i]] + nrm[t[i + 1]] + nrm[t[i + 2]], q = new Vector3(Mathf.Abs(f.x), Mathf.Abs(f.y), Mathf.Abs(f.z));
            int axis = q.y >= q.x && q.y >= q.z ? 1 : q.x >= q.z ? 0 : 2;
            for (int k = 0; k < 3; k++)
            {
                int a = t[i + k], o;
                long key = (long)a * 3 + axis;
                if (!split.TryGetValue(key, out o))
                {
                    split[key] = o = ov.Count;
                    Vector3 p = v[a];
                    ov.Add(p);
                    on.Add(nrm[a]);
                    ou.Add((axis == 1 ? new Vector2(p.x, p.z) : axis == 0 ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / 1.3f);
                }
                ot[i + k] = o;
            }
        }
        Mesh m2 = new Mesh { name = src.name + " fine", indexFormat = ov.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m2.SetVertices(ov);
        m2.SetNormals(on);
        m2.SetUVs(0, ou);
        m2.SetTriangles(ot, 0);
        m2.RecalculateTangents();
        m2.RecalculateBounds();
        MeshUtility.Optimize(m2);
        return finer[src] = Save(m2, Gen + "/Rooms/" + save + ".asset");
    }

    static Vector3[] Normals(List<Vector3> v, List<int> t)
    {
        Vector3[] n = new Vector3[v.Count];
        for (int i = 0; i < t.Count; i += 3)
        {
            Vector3 f = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            n[t[i]] += f; n[t[i + 1]] += f; n[t[i + 2]] += f;
        }
        for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized;
        return n;
    }

    /// Rounder stones close up, the light version further away, for every object that uses this mesh as its best level.
    static void RoundStones(GameObject g, MeshFilter f)
    {
        if (f == null || f.sharedMesh == null || !HasTex("T_RockSkin_D")) return;
        Mesh light = f.sharedMesh, fine = Finer(light, 2, 1f, light.name + "_Fine");
        MeshRenderer near = f.GetComponent<MeshRenderer>();
        GameObject h = new GameObject("Close up");
        h.transform.SetParent(f.transform, false);
        h.layer = f.gameObject.layer;
        h.AddComponent<MeshFilter>().sharedMesh = fine;
        MeshRenderer r = h.AddComponent<MeshRenderer>();
        r.sharedMaterials = near.sharedMaterials;
        LODGroup lg = g.GetComponent<LODGroup>();
        LOD[] had = lg != null ? lg.GetLODs() : new[] { new LOD(0.01f, new Renderer[] { near }) };
        if (lg == null) lg = g.AddComponent<LODGroup>();
        List<LOD> all = new List<LOD> { new LOD(Mathf.Max(0.42f, had[0].screenRelativeTransitionHeight + 0.02f), new Renderer[] { r }) };
        foreach (LOD l in had) all.Add(new LOD(Mathf.Min(l.screenRelativeTransitionHeight, all[all.Count - 1].screenRelativeTransitionHeight - 0.005f), l.renderers));
        lg.SetLODs(all.ToArray());
        lg.RecalculateBounds();
    }

    // ------------------------------------------------------------------ scanned props
    static readonly Dictionary<string, GameObject> scans = new Dictionary<string, GameObject>();

    /// A scanned object from Poly Haven (CC0) as a prefab with proper materials, or null when it has not been downloaded.
    static GameObject Scan(string name, string only = null)
    {
        string key = name + "/" + only;
        GameObject g;
        if (scans.TryGetValue(key, out g) && g != null) return g;
        string dir = Root + "/Props/" + name, path = dir + "/" + name + ".fbx";
        ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) return null;
        if (mi.userData != "namche-prop1")
        {
            mi.importCameras = mi.importLights = mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.indexFormat = ModelImporterIndexFormat.Auto;
            SetIfThere(mi, "generateMeshLods", true);
            mi.userData = "namche-prop1";
            mi.SaveAndReimport();
        }
        string folder = Path.Combine(Application.dataPath, "Namche/Props/" + name);
        string[] pics = Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".jpg") || f.EndsWith(".png")).Select(f => "Assets" + f.Substring(Application.dataPath.Length).Replace('\\', '/')).ToArray();
        Texture2D Pic(string mat, bool normal, bool linear, params string[] kinds)
        {
            // the picture of this material: the longest common start wins, so "x_door_diff" beats "x_diff" for material x_door
            string best = null;
            int most = -1;
            foreach (string p in pics)
            {
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                foreach (string k in kinds)
                {
                    int cut = n.LastIndexOf("_" + k);
                    if (cut < 0) continue;
                    string head = n.Substring(0, cut), m = mat.ToLowerInvariant();
                    int same = 0;
                    while (same < head.Length && same < m.Length && head[same] == m[same]) same++;
                    int score = same * 4 - Mathf.Abs(head.Length - m.Length);
                    if (best == null || score > most) { best = p; most = score; }
                }
            }
            if (best == null) return null;
            TextureImporter t = (TextureImporter)AssetImporter.GetAtPath(best);
            if (t.userData != "namche-prop1")
            {
                t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                t.sRGBTexture = !(normal || linear);
                t.streamingMipmaps = true;
                t.anisoLevel = 8;
                t.maxTextureSize = SizeOf(t);
                Sharp(t, t.maxTextureSize);
                t.userData = "namche-prop1";
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(best);
        }
        Dictionary<string, Material> made = new Dictionary<string, Material>();
        Material Dress(string mat)
        {
            Material m;
            if (made.TryGetValue(mat, out m)) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            Texture2D d = Pic(mat, false, false, "diff", "diffuse", "col"), n = Pic(mat, true, true, "nor_gl"), k = Pic(mat, false, true, "mask"), al = Pic(mat, false, true, "alpha");
            m.SetTexture("_BaseMap", d);
            if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            if (k != null) { m.SetTexture("_MetallicGlossMap", k); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetTexture("_OcclusionMap", k); m.EnableKeyword("_OCCLUSIONMAP"); m.SetFloat("_Smoothness", 1f); }
            else m.SetFloat("_Smoothness", 0.25f);
            if (d != null && al != null && UnityEngine.Experimental.Rendering.GraphicsFormatUtility.HasAlphaChannel(d.graphicsFormat))
            {
                m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cull", 0f);
                m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            return made[mat] = Save(m, Gen + "/Materials/P_" + name + "_" + string.Join("", mat.Split(Path.GetInvalidFileNameChars())) + ".mat");
        }
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(path), go = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true).Reverse().ToArray())
        {
            if (t == null) continue;
            MeshRenderer r = t.GetComponent<MeshRenderer>();
            bool later = System.Text.RegularExpressions.Regex.IsMatch(t.name, @"_LOD[1-9]");
            if (r != null && (later || only != null && t.name.IndexOf(only, StringComparison.OrdinalIgnoreCase) < 0)) { Object.DestroyImmediate(r); Object.DestroyImmediate(t.GetComponent<MeshFilter>()); continue; }
            if (r != null) r.sharedMaterials = r.sharedMaterials.Select(q => Dress(q == null ? name : q.name)).ToArray();
        }
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Warn("prop " + key + " is empty"); Object.DestroyImmediate(go); return null; }
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        GameObject root = new GameObject(only ?? name);                       // stands on its base, centred
        go.transform.SetParent(root.transform, true);
        go.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        LODGroup lg = root.AddComponent<LODGroup>();
        lg.SetLODs(new[] { new LOD(Mathf.Clamp(0.028f / Mathf.Max(b.size.magnitude, 0.5f), 0.004f, 0.03f), rs) });
        lg.RecalculateBounds();
        BoxCollider c = root.AddComponent<BoxCollider>();
        c.center = new Vector3(0f, b.size.y * 0.5f, 0f);
        c.size = b.size;
        g = PrefabUtility.SaveAsPrefabAsset(root, Gen + "/Prefabs/Scan_" + key.Replace('/', '_') + ".prefab");
        Object.DestroyImmediate(root);
        Debug.Log("[Namche] prop " + key + ": " + b.size.ToString("F2") + " m, " + made.Count + " material(s)");
        return scans[key] = g;
    }

    /// Puts a scanned prop down. weight above 0: it can be pushed, kicked and driven into; it sleeps until then.
    static GameObject Set(Transform parent, string name, Vector3 at, float turn, float size = 1f, float weight = 0f, string only = null, bool snap = true)
    {
        GameObject prefab = Scan(name, only);
        if (prefab == null) return null;
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        g.transform.SetParent(parent, false);
        if (snap) at.y = Ground(at);
        g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
        g.transform.localScale = Vector3.one * size;
        if (weight > 0f)
        {
            Rigidbody rb = g.AddComponent<Rigidbody>();
            rb.mass = weight;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            g.AddComponent<NamcheBreakable>().breaks = false;                  // knocks and rolls with a sound
        }
        else GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ReflectionProbeStatic);
        return g;
    }
}
