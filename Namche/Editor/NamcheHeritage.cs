using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// The old ways, made solid: flagstone trails with prayer flags strung across them and mani stones beside them,
/// a mountain airstrip with flags, fuel drums and porters' loads, a detailed twin turboprop in the colours of a Himalayan
/// carrier, and the Sherpa house from Sketchfab placed in the hamlets when its model is in Models/Heritage.
public static partial class NamcheSetup
{
    // ------------------------------------------------------------------ materials
    static readonly Dictionary<string, Material> heritageMats = new Dictionary<string, Material>();

    static Material Paint(string name, Color c, float metal, float smooth, bool lamp = false, Color glow = default, bool clear = false, bool twoSided = false)
    {
        Material had;
        if (heritageMats.TryGetValue(name, out had) && had != null) return had;
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.enableInstancing = true;
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", smooth);
        if (lamp)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", glow);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        if (clear)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        if (twoSided) { m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; }
        return heritageMats[name] = Save(m, Gen + "/Materials/" + name + ".mat");
    }

    /// A material of the map, or a plain stand-in when it is missing.
    static Material UseOr(string name, Color c, float smooth = 0.2f)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Materials/" + name + ".mat");
        return m != null ? m : Paint(name + "_Stand", c, 0f, smooth);
    }

    // ------------------------------------------------------------------ meshes made of rings
    /// Builds a mesh from rings of points (a loft) and boxes, with one list of triangles per material.
    /// Faces are turned to look away from the middle of their rings, so the order the points come in does not matter.
    class Loft
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int>[] tris;
        readonly List<Vector2Int> seams = new List<Vector2Int>();

        public Loft(int materials) { tris = new List<int>[materials]; for (int i = 0; i < materials; i++) tris[i] = new List<int>(); }

        static Vector3 Mid(Vector3[] r) { Vector3 s = Vector3.zero; foreach (Vector3 p in r) s += p; return s / r.Length; }

        void Face(int sub, int a, int b, int c, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(n, outward) < 0f) { int t = b; b = c; c = t; }
            tris[sub].Add(a); tris[sub].Add(b); tris[sub].Add(c);
        }

        public void Rings(IList<Vector3[]> rings, Func<Vector3, int> pick, bool capStart = false, bool capEnd = false, int capSub = 0)
        {
            int n = rings[0].Length, cols = n + 1, start = v.Count;
            float along = 0f;
            Vector3[] mids = rings.Select(Mid).ToArray();
            for (int r = 0; r < rings.Count; r++)
            {
                if (r > 0) along += (mids[r] - mids[r - 1]).magnitude;
                for (int k = 0; k < cols; k++) { v.Add(rings[r][k % n]); uv.Add(new Vector2((float)k / n * 2f, along)); }
                seams.Add(new Vector2Int(start + r * cols, start + r * cols + n));
            }
            for (int r = 0; r < rings.Count - 1; r++)
            {
                Vector3 axis = (mids[r] + mids[r + 1]) * 0.5f;
                for (int k = 0; k < n; k++)
                {
                    int a = start + r * cols + k, b = a + 1, c = a + cols, d = c + 1;
                    Vector3 centre = (v[a] + v[b] + v[c] + v[d]) * 0.25f;
                    int s = pick == null ? 0 : pick(centre);
                    Face(s, a, c, b, centre - axis);
                    Face(s, b, c, d, centre - axis);
                }
            }
            if (capStart) Cap(rings[0], capSub, mids[0] - mids[Mathf.Min(1, rings.Count - 1)]);
            if (capEnd) Cap(rings[rings.Count - 1], capSub, mids[rings.Count - 1] - mids[Mathf.Max(0, rings.Count - 2)]);
        }

        public void Cap(Vector3[] ring, int sub, Vector3 outward)
        {
            int c = v.Count;
            v.Add(Mid(ring)); uv.Add(new Vector2(0.5f, 0.5f));
            for (int k = 0; k < ring.Length; k++) { v.Add(ring[k]); uv.Add(new Vector2(ring[k].x, ring[k].z)); }
            for (int k = 0; k < ring.Length; k++) Face(sub, c, c + 1 + k, c + 1 + (k + 1) % ring.Length, outward);
        }

        /// A box with flat faces.
        public void Box(int sub, Vector3 centre, Vector3 size, Quaternion q)
        {
            Vector3 h = size * 0.5f;
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 d in dirs)
            {
                Vector3 a = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up, b = Vector3.Cross(d, a);
                int s = v.Count;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = d + a * (i < 2 ? -1f : 1f) + b * (i % 3 == 0 ? -1f : 1f);
                    v.Add(centre + q * Vector3.Scale(p, h));
                    uv.Add(new Vector2(Vector3.Dot(Vector3.Scale(p, h), a), Vector3.Dot(Vector3.Scale(p, h), b)));
                }
                Vector3 o = q * d;
                Face(sub, s, s + 1, s + 2, o);
                Face(sub, s, s + 2, s + 3, o);
            }
        }

        /// A quad seen from both sides (the material decides): for flags and signs.
        public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int s = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 0));
            tris[sub].AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        }

        public void Tube(int sub, Vector3 a, Vector3 b, float r0, float r1, int n = 10, bool caps = true)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized, up = Vector3.Cross(side, axis);
            Vector3[] Ring(Vector3 c, float r) { Vector3[] p = new Vector3[n]; for (int k = 0; k < n; k++) { float t = k * Mathf.PI * 2f / n; p[k] = c + (side * Mathf.Cos(t) + up * Mathf.Sin(t)) * r; } return p; }
            Rings(new[] { Ring(a, r0), Ring(b, r1) }, p => sub, caps, caps, sub);
        }

        public Mesh Make(string name)
        {
            Mesh m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.subMeshCount = tris.Length;
            for (int i = 0; i < tris.Length; i++) m.SetTriangles(tris[i], i);
            m.RecalculateNormals();
            Vector3[] nrm = m.normals;
            foreach (Vector2Int s in seams) { Vector3 a = (nrm[s.x] + nrm[s.y]).normalized; nrm[s.x] = nrm[s.y] = a; }    // no crease where a ring closes
            m.normals = nrm;
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }

    /// A rounded box section: a superellipse, square-ish when sharp is high.
    static Vector3[] Section(float z, float cy, float rx, float ry, float sharp, int n)
    {
        Vector3[] p = new Vector3[n];
        for (int k = 0; k < n; k++)
        {
            float t = k * Mathf.PI * 2f / n, c = Mathf.Cos(t), s = Mathf.Sin(t), e = 2f / sharp;
            p[k] = new Vector3(rx * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), cy + ry * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e), z);
        }
        return p;
    }

    /// A wing section: lead is the front edge, chord runs back along -Z, the thickness is across `up`.
    static Vector3[] Airfoil(Vector3 lead, Vector3 back, Vector3 up, float chord, float thick, int n)
    {
        Vector3[] p = new Vector3[n];
        int half = n / 2;
        for (int k = 0; k < n; k++)
        {
            bool top = k < half;
            float u = top ? 1f - (float)k / half : (float)(k - half) / (n - half);    // 1 at the trailing edge, 0 at the leading edge
            u = u * u * (3f - 2f * u) * 0.35f + u * 0.65f;                               // more points near the nose
            float x = u, yt = 5f * thick * (0.2969f * Mathf.Sqrt(x) - 0.1260f * x - 0.3516f * x * x + 0.2843f * x * x * x - 0.1036f * x * x * x * x);
            float camber = thick * 0.25f * Mathf.Sin(Mathf.PI * x);
            p[k] = lead + back * (x * chord) + up * ((top ? yt : -yt) + camber) * chord;
        }
        return p;
    }

    // ------------------------------------------------------------------ the plane
    const int AW = 0, AR = 1, AB = 2, AG = 3, AK = 4, AS = 5, AU = 6, AY = 7, ANR = 8, ANG = 9;

    static Material[] PlaneMaterials()
    {
        Material[] all = PlanePaints();
        for (int i = 0; i < 3; i++)                                                        // riveted panels, seams and grime under every paint
        {
            Color c = all[i].GetColor("_BaseColor");
            if (all[i].GetTexture("_BaseMap") != null) continue;
            Skin(all[i], "AirSkin", 1f, 0.8f, false, c);
            all[i].SetTextureScale("_BaseMap", new Vector2(1f, 1f / 3f));
        }
        return all;
    }

    static Material[] PlanePaints()
    {
        return new[]
        {
            Paint("M_Air_White", new Color(0.92f, 0.92f, 0.90f), 0.05f, 0.74f),
            Paint("M_Air_Red", new Color(0.66f, 0.05f, 0.07f), 0.05f, 0.72f),
            Paint("M_Air_Blue", new Color(0.05f, 0.15f, 0.40f), 0.05f, 0.72f),
            Paint("M_Air_Glass", new Color(0.02f, 0.03f, 0.04f), 0.5f, 0.96f),
            Paint("M_Air_Black", new Color(0.025f, 0.025f, 0.03f), 0f, 0.38f),
            Paint("M_Air_Metal", new Color(0.56f, 0.57f, 0.60f), 0.9f, 0.62f),
            Paint("M_Air_Rubber", new Color(0.05f, 0.05f, 0.05f), 0f, 0.2f),
            Paint("M_Air_Tip", new Color(0.92f, 0.70f, 0.10f), 0f, 0.5f),
            Paint("M_Air_NavRed", new Color(0.5f, 0.02f, 0.02f), 0f, 0.9f, true, new Color(3f, 0.1f, 0.08f)),
            Paint("M_Air_NavGreen", new Color(0.02f, 0.5f, 0.1f), 0f, 0.9f, true, new Color(0.1f, 3f, 0.4f)),
            Decal("M_Air_Livery", "T_Decal_Livery_D", 0.6f), Decal("M_Air_Reg", "T_Decal_Reg_D", 0.6f),
        };
    }

    /// The airframe: a squared fuselage with a long nose and a stepped windscreen, a straight high wing on struts,
    /// two turboprops slung under it, fixed gear and a tall swept fin with a white peak on red.
    static Mesh Airframe()
    {
        Loft L = new Loft(12);
        const float CY = 1.92f;
        float[,] st =
        {
            // z,     centre y, half width, half height, squareness
            { 6.58f, 1.80f, 0.02f, 0.02f, 2.0f }, { 6.45f, 1.80f, 0.20f, 0.18f, 2.1f }, { 6.25f, 1.81f, 0.36f, 0.32f, 2.2f },
            { 5.95f, 1.83f, 0.52f, 0.47f, 2.3f }, { 5.55f, 1.86f, 0.66f, 0.64f, 2.5f }, { 5.05f, 1.90f, 0.78f, 0.80f, 2.7f },
            { 4.45f, 1.92f, 0.84f, 0.88f, 2.8f }, { 3.40f, CY, 0.86f, 0.90f, 2.9f }, { 0.00f, CY, 0.86f, 0.90f, 2.9f },
            { -3.80f, CY, 0.86f, 0.90f, 2.9f }, { -4.90f, 1.96f, 0.82f, 0.86f, 2.8f }, { -6.00f, 2.06f, 0.68f, 0.72f, 2.5f },
            { -7.10f, 2.20f, 0.50f, 0.52f, 2.3f }, { -8.20f, 2.38f, 0.30f, 0.30f, 2.1f }, { -9.10f, 2.52f, 0.12f, 0.13f, 2.0f },
            { -9.40f, 2.56f, 0.03f, 0.03f, 2.0f },
        };
        // the stations, with three more rings between each pair so the paint lines run smooth to the tail
        List<float[]> rows = new List<float[]>();
        for (int i = 0; i < st.GetLength(0); i++)
            for (int k = 0; k < (i < st.GetLength(0) - 1 ? 4 : 1); k++)
            {
                float[] r = new float[5];
                for (int j = 0; j < 5; j++) r[j] = i < st.GetLength(0) - 1 ? Mathf.Lerp(st[i, j], st[i + 1, j], k / 4f) : st[i, j];
                rows.Add(r);
            }
        float[] At(float z)                                                                              // the section at any point along the body
        {
            for (int i = 0; i < st.GetLength(0) - 1; i++)
                if (z <= st[i, 0] && z >= st[i + 1, 0]) { float t = Mathf.InverseLerp(st[i, 0], st[i + 1, 0], z); return new[] { Mathf.Lerp(st[i, 1], st[i + 1, 1], t), Mathf.Lerp(st[i, 3], st[i + 1, 3], t) }; }
            return new[] { CY, 0.9f };
        }
        List<Vector3[]> body = rows.Select(r => Section(r[0], r[1], r[2], r[3], r[4], 48)).ToList();
        L.Rings(body, p =>
        {
            float[] s = At(p.z);
            float v = (p.y - s[0]) / Mathf.Max(s[1], 0.05f);                                              // -1 at the keel, 1 on the roof
            if (p.z > 4.55f && p.z < 5.65f && v > 0.36f && Mathf.Abs(p.x) < 0.74f) return AG;           // the windscreen
            if (v < -0.52f && p.z > -8.6f && p.z < 6.2f) return AB;                                       // a blue belly
            if (v > -0.30f && v < -0.10f && p.z < 6.0f && p.z > -8.8f) return AR;                         // the red cheat line under the windows
            return AW;
        }, true, true, AW);

        // the name along both sides and the registration by the tail, laid on the curve of the hull
        void Print(int sub, float side, float z0, float z1, float v0, float v1)
        {
            const int A = 24, B = 5;
            int first = L.v.Count;
            for (int i = 0; i <= A; i++)
                for (int j = 0; j <= B; j++)
                {
                    float z = Mathf.Lerp(z0, z1, i / (float)A), v = Mathf.Lerp(v0, v1, j / (float)B), rx = 0.86f, sharp = 2.9f;
                    for (int r = 0; r < st.GetLength(0) - 1; r++) if (z <= st[r, 0] && z >= st[r + 1, 0]) { float t = Mathf.InverseLerp(st[r, 0], st[r + 1, 0], z); rx = Mathf.Lerp(st[r, 2], st[r + 1, 2], t); sharp = Mathf.Lerp(st[r, 4], st[r + 1, 4], t); }
                    float[] s = At(z);
                    L.v.Add(new Vector3(side * (rx * Mathf.Pow(1f - Mathf.Pow(Mathf.Abs(v), sharp), 1f / sharp) + 0.006f), s[0] + v * s[1], z));
                    L.uv.Add(new Vector2(i / (float)A, j / (float)B));
                }
            for (int i = 0; i < A; i++)
                for (int j = 0; j < B; j++)
                {
                    int a = first + i * (B + 1) + j, b = a + B + 1;
                    Vector3 n = Vector3.Cross(L.v[b] - L.v[a], L.v[a + 1] - L.v[a]);
                    L.tris[sub].AddRange(n.x * side > 0f ? new[] { a, b, a + 1, a + 1, b, b + 1 } : new[] { a, a + 1, b, a + 1, b + 1, b });
                }
        }
        Print(10, 1f, -3.9f, 2.9f, 0.42f, 0.86f);                                          // read from outside: on the right side the nose is to the right
        Print(10, -1f, 2.9f, -3.9f, 0.42f, 0.86f);
        Print(11, 1f, -7.4f, -5.7f, 0.10f, 0.72f);
        Print(11, -1f, -5.7f, -7.4f, 0.10f, 0.72f);

        // cabin windows, cockpit side windows and the doors' seams
        for (int k = 0; k < 7; k++)
            foreach (float s in new[] { -1f, 1f })
                L.Box(AG, new Vector3(s * 0.872f, CY + 0.16f, 3.0f - k * 1.05f), new Vector3(0.03f, 0.36f, 0.42f), Quaternion.identity);
        foreach (float s in new[] { -1f, 1f })
        {
            L.Box(AG, new Vector3(s * 0.80f, CY + 0.44f, 5.0f), new Vector3(0.03f, 0.32f, 0.42f), Quaternion.Euler(0, 0, s * -14f));
            L.Box(AG, new Vector3(s * 0.85f, CY + 0.40f, 4.45f), new Vector3(0.03f, 0.34f, 0.44f), Quaternion.Euler(0, 0, s * -8f));
        }
        foreach (Vector3 c in new[] { new Vector3(-0.875f, CY - 0.05f, -4.45f), new Vector3(0.875f, CY - 0.05f, -4.45f) })
        {
            L.Box(AK, c + new Vector3(0, 0.62f, 0), new Vector3(0.02f, 0.025f, 0.86f), Quaternion.identity);
            L.Box(AK, c + new Vector3(0, -0.62f, 0), new Vector3(0.02f, 0.025f, 0.86f), Quaternion.identity);
            L.Box(AK, c + new Vector3(0, 0, 0.42f), new Vector3(0.02f, 1.26f, 0.025f), Quaternion.identity);
            L.Box(AK, c + new Vector3(0, 0, -0.42f), new Vector3(0.02f, 1.26f, 0.025f), Quaternion.identity);
        }

        // the high wing: straight and thick, black rubber boots on the leading edge outboard of the engines
        const float wy = 2.86f, lead = 1.65f;
        List<Vector3[]> wing = new List<Vector3[]>();
        foreach (float x in new[] { -9.95f, -9.7f, -6f, -3.3f, -0.6f, 0.6f, 3.3f, 6f, 9.7f, 9.95f })
        {
            float chord = Mathf.Abs(x) > 9.6f ? 1.8f : 2.0f;
            wing.Add(Airfoil(new Vector3(x, wy, lead - (2.0f - chord) * 0.2f), Vector3.back, Vector3.up, chord, 0.15f, 22));
        }
        L.Rings(wing, p => p.z > lead - 0.2f && Mathf.Abs(p.x) > 3.7f ? AK : AW, true, true, AW);
        // flaps, ailerons, hinge fairings, landing lights, aerials and probes
        foreach (float s in new[] { -1f, 1f })
        {
            foreach (var g in new[] { (1.1f, 5.6f), (5.7f, 9.3f) })
            {
                L.Box(AK, new Vector3(s * (g.Item1 + g.Item2) / 2f, wy + 0.105f, -0.02f), new Vector3(g.Item2 - g.Item1, 0.006f, 0.022f), Quaternion.identity);
                foreach (float e in new[] { g.Item1, g.Item2 }) L.Box(AK, new Vector3(s * e, wy + 0.06f, -0.18f), new Vector3(0.018f, 0.06f, 0.34f), Quaternion.Euler(-9f, 0f, 0f));
                for (int i = 0; i < 3; i++) L.Box(AW, new Vector3(s * Mathf.Lerp(g.Item1 + 0.4f, g.Item2 - 0.4f, i / 2f), wy - 0.07f, -0.05f), new Vector3(0.05f, 0.14f, 0.55f), Quaternion.identity);
            }
            L.Box(AG, new Vector3(s * 7.4f, wy + 0.01f, lead + 0.005f), new Vector3(0.42f, 0.13f, 0.05f), Quaternion.identity);
            for (int i = 0; i < 4; i++) L.Tube(AK, new Vector3(s * (8.0f + i * 0.45f), wy + 0.02f, -0.34f), new Vector3(s * (8.0f + i * 0.45f), wy + 0.02f, -0.52f), 0.005f, 0.003f, 4);
            L.Tube(AS, new Vector3(s * 0.52f, 1.70f, 5.75f), new Vector3(s * 0.62f, 1.66f, 6.05f), 0.014f, 0.010f, 6);
        }
        L.Box(AW, new Vector3(0f, 3.02f, 2.6f), new Vector3(0.03f, 0.34f, 0.22f), Quaternion.Euler(-18f, 0f, 0f));
        L.Box(AK, new Vector3(0f, 1.0f, -1.8f), new Vector3(0.03f, 0.22f, 0.20f), Quaternion.Euler(18f, 0f, 0f));
        L.Tube(AK, new Vector3(0f, 2.95f, 1.9f), new Vector3(0f, 4.95f, -8.1f), 0.006f, 0.006f, 4);
        L.Box(ANR, new Vector3(-10.0f, wy + 0.02f, lead - 0.4f), new Vector3(0.1f, 0.08f, 0.16f), Quaternion.identity);
        L.Box(ANG, new Vector3(10.0f, wy + 0.02f, lead - 0.4f), new Vector3(0.1f, 0.08f, 0.16f), Quaternion.identity);
        foreach (float s in new[] { -1f, 1f })
        {
            L.Tube(AW, new Vector3(s * 0.82f, 1.32f, 0.25f), new Vector3(s * 3.95f, wy - 0.12f, 0.55f), 0.045f, 0.04f, 8);   // wing strut
            L.Tube(AS, new Vector3(s * 2.2f, 1.95f, 0.38f), new Vector3(s * 2.2f, wy - 0.1f, 0.5f), 0.02f, 0.02f, 6);       // jury strut
        }

        // the tail: a tailplane with boots, and a tall fin swept back with a white mountain on red
        List<Vector3[]> tail = new List<Vector3[]>();
        foreach (float x in new[] { -3.2f, -3.0f, -0.4f, 0.4f, 3.0f, 3.2f })
        {
            float chord = Mathf.Lerp(1.45f, 1.05f, Mathf.Abs(x) / 3.2f);
            tail.Add(Airfoil(new Vector3(x, 2.66f, -7.55f - (1.45f - chord) * 0.5f), Vector3.back, Vector3.up, chord, 0.12f, 18));
        }
        L.Rings(tail, p => p.z > -7.75f - (Mathf.Abs(p.x) * 0.15f) && Mathf.Abs(p.x) > 0.5f ? AK : AW, true, true, AW);
        List<Vector3[]> fin = new List<Vector3[]>();
        foreach (float y in new[] { 2.35f, 2.7f, 3.4f, 4.2f, 4.95f, 5.15f })
        {
            float k = Mathf.InverseLerp(2.35f, 5.15f, y), chord = Mathf.Lerp(2.6f, 1.25f, k);
            fin.Add(Airfoil(new Vector3(0f, y, Mathf.Lerp(-6.35f, -8.35f, k)), Vector3.back, Vector3.right, chord, 0.13f, 18));
        }
        L.Rings(fin, p =>
        {
            float peak = 3.05f + 1.15f * Mathf.Max(0f, 1f - Mathf.Abs(p.z + 7.75f) / 0.85f) + 0.45f * Mathf.Max(0f, 1f - Mathf.Abs(p.z + 8.55f) / 0.55f);
            return p.y < 2.75f ? AW : p.y < peak ? AW : AR;
        }, false, true, AR);
        L.Box(AW, new Vector3(0f, 5.16f, -9.05f), new Vector3(0.06f, 0.06f, 0.18f), Quaternion.identity);     // tail light

        // engine nacelles under the wing
        foreach (float s in new[] { -1f, 1f })
        {
            float[,] nz = { { 3.05f, 0.18f }, { 2.98f, 0.36f }, { 2.75f, 0.44f }, { 1.6f, 0.45f }, { 0.2f, 0.40f }, { -0.9f, 0.28f }, { -1.75f, 0.10f }, { -1.95f, 0.02f } };
            List<Vector3[]> nac = new List<Vector3[]>();
            for (int i = 0; i < nz.GetLength(0); i++)
            {
                Vector3[] r = Section(nz[i, 0], 2.6f, nz[i, 1] * 0.92f, nz[i, 1], 2.3f, 20);
                for (int k = 0; k < r.Length; k++) r[k].x += s * 3.25f;
                nac.Add(r);
            }
            L.Rings(nac, p => p.z > 2.88f ? AK : AW, false, false);
            L.Tube(AK, new Vector3(s * (3.25f + 0.38f), 2.58f, 1.5f), new Vector3(s * (3.25f + 0.55f), 2.55f, 1.0f), 0.1f, 0.12f, 10);   // exhaust stacks
        }

        // fixed gear: main legs from the fuselage, a steerable nose leg
        foreach (float s in new[] { -1f, 1f })
        {
            L.Tube(AS, new Vector3(s * 0.62f, 1.12f, -0.15f), new Vector3(s * 1.58f, 0.44f, -0.2f), 0.06f, 0.05f, 8);
            Wheel(L, new Vector3(s * 1.66f, 0.43f, -0.2f), 0.43f, 0.26f);
        }
        L.Tube(AS, new Vector3(0f, 1.05f, 5.0f), new Vector3(0f, 0.31f, 5.08f), 0.045f, 0.04f, 8);
        Wheel(L, new Vector3(0f, 0.31f, 5.08f), 0.31f, 0.18f);
        L.Box(AK, new Vector3(0f, 2.95f, -1.2f), new Vector3(0.05f, 0.5f, 0.06f), Quaternion.Euler(-20f, 0, 0));    // the radio mast
        return L.Make("Mountain plane");
    }

    static void Wheel(Loft L, Vector3 hub, float r, float w)
    {
        float[,] prof = { { -0.5f, 0.78f }, { -0.42f, 0.93f }, { -0.22f, 1f }, { 0.22f, 1f }, { 0.42f, 0.93f }, { 0.5f, 0.78f } };
        List<Vector3[]> rings = new List<Vector3[]>();
        for (int i = 0; i < prof.GetLength(0); i++)
        {
            Vector3[] ring = new Vector3[20];
            for (int k = 0; k < 20; k++) { float t = k * Mathf.PI * 2f / 20; ring[k] = hub + new Vector3(prof[i, 0] * w, Mathf.Sin(t) * r * prof[i, 1], Mathf.Cos(t) * r * prof[i, 1]); }
            rings.Add(ring);
        }
        L.Rings(rings, p => AU, false, false);
        L.Tube(AS, hub + Vector3.left * w * 0.52f, hub + Vector3.right * w * 0.52f, r * 0.72f, r * 0.72f, 16);
    }

    /// Three blades with yellow tips around a pointed spinner, centred on the hub so it can turn about Z.
    static Mesh Propeller()
    {
        Loft L = new Loft(12);
        List<Vector3[]> cone = new List<Vector3[]>();
        foreach (var s in new[] { (0f, 0.2f), (0.18f, 0.18f), (0.34f, 0.11f), (0.46f, 0.02f) })
        {
            Vector3[] ring = new Vector3[16];
            for (int k = 0; k < 16; k++) { float t = k * Mathf.PI * 2f / 16; ring[k] = new Vector3(Mathf.Cos(t) * s.Item2, Mathf.Sin(t) * s.Item2, s.Item1); }
            cone.Add(ring);
        }
        L.Rings(cone, p => AW, true, false, AK);
        for (int b = 0; b < 3; b++)
        {
            Quaternion q = Quaternion.Euler(0, 0, b * 120f);
            List<Vector3[]> blade = new List<Vector3[]>();                                 // a real twisted blade, round at the root and thin at the tip
            for (int i = 0; i <= 12; i++)
            {
                float u = i / 12f, r = Mathf.Lerp(0.14f, 1.36f, u), chord = Mathf.Lerp(0.10f, 0.25f, Mathf.Clamp01(u * 3f)) * Mathf.Sqrt(Mathf.Clamp01(1.03f - Mathf.Pow(u, 7f))), thick = Mathf.Lerp(0.09f, 0.012f, Mathf.Sqrt(u)), twist = Mathf.Lerp(52f, 14f, Mathf.Sqrt(u));
                Vector3[] ring = new Vector3[14];
                for (int k = 0; k < 14; k++) { float t = k * Mathf.PI * 2f / 14; ring[k] = q * (Quaternion.Euler(0f, twist, 0f) * new Vector3(Mathf.Cos(t) * chord / 2f, 0f, Mathf.Sin(t) * thick / 2f) + new Vector3(0f, r, 0.05f)); }
                blade.Add(ring);
            }
            L.Rings(blade, p => new Vector2(p.x, p.y).magnitude > 1.2f ? AY : AK, false, true, AY);
        }
        return L.Make("Propeller");
    }

    static Mesh Disc(float r)
    {
        Loft L = new Loft(1);
        Vector3[] ring = new Vector3[40];
        for (int k = 0; k < 40; k++) { float t = k * Mathf.PI * 2f / 40; ring[k] = new Vector3(Mathf.Cos(t) * r, Mathf.Sin(t) * r, 0f); }
        L.Cap(ring, 0, Vector3.forward);
        L.Cap(ring, 0, Vector3.back);
        return L.Make("Propeller disc");
    }

    /// Puts the detailed plane over the simple one namche-gen made. The flight service still moves the same object.
    static void DressPlane(GameObject g, int number)
    {
        MeshRenderer old = g.GetComponent<MeshRenderer>();
        if (old != null) old.enabled = false;
        Material[] mats = PlaneMaterials();
        Transform look = new GameObject("Mountain plane").transform;
        look.SetParent(g.transform, false);
        List<Renderer> all = new List<Renderer>();
        Mesh frame = AssetDatabase.LoadAssetAtPath<Mesh>(Gen + "/Prefabs/Air_PlaneBody.asset");
        if (frame == null || number == 0) frame = Airframe();
        GameObject body = new GameObject("Airframe");
        body.transform.SetParent(look, false);
        body.AddComponent<MeshFilter>().sharedMesh = number == 0 ? Save(frame, Gen + "/Prefabs/Air_PlaneBody.asset") : frame;
        MeshRenderer br = body.AddComponent<MeshRenderer>();
        br.sharedMaterials = mats;
        all.Add(br);

        Mesh prop = number == 0 ? Save(Propeller(), Gen + "/Prefabs/Air_Propeller.asset") : AssetDatabase.LoadAssetAtPath<Mesh>(Gen + "/Prefabs/Air_Propeller.asset");
        Mesh disc = number == 0 ? Save(Disc(1.38f), Gen + "/Prefabs/Air_PropDisc.asset") : AssetDatabase.LoadAssetAtPath<Mesh>(Gen + "/Prefabs/Air_PropDisc.asset");
        Material discMat = Paint("M_Air_PropDisc", new Color(0.05f, 0.05f, 0.06f, 0.2f), 0f, 0.3f, false, default, true, true);
        NamcheAirliner a = g.AddComponent<NamcheAirliner>();
        List<Transform> hubs = new List<Transform>();
        List<Renderer> blades = new List<Renderer>(), discs = new List<Renderer>();
        foreach (float s in new[] { -1f, 1f })
        {
            Transform hub = new GameObject(s < 0 ? "Left propeller" : "Right propeller").transform;
            hub.SetParent(look, false);
            hub.localPosition = new Vector3(s * 3.25f, 2.6f, 3.02f);
            GameObject p = new GameObject("Blades");
            p.transform.SetParent(hub, false);
            p.AddComponent<MeshFilter>().sharedMesh = prop;
            MeshRenderer pr = p.AddComponent<MeshRenderer>();
            pr.sharedMaterials = mats;
            GameObject d = new GameObject("Disc");
            d.transform.SetParent(hub, false);
            d.transform.localPosition = new Vector3(0, 0, 0.06f);
            d.AddComponent<MeshFilter>().sharedMesh = disc;
            MeshRenderer dr = d.AddComponent<MeshRenderer>();
            dr.sharedMaterial = discMat;
            dr.shadowCastingMode = ShadowCastingMode.Off;
            dr.enabled = false;
            hubs.Add(hub); blades.Add(pr); discs.Add(dr); all.Add(pr);
        }
        Material beaconMat = Paint("M_Air_Beacon", new Color(0.45f, 0.03f, 0.03f), 0f, 0.9f, true, Color.black);
        Material strobeMat = Paint("M_Air_Strobe", new Color(0.85f, 0.85f, 0.85f), 0f, 0.9f, true, Color.black);
        a.beacon = Lamp(look, "Beacon", new Vector3(0f, 5.22f, -8.25f), beaconMat);
        a.strobes = new Renderer[] { Lamp(look, "Strobe", new Vector3(-10.02f, 2.86f, 1.0f), strobeMat), Lamp(look, "Strobe", new Vector3(10.02f, 2.86f, 1.0f), strobeMat) };
        a.body = look;
        a.props = hubs.ToArray();
        a.blades = blades.ToArray();
        a.discs = discs.ToArray();
        all.Add(a.beacon);
        all.AddRange(a.strobes);
        LODGroup lg = g.GetComponent<LODGroup>();
        if (lg == null) lg = g.AddComponent<LODGroup>();
        lg.SetLODs(new[] { new LOD(0.006f, all.ToArray()) });
        lg.RecalculateBounds();
    }

    static Renderer Lamp(Transform parent, string name, Vector3 at, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        g.transform.localScale = Vector3.one * 0.09f;
        MeshRenderer r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return r;
    }

    // ------------------------------------------------------------------ prayer flags, mani stones and drums
    static Material[] flagMats;

    static Material[] FlagMaterials()
    {
        if (flagMats != null && flagMats.All(m => m != null)) return flagMats;
        Material Flag(string c, Color fallback) { Material m = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Materials/M_X_Flag_" + c + ".mat"); return m != null ? m : Paint("M_Flag_" + c, fallback, 0f, 0.1f, false, default, false, true); }
        // the lungta run blue, white, red, green, yellow: sky, wind, fire, water and earth
        return flagMats = new[]
        {
            UseOr("M_Rope", new Color(0.55f, 0.48f, 0.38f)), UseOr("M_DarkWood", new Color(0.28f, 0.2f, 0.13f)),
            Flag("Blue", new Color(0.12f, 0.31f, 0.69f)), Flag("White", new Color(0.95f, 0.95f, 0.95f)), Flag("Red", new Color(0.78f, 0.15f, 0.17f)),
            Flag("Green", new Color(0.16f, 0.54f, 0.24f)), Flag("Yellow", new Color(0.91f, 0.77f, 0.11f)),
        };
    }

    /// A string of prayer flags between two points, sagging in the middle. poles: 0 none, 1 a wooden pole under the end b only, 2 under both ends.
    static GameObject FlagLine(Transform parent, Vector3 a, Vector3 b, float sag, int poles, int seed)
    {
        Loft L = new Loft(7);
        System.Random rnd = new System.Random(seed);
        Vector3 Along(float t) { return Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t)); }
        float length = Vector3.Distance(a, b);
        int steps = Mathf.Max(4, Mathf.CeilToInt(length / 1.2f));
        for (int i = 0; i < steps; i++) L.Tube(0, Along((float)i / steps), Along((float)(i + 1) / steps), 0.012f, 0.012f, 4, false);
        int count = Mathf.FloorToInt(length / 0.42f) - 1;
        for (int i = 1; i <= count; i++)
        {
            float t = i / (float)(count + 1);
            Vector3 top = Along(t), dir = (Along(t + 0.01f) - Along(t - 0.01f)).normalized;
            Vector3 hang = Quaternion.AngleAxis((float)rnd.NextDouble() * 24f - 12f, dir) * Vector3.down;
            Vector3 w = dir * 0.16f, h = hang * (0.34f + (float)rnd.NextDouble() * 0.04f);
            for (int y = 0; y < 5; y++)                                                      // fine enough to ripple
                for (int x = 0; x < 2; x++)
                {
                    Vector3 P(int px, int py) { return top - w + w * px + h * (py / 5f); }
                    int first = L.v.Count;
                    L.Quad(2 + i % 5, P(x, y), P(x + 1, y), P(x + 1, y + 1), P(x, y + 1));
                    for (int q = 0; q < 4; q++) L.uv[first + q] = new Vector2((x + (q == 1 || q == 2 ? 1 : 0)) / 2f, 1f - (y + (q > 1 ? 1 : 0)) / 5f);
                }
        }
        if (poles > 0)
            foreach (Vector3 p in poles > 1 ? new[] { a, b } : new[] { b })
            {
                float ground = Ground(p);
                L.Tube(1, new Vector3(p.x, ground - 0.4f, p.z), p + Vector3.up * 0.25f, 0.07f, 0.05f, 8);
            }
        Vector3 centre = (a + b) * 0.5f;
        for (int i = 0; i < L.v.Count; i++) L.v[i] -= centre;
        GameObject g = new GameObject("Prayer flags");
        g.transform.SetParent(parent, false);
        g.transform.position = centre;
        g.AddComponent<MeshFilter>().sharedMesh = L.Make("Prayer flags");
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        r.sharedMaterials = FlagMaterials();
        r.shadowCastingMode = ShadowCastingMode.TwoSided;
        LODGroup lg = g.AddComponent<LODGroup>();
        lg.SetLODs(new[] { new LOD(0.012f, new Renderer[] { r }) });
        lg.fadeMode = LODFadeMode.CrossFade;
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return g;
    }

    /// Slate carved with Om Mani Padme Hum, the letters painted white.
    static Material Mani()
    {
        Material m = Paint("M_Mani", Color.white, 0f, 0.22f);
        if (m.GetTexture("_BaseMap") != null || !HasTex("T_ManiCarved_D")) return m;
        m.SetTexture("_BaseMap", Tex("T_ManiCarved_D"));
        m.SetTexture("_BumpMap", Tex("T_ManiCarved_N"));
        m.SetFloat("_BumpScale", 1.6f);
        m.EnableKeyword("_NORMALMAP");
        m.SetTextureScale("_BaseMap", new Vector2(1.9f, 1.9f));
        EditorUtility.SetDirty(m);
        return m;
    }

    /// A pile of mani stones by the trail: a dry-stone base, flat slabs leaned on it and white stones on top.
    static GameObject ManiPile(Transform parent, Vector3 at, float heading, int seed)
    {
        System.Random rnd = new System.Random(seed);
        float R() { return (float)rnd.NextDouble(); }
        Loft L = new Loft(3);
        float len = 1.6f + R() * 1.4f;
        L.Box(0, new Vector3(0, 0.25f, 0), new Vector3(len, 0.9f, 0.9f), Quaternion.identity);
        for (int i = 0; i < 7; i++)
        {
            float x = (i / 6f - 0.5f) * len * 0.9f, s = i % 2 == 0 ? 1f : -1f;
            L.Box(1, new Vector3(x, 0.66f + R() * 0.06f, s * 0.36f), new Vector3(0.38f + R() * 0.15f, 0.30f + R() * 0.08f, 0.07f), Quaternion.Euler(-s * (24f + R() * 10f), R() * 14f - 7f, R() * 10f - 5f));
        }
        for (int i = 0; i < 6; i++)
            L.Box(2, new Vector3((R() - 0.5f) * len * 0.7f, 0.78f + R() * 0.1f, (R() - 0.5f) * 0.4f), Vector3.one * (0.12f + R() * 0.1f), Quaternion.Euler(R() * 90f, R() * 90f, R() * 90f));
        GameObject g = new GameObject("Mani stones");
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, heading, 0));
        g.AddComponent<MeshFilter>().sharedMesh = L.Make("Mani stones");
        g.AddComponent<MeshRenderer>().sharedMaterials = new[] { UseOr("M_StoneWall", new Color(0.45f, 0.43f, 0.4f)), Mani(), UseOr("M_X_Boulder", Color.white) };
        BoxCollider c = g.AddComponent<BoxCollider>();
        c.center = new Vector3(0, 0.45f, 0);
        c.size = new Vector3(len, 1.0f, 1.0f);
        LODGroup lg = g.AddComponent<LODGroup>();
        lg.SetLODs(new[] { new LOD(0.01f, new Renderer[] { g.GetComponent<MeshRenderer>() }) });
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return g;
    }

    static GameObject Props(Transform parent, string name, Vector3 at, float heading, Loft L, Material[] mats, Vector3 box)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, heading, 0));
        g.AddComponent<MeshFilter>().sharedMesh = L.Make(name);
        g.AddComponent<MeshRenderer>().sharedMaterials = mats;
        BoxCollider c = g.AddComponent<BoxCollider>();
        c.center = new Vector3(0, box.y * 0.5f, 0);
        c.size = box;
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return g;
    }

    static bool Clear(Vector3 p, float r) { return !Physics.CheckSphere(p + Vector3.up * (r + 0.4f), r, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore); }

    // ------------------------------------------------------------------ the trails
    static void Trails(Transform root)
    {
        Step("Traditional trails", 0, 1);
        // the trail: worn flagstones over packed earth, and the village alleys get their relief
        Material road = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Materials/M_X_Road.mat"), paving = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Materials/M_X_Paving.mat");
        Texture2D slate = Tex("T_Slate_D"), slateN = Tex("T_Slate_N"), blockN = Tex("T_StoneBlock_N");
        if (road != null && slate != null && !HasTex("T_Flagstone_D"))
        {
            road.SetTexture("_BaseMap", slate);
            road.SetTextureScale("_BaseMap", new Vector2(0.42f, 0.42f));
            road.SetColor("_BaseColor", new Color(0.80f, 0.74f, 0.66f));
            road.SetFloat("_Smoothness", 0.16f);
            if (slateN != null) { road.SetTexture("_BumpMap", slateN); road.SetFloat("_BumpScale", 1.3f); road.EnableKeyword("_NORMALMAP"); }
            EditorUtility.SetDirty(road);
        }
        if (paving != null && blockN != null && !HasTex("T_Flagstone_D")) { paving.SetTexture("_BumpMap", blockN); paving.SetFloat("_BumpScale", 1.1f); paving.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(paving); }

        Transform life = new GameObject("Trail life").transform;
        life.SetParent(root, false);
        XFile x = Extra();
        XFlat strip = x.flatten.Length > 0 ? x.flatten[0] : null;
        GameObject wallPrefab = ExtraPrefab("Bld_ManiWall");
        Physics.SyncTransforms();
        Vector3[][] routes = ExtraRoutes();
        int flags = 0, piles = 0, walls = 0, wild = 0;
        for (int ri = 0; ri < routes.Length; ri++)
        {
            Vector3[] r = routes[ri];
            float run = 0f, nextFlag = 120f + ri * 23 % 80, nextPile = 210f + ri * 41 % 120, nextWall = 480f + ri * 53 % 200;
            for (int i = 1; i < r.Length - 1; i++)
            {
                Vector3 a = r[i - 1], p = r[i];
                run += new Vector2(p.x - a.x, p.z - a.z).magnitude;
                if (strip != null && new Vector2(p.x - strip.x, p.z - strip.z).magnitude < 340f) continue;    // the airstrip has its own dressing
                Vector3 d = r[i + 1] - a;
                d.y = 0f;
                if (d.sqrMagnitude < 0.01f) continue;
                d.Normalize();
                Vector3 side = new Vector3(d.z, 0f, -d.x);
                p = OnLand(p);
                if (run >= nextFlag && flags < 80)
                {
                    nextFlag = run + 210f + (ri * 17 + i * 31) % 90;
                    Vector3 l = OnLand(p - side * 3.6f), rr = OnLand(p + side * 3.6f);
                    if (Mathf.Abs(l.y - rr.y) < 2.2f && Clear(l, 0.35f) && Clear(rr, 0.35f))
                    {
                        float hi = Mathf.Max(l.y, rr.y);
                        FlagLine(life, new Vector3(l.x, hi + 4.4f, l.z), new Vector3(rr.x, hi + 4.1f, rr.z), 0.7f, 2, ri * 1000 + i);
                        flags++;
                    }
                }
                if (run >= nextPile && piles < 60)
                {
                    nextPile = run + 260f + (ri * 29 + i * 13) % 140;
                    float s = (i % 2 == 0 ? 1f : -1f);
                    Vector3 at = OnLand(p + side * s * 3.3f);
                    if (Clear(at, 1.0f)) { ManiPile(life, at - Vector3.up * 0.15f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, ri * 777 + i); piles++; }
                }
                if (i % 4 == 2 && wild < 140)                                                // scanned boulders, roots and fallen branches beside the way
                {
                    int pick = (ri * 7 + i) % 5;
                    float s = (ri + i / 4) % 2 == 0 ? 1f : -1f;
                    Vector3 at = OnLand(p + side * (s * (4.6f + (ri * 13 + i * 5) % 7 * 0.6f)));
                    if (Clear(at, 0.8f) && Set(life, new[] { "namaqualand_boulder_02", "namaqualand_rocks_01", "pine_roots", "namaqualand_boulder_03", "dry_branches_medium_01" }[pick], at - Vector3.up * 0.06f, (ri * 53 + i * 97) % 360, 0.8f + (i * 3 % 5) * 0.12f, 0f, null, false) != null) wild++;
                }
                if (run >= nextWall && walls < 24 && wallPrefab != null)
                {
                    nextWall = run + 650f + (ri * 37 + i * 7) % 300;
                    Vector3 at = OnLand(p + side * 4.2f);                                         // keep the stones on your right as you walk up
                    if (Clear(at, 1.6f))
                    {
                        GameObject w = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab);
                        w.transform.SetParent(life, false);
                        w.transform.SetPositionAndRotation(at - Vector3.up * 0.1f, Quaternion.LookRotation(side));
                        GameObjectUtility.SetStaticEditorFlags(w, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                        walls++;
                    }
                }
            }
        }
        int pot = 0;
        foreach (XSpot tap in ExtraSpots("tap"))                                                 // pots and buckets waiting at the water taps
            for (int i = 0; i < 6; i++) Set(life, new[] { "brass_pot_01", "wooden_bucket_01", "plastic_jerrycan" }[i % 3], tap.At + Quaternion.Euler(0f, 20f + i * 27f, 0f) * Vector3.forward * (1.5f + i % 2 * 0.4f), pot++ * 71f, 1f, 3f);
        Debug.Log("[Namche] trails: " + wild + " scanned rocks and roots; "  + flags + " prayer flag lines, " + piles + " mani stone piles, " + walls + " mani walls.");
    }

    // ------------------------------------------------------------------ the airstrip
    static void AirportLife(Transform root)
    {
        Step("Airstrip life", 0, 1);
        Transform air = root.Find("Airstrip");
        if (air == null) return;
        Transform Find(string n) { foreach (Transform t in air) if (t.name.StartsWith(n)) return t; return null; }
        Transform terminal = Find("Air_Terminal"), tower = Find("Air_Tower"), hangar = Find("Air_Hangar");
        Transform life = new GameObject("Airstrip life").transform;
        life.SetParent(air, false);
        int planes = 0;
        foreach (Transform t in air.Cast<Transform>().ToArray())
            if (t.name.StartsWith("Air_Plane")) DressPlane(t.gameObject, planes++);

        if (HasTex("T_AirSkin_D"))                                                       // the detailed airport replaces the simple buildings
        {
            AirportUltra(air, life);
            Transform a = air.Find("Terminal"), b = air.Find("Control tower"), c = air.Find("Hangar");
            FlagLine(life, b.TransformPoint(3f, 11.3f, 3f), a.TransformPoint(-15.6f, 4.6f, 0f), 2.4f, 0, 11);
            FlagLine(life, a.TransformPoint(15.6f, 5.6f, 0f), c.TransformPoint(-12.4f, 6.6f, 9f), 1.6f, 0, 12);
            FlagLine(life, a.TransformPoint(-15f, 2.75f, 8.3f), a.TransformPoint(15f, 2.75f, 8.3f), 0.5f, 0, 13);
            FlagLine(life, b.TransformPoint(-3f, 11.3f, 3f), b.TransformPoint(-17f, 4.5f, 6f), 1.5f, 1, 14);
            Debug.Log("[Namche] airstrip: " + planes + " detailed planes.");
            return;
        }
        // flags from the tower to the terminal and from the terminal to the hangar, and a run along the verandah
        if (tower != null && terminal != null) FlagLine(life, tower.TransformPoint(1.8f, 11.7f, 1.8f), terminal.TransformPoint(11.6f, 4.3f, -1f), 1.6f, 0, 11);
        if (terminal != null && hangar != null) FlagLine(life, terminal.TransformPoint(-11.6f, 4.3f, -1f), hangar.TransformPoint(9.8f, 7.2f, 0f), 2.2f, 0, 12);
        if (terminal != null)
        {
            FlagLine(life, terminal.TransformPoint(-11.9f, 3.35f, 3.0f), terminal.TransformPoint(11.9f, 3.35f, 3.0f), 0.5f, 0, 13);
            if (tower != null) FlagLine(life, tower.TransformPoint(-1.8f, 11.7f, -1.8f), tower.TransformPoint(-14f, 0f, -9f) + Vector3.up * 5f, 1.2f, 1, 14);

            // porters' loads by the gate: duffel bags of every colour and doko baskets
            Color[] bags = { new Color(0.75f, 0.1f, 0.08f), new Color(0.95f, 0.66f, 0.08f), new Color(0.1f, 0.25f, 0.6f), new Color(0.08f, 0.08f, 0.09f), new Color(0.9f, 0.35f, 0.05f), new Color(0.15f, 0.4f, 0.22f) };
            Material[] bagMats = bags.Select((c, i) => Paint("M_Air_Bag" + i, c, 0f, 0.3f)).Concat(new[] { UseOr("M_Wood", new Color(0.5f, 0.38f, 0.22f)) }).ToArray();
            Loft pile = new Loft(bagMats.Length);
            System.Random rnd = new System.Random(5);
            for (int i = 0; i < 14; i++)
            {
                float x = (i % 7) * 0.72f - 2.2f, z = i / 7 * 0.6f, y = 0.2f + (i % 3 == 0 ? 0.38f : 0f);
                List<Vector3[]> bag = new List<Vector3[]>();
                foreach (float sx in new[] { -0.36f, -0.32f, 0.32f, 0.36f }) { Vector3[] s = Section(0f, 0f, 0.2f, 0.18f, 2.2f, 14); bag.Add(s.Select(p => Quaternion.Euler(0, 90f + (float)rnd.NextDouble() * 20f, 0) * new Vector3(p.x, p.y, sx * (Mathf.Abs(sx) > 0.34f ? 0.9f : 1f)) + new Vector3(x, y, z)).ToArray()); }
                pile.Rings(bag, p => i % 6, true, true, i % 6);
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 c = new Vector3(3.2f + i * 0.75f, 0f, 0.2f);
                pile.Tube(6, c, c + Vector3.up * 0.75f, 0.16f, 0.32f, 14);
            }
            Vector3 gate = terminal.TransformPoint(-4f, 0f, 5.2f);
            Props(life, "Porters' loads", OnLand(gate), terminal.eulerAngles.y, pile, bagMats, new Vector3(6f, 0.9f, 1.4f));
        }
        if (hangar != null)
        {
            // a stand of fuel drums by the hangar, some blue, some rusted
            Material[] drumMats = { UseOr("M_MetalBlue", new Color(0.1f, 0.2f, 0.5f)), UseOr("M_MetalRust", new Color(0.45f, 0.22f, 0.12f)), UseOr("M_Wood", new Color(0.5f, 0.38f, 0.22f)) };
            Loft drums = new Loft(3);
            drums.Box(2, new Vector3(0.9f, 0.05f, 0.6f), new Vector3(3.2f, 0.1f, 2.0f), Quaternion.identity);
            for (int i = 0; i < 9; i++)
            {
                Vector3 c = new Vector3((i % 4) * 0.64f, 0.1f, (i / 4) * 0.64f);
                drums.Tube(i % 3 == 0 ? 1 : 0, c, c + Vector3.up * 0.88f, 0.29f, 0.29f, 16);
                drums.Tube(1, c + Vector3.up * 0.3f, c + Vector3.up * 0.33f, 0.3f, 0.3f, 16);
                drums.Tube(1, c + Vector3.up * 0.6f, c + Vector3.up * 0.63f, 0.3f, 0.3f, 16);
            }
            Props(life, "Fuel drums", OnLand(hangar.TransformPoint(12.5f, 0f, 4f)), hangar.eulerAngles.y, drums, drumMats, new Vector3(3.2f, 1f, 2f));
        }
        Debug.Log("[Namche] airstrip: " + planes + " detailed planes, prayer flags, loads and fuel drums.");
    }

    // ------------------------------------------------------------------ the heritage house from Sketchfab
    const string HeritageFolder = Root + "/Models/Heritage";

    static void SetIfThere(object o, string name, object value)
    {
        System.Reflection.PropertyInfo p = o.GetType().GetProperty(name);
        if (p == null || !p.CanWrite) return;
        try { p.SetValue(o, p.PropertyType.IsEnum ? Enum.ToObject(p.PropertyType, value) : Convert.ChangeType(value, p.PropertyType)); }
        catch (Exception e) { Debug.LogWarning("[Namche] could not set " + name + ": " + e.Message); }
    }

    /// "Traditional House." by Bhuwan Khadka (sketchfab.com/bkhadka2011), CC BY 4.0. Download it from Sketchfab yourself and put its
    /// FBX, OBJ, .blend or glTF (with glTFast installed) in Assets/Namche/Models/Heritage. It is placed in the hamlets, scaled to a real Sherpa house.
    static void Heritage(Transform root)
    {
        if (!AssetDatabase.IsValidFolder(HeritageFolder)) { Debug.Log("[Namche] no heritage house: put the Sketchfab 'Traditional House.' model in " + HeritageFolder + " and build again."); return; }
        string path = AssetDatabase.FindAssets("t:GameObject", new[] { HeritageFolder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p.EndsWith(".prefab") ? 1 : 0).FirstOrDefault();
        if (path == null) { Warn("Models/Heritage has no model Unity can read: export the house as FBX from Blender, or install glTFast for .glb"); return; }
        Step("Heritage houses", 0, 1);
        ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi != null && mi.userData != "namche-heritage1")
        {
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.addCollider = false;
            mi.indexFormat = ModelImporterIndexFormat.UInt32;          // 1.4 million triangles
            SetIfThere(mi, "generateMeshLods", true);                    // Unity 6.2 and later makes lighter copies for the distance
            mi.userData = "namche-heritage1";
            mi.SaveAndReimport();
        }
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(model);
        probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Renderer[] rs = probe.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Object.DestroyImmediate(probe); Warn("the heritage model has nothing to draw"); return; }
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        Object.DestroyImmediate(probe);
        float scale = 11.5f / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));     // a big Sherpa house is about 11 m across
        Vector3 foot = new Vector3(b.center.x, b.min.y, b.center.z);

        Transform all = new GameObject("Heritage houses").transform;
        all.SetParent(root, false);
        Vector3[][] routes = ExtraRoutes();
        float NearRoad(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (Vector3[] r in routes) for (int i = 1; i < r.Length; i++)
                {
                    Vector2 a = new Vector2(r[i - 1].x, r[i - 1].z), c = new Vector2(r[i].x, r[i].z), q = new Vector2(p.x, p.z), ab = c - a;
                    float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.01f));
                    best = Mathf.Min(best, (a + ab * t - q).magnitude);
                }
            return best;
        }
        Vector3 village = new Vector3(-196f, 467f, -190f);
        List<Vector3> hamlets = Sites().Where(s => s.type == "hamlet").Select(s => new Vector3(s.x, s.y, s.z)).OrderBy(p => (p - village).sqrMagnitude).ToList();
        hamlets.Insert(0, village + new Vector3(70f, 0f, 150f));
        float half = Mathf.Max(b.size.x, b.size.z) * scale * 0.5f + 1.5f;
        Physics.SyncTransforms();
        NamcheInstances rocks = Object.FindAnyObjectByType<NamcheInstances>();
        int placed = 0;
        foreach (Vector3 h in hamlets)
        {
            if (placed >= 6) break;
            Vector3 spot = Vector3.zero;
            bool found = false;
            for (float r = 12f; r < 90f && !found; r += 6f)
                for (int k = 0; k < 12 && !found; k++)
                {
                    Vector3 p = h + Quaternion.Euler(0, k * 30f + r * 7f, 0) * Vector3.forward * r;
                    RaycastHit hit;
                    if (!Physics.Raycast(new Vector3(p.x, 3000f, p.z), Vector3.down, out hit, 6000f, NamchePlayer.SolidMask)) continue;
                    if (!(hit.collider is TerrainCollider) || hit.normal.y < 0.94f || NearRoad(hit.point) < half + 2f || (hit.point - village).magnitude < 60f) continue;
                    if (Physics.CheckBox(hit.point + Vector3.up * 4f, new Vector3(half, 3.5f, half), Quaternion.identity, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    spot = hit.point;
                    found = true;
                }
            if (!found) continue;
            // face down the slope, toward the sun and the valley, as the houses do
            Vector3 down = new Vector3(Ground(spot + Vector3.left * 4f) - Ground(spot + Vector3.right * 4f), 0f, Ground(spot + Vector3.back * 4f) - Ground(spot + Vector3.forward * 4f));
            float heading = down.sqrMagnitude > 0.01f ? Mathf.Atan2(-down.x, -down.z) * Mathf.Rad2Deg : 150f;
            float low = float.MaxValue, high = float.MinValue;
            for (int k = 0; k < 9; k++) { float g = Ground(spot + new Vector3((k % 3 - 1) * half, 0f, (k / 3 - 1) * half)); low = Mathf.Min(low, g); high = Mathf.Max(high, g); }
            GameObject house = new GameObject("Sherpa house");
            house.transform.SetParent(all, false);
            house.transform.SetPositionAndRotation(new Vector3(spot.x, high, spot.z), Quaternion.Euler(0f, heading, 0f));
            GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(model);
            m.transform.SetParent(house.transform, false);
            m.transform.localScale = Vector3.one * scale;
            m.transform.localPosition = -foot * scale;
            // a dry-stone plinth under it, down to the lowest ground, as on any house built into a slope
            float wide = b.size.x * scale * 1.02f, deep = b.size.z * scale * 1.02f, tall = high - low + 0.9f;
            Loft plinth = new Loft(1);
            plinth.Box(0, new Vector3(0f, 0.1f - tall * 0.5f, 0f), new Vector3(wide, tall + 0.2f, deep), Quaternion.identity);
            GameObject base_ = new GameObject("Plinth");
            base_.transform.SetParent(house.transform, false);
            base_.transform.localPosition = new Vector3((b.center.x - foot.x) * scale, 0f, (b.center.z - foot.z) * scale);
            base_.AddComponent<MeshFilter>().sharedMesh = plinth.Make("Plinth");
            base_.AddComponent<MeshRenderer>().sharedMaterial = UseOr("M_StoneWall", new Color(0.45f, 0.43f, 0.4f));
            BoxCollider c = house.AddComponent<BoxCollider>();
            c.center = new Vector3(base_.transform.localPosition.x, b.size.y * scale * 0.5f, base_.transform.localPosition.z);
            c.size = new Vector3(wide * 0.94f, b.size.y * scale, deep * 0.94f);
            LODGroup lg = house.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(0.02f, house.GetComponentsInChildren<Renderer>()) });
            lg.fadeMode = LODFadeMode.CrossFade;
            lg.RecalculateBounds();
            GameObjectUtility.SetStaticEditorFlags(house, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            foreach (Transform t in house.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            ClearTrees(spot, half + 3f);
            if (rocks != null) rocks.free.Add(new Vector3(spot.x, spot.z, half + 2f));
            FlagLine(all, house.transform.TransformPoint(new Vector3(0f, b.size.y * scale + 0.6f, 0f)), house.transform.TransformPoint(new Vector3(half + 4f, 0f, half + 2f)) + Vector3.up * 3.5f, 0.8f, 1, 900 + placed);
            Physics.SyncTransforms();
            placed++;
        }
        if (rocks != null) rocks.Rebuild();
        Debug.Log("[Namche] heritage: " + placed + " Sherpa houses from " + path + " (CC BY 4.0, Bhuwan Khadka).");
    }

    // ------------------------------------------------------------------ the sun in the lens
    /// A soft glare round the sun, a faint halo and two pale ghosts across the frame. Hidden by mountains, houses and cloud.
    static void SunGlare(Light sun)
    {
        LensFlareDataSRP data = ScriptableObject.CreateInstance<LensFlareDataSRP>();
        LensFlareDataElementSRP E(SRPLensFlareType type, float at, float size, Color tint, float strength, float falloff)
        {
            LensFlareDataElementSRP e = new LensFlareDataElementSRP();
            e.flareType = type;
            e.position = at;
            e.uniformScale = size;
            e.tint = tint;
            e.localIntensity = strength;
            e.fallOff = falloff;
            e.modulateByLightColor = true;
            e.blendMode = SRPLensFlareBlendMode.Additive;
            return e;
        }
        data.elements = new[]
        {
            E(SRPLensFlareType.Circle, 0f, 3.2f, new Color(1f, 0.86f, 0.62f), 0.55f, 1.4f),
            E(SRPLensFlareType.Ring, 0f, 7.5f, new Color(1f, 0.9f, 0.75f), 0.05f, 0.6f),
            E(SRPLensFlareType.Polygon, 0.55f, 0.5f, new Color(0.55f, 0.75f, 1f), 0.05f, 0.4f),
            E(SRPLensFlareType.Circle, 1.25f, 0.8f, new Color(0.7f, 0.85f, 1f), 0.03f, 0.3f),
        };
        data = Save(data, Gen + "/SunGlare.asset");
        LensFlareComponentSRP f = sun.gameObject.AddComponent<LensFlareComponentSRP>();
        f.lensFlareData = data;
        f.intensity = 1f;
        f.scale = 1f;
        f.attenuationByLightShape = false;
        f.useOcclusion = true;
        f.occlusionRadius = 0.05f;
        f.sampleCount = 16;
    }

    static void ClearTrees(Vector3 at, float r)
    {
        foreach (Terrain ter in Terrain.activeTerrains)
        {
            TerrainData td = ter.terrainData;
            Vector3 o = ter.transform.position, size = td.size;
            if (at.x + r < o.x || at.x - r > o.x + size.x || at.z + r < o.z || at.z - r > o.z + size.z) continue;
            td.treeInstances = td.treeInstances.Where(ti => new Vector2(o.x + ti.position.x * size.x - at.x, o.z + ti.position.z * size.z - at.z).magnitude > r).ToArray();
            EditorUtility.SetDirty(td);
        }
    }
}
