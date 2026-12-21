using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// The look of the high Khumbu: boulder walls instead of flat ones, whitewashed houses under painted tin, and cloud on the valley sides.
public static partial class NamcheSetup
{
    static float Hash(Vector3 p, float k) { return Mathf.Repeat(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f + k * 37.7f) * 43758.547f, 1f); }

    static void Scenic(Transform root)
    {
        GameObject village = GameObject.Find("Village"), marks = GameObject.Find("Landmarks");
        Material[] tins = { Tinted("M_MetalBlue", "M_TinBlue", new Color(0.72f, 1.05f, 1.7f)), Tinted("M_MetalGreen", "M_TinGreen", new Color(0.75f, 1.25f, 1.05f)), Tinted("M_MetalRust", "M_TinRed", new Color(1.25f, 0.62f, 0.55f)) };
        Material white = Tinted("M_Plaster", "M_Whitewash", new Color(1.08f, 1.05f, 0.98f)), rust = Use("M_MetalRust"), slate = Use("M_Slate"), stone = Use("M_StoneWall"), dark = Use("M_StoneBlock");
        Mesh[] walls = Enumerable.Range(0, 4).Select(i => ExtraPrefab("Bld_Boulders" + i)).Where(g => g != null).Select(g => g.GetComponent<MeshFilter>().sharedMesh).ToArray();
        Material boulder = Use("M_X_Boulder");
        int swapped = 0, painted = 0;
        foreach (GameObject part in new[] { village, marks })
        {
            if (part == null) continue;
            foreach (Transform group in part.transform)
                foreach (Transform t in group)
                {
                    if (group.name == "StoneWall_4m" && walls.Length > 0)
                    {
                        MeshFilter f = t.GetComponentsInChildren<MeshFilter>(true).OrderByDescending(m => m.sharedMesh != null ? m.sharedMesh.vertexCount : 0).FirstOrDefault();
                        if (f == null) continue;
                        f.sharedMesh = walls[(int)(Hash(t.position, 1f) * walls.Length) % walls.Length];
                        f.GetComponent<MeshRenderer>().sharedMaterials = new[] { boulder };
                        foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true)) if (r.gameObject != f.gameObject) r.sharedMaterials = r.sharedMaterials.Select(m => dark).ToArray();
                        foreach (Transform q in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(q.gameObject, StaticEditorFlags.OccludeeStatic);
                        RoundStones(t.gameObject, f);
                        swapped++;
                    }
                    else if (group.name.StartsWith("House_") || group.name == "Lodge" || group.name == "Shed" || group.name == "FieldHut")
                    {
                        float a = Hash(t.position, 2f), b = Hash(t.position, 3f);
                        Material roof = a < 0.36f ? tins[0] : a < 0.68f ? tins[1] : a < 0.84f ? tins[2] : null;
                        bool wash = b < 0.6f && (group.name.StartsWith("House_") || group.name == "Lodge");
                        foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true))
                            r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? m : roof != null && (m == rust || m == slate) ? roof : wash && m == stone ? white : m).ToArray();
                        painted++;
                    }
                }
        }
        Clouds(root);
        Debug.Log("[Namche] scenic: " + swapped + " boulder walls, " + painted + " houses painted");
    }

    static void Clouds(Transform root)
    {
        const int N = 256;
        Texture2D noise = new Texture2D(N, N, TextureFormat.RGBA32, true, true);
        Color[] px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float v = 0f, amp = 0.5f;
                for (int o = 4; o <= 64; o *= 2, amp *= 0.55f)
                {
                    float fx = x / (float)N, fy = y / (float)N;                       // blended with its own copy so it tiles
                    float P(float u, float w) { return Mathf.PerlinNoise(u * o + o * 3.1f, w * o + 7.3f); }
                    v += amp * Mathf.Lerp(Mathf.Lerp(P(fx, fy), P(fx - 1f, fy), fx), Mathf.Lerp(P(fx, fy - 1f), P(fx - 1f, fy - 1f), fx), fy);
                }
                v = Mathf.Clamp01((v / 1.05f - 0.5f) * 1.9f + 0.5f);
                px[y * N + x] = new Color(v, v, v, 1f);
            }
        noise.SetPixels(px);
        noise.Apply();
        noise.wrapMode = TextureWrapMode.Repeat;
        noise = Save(noise, Gen + "/CloudNoise.asset");
        Material m = new Material(Shader.Find("Namche/Cloud"));
        m.SetTexture("_Noise", noise);
        m = Save(m, Gen + "/Materials/M_CloudBank.mat");
        Terrain[] land = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        float Ground(float x, float z) { foreach (Terrain t in land) { Vector3 o = t.transform.position, s = t.terrainData.size; if (x >= o.x && x < o.x + s.x && z >= o.z && z < o.z + s.z) return o.y + t.SampleHeight(new Vector3(x, 0, z)); } return -9999f; }
        System.Random g = new System.Random(11);
        float R(float a, float b) { return a + (b - a) * (float)g.NextDouble(); }
        List<Vector3> pos = new List<Vector3>(), size = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tri = new List<int>();
        Vector2 town = new Vector2(-196f, -190f);
        int banks = 0;
        for (int tries = 0; tries < 6000 && banks < 90; tries++)
        {
            float x = R(-7000f, 7000f), z = R(-7000f, 7000f), y = Ground(x, z), far = Vector2.Distance(new Vector2(x, z), town);
            if (y < 420f || y > 1700f || far < 1500f) continue;
            float slope = Mathf.Abs(Ground(x + 60f, z) - y) + Mathf.Abs(Ground(x, z + 60f) - y);
            if (slope < 45f) continue;                                                // only against the steep sides
            banks++;
            for (int k = 0; k < 4; k++)
            {
                float w = R(320f, 780f), seed = R(0f, 1f);
                Vector3 c = new Vector3(x + R(-380f, 380f), y + R(20f, 220f), z + R(-380f, 380f));
                int b = pos.Count;
                foreach (Vector2 q in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) }) { pos.Add(c); uv.Add(q); size.Add(new Vector3(w, w * R(0.26f, 0.42f), seed)); }
                tri.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
        }
        Mesh mesh = new Mesh { name = "Cloud banks" };
        mesh.SetVertices(pos); mesh.SetUVs(0, uv); mesh.SetUVs(1, size); mesh.SetTriangles(tri, 0);
        mesh.bounds = new Bounds(Vector3.up * 800f, new Vector3(17000f, 4000f, 17000f));
        mesh = Save(mesh, Gen + "/CloudBanks.asset");
        GameObject go = new GameObject("Cloud banks");
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }
}
