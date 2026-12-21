using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// The airstrip in full detail: a Sherpa-built stone terminal you can walk into, a control tower with a glass cab, an open hangar,
/// worn runway paint, a concrete apron, stone walls, power lines and scanned ground equipment.
public static partial class NamcheSetup
{
    /// A surface with real pictures, tiled by the metre.
    static Material Surf(string name, string set, float tile, float bump = 1f, Color? tint = null, bool own = false)
    {
        Material m = Paint(name, tint ?? Color.white, 0f, 0.2f);
        if (m.GetTexture("_BumpMap") == null && m.GetTexture("_BaseMap") == null) Skin(m, set, tile, bump, own, tint);
        return m;
    }

    static Material Decal(string name, string tex, float smooth = 0.25f)
    {
        Material m = Paint(name, Color.white, 0f, smooth, false, default, true);
        if (m.GetTexture("_BaseMap") == null && HasTex(tex))
        {
            m.SetTexture("_BaseMap", Tex(tex));
            m.renderQueue = (int)RenderQueue.Transparent - 100;
            EditorUtility.SetDirty(m);
        }
        return m;
    }

    /// Collects shapes by material into one mesh, with box colliders for what should stop you.
    class Kit
    {
        public readonly List<Material> mats = new List<Material>();
        readonly List<(Vector3 at, Vector3 size, Quaternion turn)> solid = new List<(Vector3, Vector3, Quaternion)>();
        public readonly Loft L = new Loft(40);

        public int M(Material m) { int i = mats.IndexOf(m); if (i < 0) { i = mats.Count; mats.Add(m); } return i; }
        public void Box(Material m, float x, float y, float z, float w, float h, float d, float turn = 0f, bool hard = false) { Box(m, new Vector3(x, y, z), new Vector3(w, h, d), Quaternion.Euler(0f, turn, 0f), hard); }
        public void Box(Material m, Vector3 at, Vector3 size, Quaternion q, bool hard = false) { L.Box(M(m), at, size, q); if (hard) solid.Add((at, size, q)); }
        public void Tube(Material m, Vector3 a, Vector3 b, float r, int n = 8) { L.Tube(M(m), a, b, r, r, n); }
        public void Tube(Material m, Vector3 a, Vector3 b, float r0, float r1, int n) { L.Tube(M(m), a, b, r0, r1, n); }
        public void Solid(Vector3 at, Vector3 size, Quaternion q) { solid.Add((at, size, q)); }

        /// A flat picture: a, b, c, d are its lower left, lower right, upper right and upper left corner as you read it.
        public void Picture(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int s = L.v.Count, k = M(m);
            L.v.AddRange(new[] { a, b, c, d });
            L.uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            L.tris[k].AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
        }

        /// A sloping sheet with thickness; the picture runs down the slope, as corrugated iron is laid.
        public void Sheet(Material m, Vector3 ridge0, Vector3 ridge1, Vector3 eave1, Vector3 eave0, float thick)
        {
            Vector3 n = Vector3.Cross(eave1 - ridge0, eave0 - ridge0).normalized;
            if (n.y < 0f) n = -n;
            float w = (eave1 - eave0).magnitude, h = ((eave0 + eave1) * 0.5f - (ridge0 + ridge1) * 0.5f).magnitude, r = (ridge1 - ridge0).magnitude, off = (w - r) * 0.5f;
            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 o = side > 0f ? n * thick : Vector3.zero;
                int s = L.v.Count, k = M(m);
                L.v.AddRange(new[] { ridge0 + o, ridge1 + o, eave1 + o, eave0 + o });
                L.uv.AddRange(new[] { new Vector2(off, h), new Vector2(off + r, h), new Vector2(w, 0), new Vector2(0, 0) });
                Vector3 f = Vector3.Cross(eave1 - ridge0, eave0 - ridge0);
                bool flip = Vector3.Dot(f, n * side) < 0f;
                L.tris[k].AddRange(flip ? new[] { s, s + 2, s + 1, s, s + 3, s + 2 } : new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
        }

        public GameObject Build(string name, Transform parent, Vector3 at, float turn, float cull = 0.004f)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
            Mesh m = L.Make(name);
            List<int> used = Enumerable.Range(0, mats.Count).Where(i => L.tris[i].Count > 0).ToList();
            m.subMeshCount = used.Count;
            for (int i = 0; i < used.Count; i++) m.SetTriangles(L.tris[used[i]], i);
            g.AddComponent<MeshFilter>().sharedMesh = Save(m, Gen + "/Rooms/Air_" + name.Replace(' ', '_') + ".asset");
            MeshRenderer r = g.AddComponent<MeshRenderer>();
            r.sharedMaterials = used.Select(i => mats[i]).ToArray();
            foreach (var s in solid)
            {
                GameObject q = new GameObject("Solid");
                q.transform.SetParent(g.transform, false);
                q.transform.localPosition = s.at;
                q.transform.localRotation = s.turn;
                q.AddComponent<BoxCollider>().size = s.size;
            }
            LODGroup lg = g.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(cull, new Renderer[] { r }) });
            lg.RecalculateBounds();
            return g;
        }
    }

    struct Hole
    {
        public float x, w, y0, y1;
        public bool door;
        public Hole(float x, float w, float y0, float y1, bool door = false) { this.x = x; this.w = w; this.y0 = y0; this.y1 = y1; this.door = door; }
    }

    class House { public Material low, high, frame, trim, glass, black; }

    /// A wall with real openings: stone to the sill, plaster above, and in every opening a painted Sherpa window or a door frame.
    /// Runs along +X from its left end, turned by `face`; the outside looks to +Z.
    static void Facade(Kit k, House m, Vector3 left, float face, float len, float h, float sill, params Hole[] holes)
    {
        const float T = 0.36f;
        Quaternion q = Quaternion.Euler(0f, face, 0f);
        Vector3 P(float x, float y, float z) { return left + q * new Vector3(x, y, z); }
        void Piece(float x0, float x1, float y0, float y1)
        {
            if (x1 - x0 < 0.02f || y1 - y0 < 0.02f) return;
            if (y0 < sill - 0.001f && y1 > sill + 0.001f) { Piece(x0, x1, y0, sill); Piece(x0, x1, sill, y1); return; }
            bool stone = y1 <= sill + 0.001f;
            k.Box(stone ? m.low : m.high, P((x0 + x1) / 2f, (y0 + y1) / 2f, 0f), new Vector3(x1 - x0, y1 - y0, stone ? T + 0.06f : T), q, true);
        }
        float at = 0f;
        foreach (Hole o in holes.OrderBy(o => o.x))
        {
            float a = o.x - o.w / 2f, b = o.x + o.w / 2f, f = 0.09f, mid = (o.y0 + o.y1) / 2f, tall = o.y1 - o.y0;
            Piece(at, a, 0f, h);
            Piece(a, b, 0f, o.y0);
            Piece(a, b, o.y1, h);
            at = b;
            foreach (float s in new[] { a + f / 2f, b - f / 2f }) k.Box(m.frame, P(s, mid, 0.05f), new Vector3(f, tall, 0.20f), q);
            k.Box(m.frame, P(o.x, o.y1 - f / 2f, 0.05f), new Vector3(o.w, f, 0.20f), q);
            // the black surround that widens downwards, a lintel of three painted steps and little beam ends
            foreach (float s in new[] { -1f, 1f }) k.Box(m.black, P(o.x + s * (o.w / 2f + 0.10f), mid, T / 2f + 0.012f), new Vector3(0.18f, tall + 0.1f, 0.03f), q * Quaternion.Euler(0f, 0f, s * 2.2f));
            for (int i = 0; i < 3; i++) k.Box(i == 1 ? m.frame : m.trim, P(o.x, o.y1 + 0.06f + i * 0.09f, T / 2f + 0.05f + i * 0.045f), new Vector3(o.w + 0.36f + i * 0.12f, 0.085f, 0.14f + i * 0.09f), q);
            for (float x = a - 0.1f; x <= b + 0.1f; x += 0.22f) k.Box(m.trim, P(x, o.y1 + 0.33f, T / 2f + 0.15f), new Vector3(0.08f, 0.08f, 0.30f), q);
            if (o.door) { k.Box(m.trim, P(o.x, 0.03f, 0.02f), new Vector3(o.w, 0.06f, T + 0.1f), q); continue; }
            k.Box(m.frame, P(o.x, o.y0 + f / 2f, 0.05f), new Vector3(o.w, f, 0.20f), q);
            k.Box(m.low, P(o.x, o.y0 - 0.05f, 0.09f), new Vector3(o.w + 0.24f, 0.10f, T + 0.14f), q);
            int lights = Mathf.Max(1, Mathf.RoundToInt(o.w / 0.62f));
            for (int i = 1; i < lights; i++) k.Box(m.frame, P(a + o.w * i / lights, mid, 0.05f), new Vector3(0.055f, tall, 0.10f), q);
            k.Box(m.frame, P(o.x, o.y0 + tall * 0.68f, 0.05f), new Vector3(o.w, 0.05f, 0.10f), q);
            k.Box(m.glass, P(o.x, mid, 0.03f), new Vector3(o.w - f, tall - f, 0.012f), q);
            k.Solid(P(o.x, mid, 0f), new Vector3(o.w, tall, 0.1f), q);
        }
        Piece(at, len, 0f, h);
    }

    static void AirGable(Kit k, Vector3 c, float w, float d, float eave, float rise, float over, Material tin, Material wood, Material wall, Material gutter)
    {
        float down = rise * (d / 2f + over) / (d / 2f);
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 r0 = c + new Vector3(-w / 2f - over, eave + rise, 0f), r1 = c + new Vector3(w / 2f + over, eave + rise, 0f);
            Vector3 e0 = c + new Vector3(-w / 2f - over, eave + rise - down, s * (d / 2f + over)), e1 = c + new Vector3(w / 2f + over, eave + rise - down, s * (d / 2f + over));
            k.Sheet(tin, r0, r1, e1, e0, 0.03f);
            float tilt = Mathf.Atan2(down, d / 2f + over) * Mathf.Rad2Deg * s, length = (e0 - r0).magnitude;
            for (float x = -w / 2f - over + 0.12f; x <= w / 2f + over; x += 0.9f)                                      // rafters, seen under the eaves
                k.Box(wood, c + new Vector3(x, eave + rise - down / 2f - 0.09f, s * (d / 2f + over) / 2f), new Vector3(0.09f, 0.14f, length - 0.05f), Quaternion.Euler(tilt, 0f, 0f));
            k.Box(wood, (e0 + e1) / 2f + Vector3.down * 0.07f, new Vector3(w + over * 2f, 0.18f, 0.04f), Quaternion.identity);
            k.Tube(gutter, e0 + new Vector3(0f, -0.10f, s * 0.08f), e1 + new Vector3(0f, -0.10f, s * 0.08f), 0.06f, 8);
        }
        k.Box(tin, c + new Vector3(0f, eave + rise + 0.05f, 0f), new Vector3(w + over * 2f, 0.05f, 0.42f), Quaternion.identity);
        foreach (float s in new[] { -1f, 1f })                                                                          // the gable ends, in steps thin enough to follow the slope
            for (int i = 0; i < 16; i++)
            {
                float half = d / 2f * (1f - (i + 1f) / 16f);
                k.Box(wall, c + new Vector3(s * (w / 2f - 0.18f), eave + rise * (i + 0.5f) / 16f, 0f), new Vector3(0.36f, rise / 16f + 0.002f, Mathf.Max(half * 2f, 0.05f)), Quaternion.identity);
            }
    }

    static void AirportUltra(Transform air, Transform life)
    {
        XFile x = Extra();
        if (x.flatten.Length == 0 || !HasTex("T_AirSkin_D")) return;
        Step("Airport buildings", 0, 1);
        XFlat f = x.flatten[0];
        const float W = 15f, L = 500f;
        float along = f.heading, face = f.heading - 90f;                              // buildings look across the apron to the runway
        foreach (Transform t in air.Cast<Transform>().ToArray())
            if (t.name.StartsWith("Air_Terminal") || t.name.StartsWith("Air_Tower") || t.name.StartsWith("Air_Hangar") || t.name.StartsWith("Air_Fence")) Object.DestroyImmediate(t.gameObject);
        Material stone = Surf("M_Air_Stone", "StoneWall", 0.42f, 1.3f), rubble = Surf("M_Air_Rubble", "StoneBlock", 0.36f, 1.4f), plaster = Surf("M_Air_Plaster", "Plaster", 0.4f);
        Material wood = Surf("M_Air_Wood", "Wood", 0.6f), dark = Surf("M_Air_DarkWood", "DarkWood", 0.6f), blue = Surf("M_Air_BlueWood", "BlueWood", 0.6f), red = Surf("M_Air_RedWood", "RedWood", 0.6f);
        Material tin = Surf("M_Air_TinBlue", "MetalBlue", 0.45f, 1.2f), tinRed = Surf("M_Air_TinRed", "MetalRust", 0.45f, 1.2f, new Color(1f, 0.55f, 0.46f)), iron = Surf("M_Air_Iron", HasTex("T_TinNew_D") ? "TinNew" : "MetalRust", 0.45f, 1.2f);
        Material concrete = Surf("M_Air_Concrete", HasTex("T_Apron_D") ? "Apron" : "Plaster", 0.22f, 1f, new Color(2.1f, 2.05f, 1.95f)), black = Surf("M_Air_BlackPlaster", "PlasterBlack", 0.5f);
        Material steel = Paint("M_Air_Metal", new Color(0.56f, 0.57f, 0.60f), 0.9f, 0.62f), yellow = Paint("M_Air_YellowSteel", new Color(0.80f, 0.56f, 0.07f), 0.1f, 0.45f);
        Material glass = Paint("M_Air_Pane", new Color(0.55f, 0.66f, 0.70f, 0.24f), 0f, 0.97f, false, default, true), tint = Paint("M_Air_CabGlass", new Color(0.10f, 0.20f, 0.22f, 0.55f), 0f, 0.97f, false, default, true, true);
        Material paint = Decal("M_Air_RoadPaint", "T_RoadPaint_D"), rubber = Decal("M_Air_TyreMarks", "T_TyreMarks_D"), amber = Decal("M_Air_RoadYellow", "T_RoadPaint_D");
        amber.SetColor("_BaseColor", new Color(1f, 0.70f, 0.05f));
        Material board = Surf("M_Air_Board", "Sign_Board", 1f), gate = Surf("M_Air_GateBoard", "Sign_Gate", 1f), tube = Paint("M_Air_Tube", Color.white, 0f, 0.5f, true, new Color(1f, 0.93f, 0.8f) * 2.2f);
        House sherpa = new House { low = stone, high = plaster, frame = blue, trim = red, glass = glass, black = black };

        // ---------------------------------------------------------------- the runway: real asphalt, worn paint, rubber where the wheels touch
        Transform way = air.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Air_Runway")), pad = air.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Air_Apron"));
        Material runway = Surf("M_Air_Runway", "Asphalt", 1.3f, 1.1f, new Color(0.92f, 0.90f, 0.86f)), apron = Surf("M_Air_ApronFloor", "Apron", 1.25f, 1f, new Color(2.1f, 2.05f, 1.95f));
        Material none = Paint("M_Air_None", new Color(1f, 1f, 1f, 0f), 0f, 0f, false, default, true);
        if (way != null) { MeshRenderer r = way.GetComponent<MeshRenderer>(); r.sharedMaterials = r.sharedMaterials.Select(m => m.name == "M_X_Asphalt" ? runway : m.name == "M_White" ? none : m).ToArray(); }
        if (pad != null) pad.GetComponent<MeshRenderer>().sharedMaterial = apron;
        Kit k = new Kit();
        // paint on the ground, its picture repeating every so many metres, or stretched over the whole mark when metres is 0
        void Mark(Material m, float s0, float s1, float t0, float t1, float metres, float lift = 0.135f)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / 20f)), sub = k.M(m);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(s0, s1, i / (float)n), b = Mathf.Lerp(s0, s1, (i + 1) / (float)n);
                int v = k.L.v.Count;
                foreach (var p in new[] { (a, t0), (b, t0), (b, t1), (a, t1) })
                {
                    k.L.v.Add(FlatAt(f, p.Item1, p.Item2) + Vector3.up * lift);
                    k.L.uv.Add(metres > 0f ? new Vector2(p.Item2 / metres, p.Item1 / metres) : new Vector2((p.Item2 - t0) / (t1 - t0), (p.Item1 - s0) / (s1 - s0)));
                }
                k.L.tris[sub].AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }
        }
        foreach (float t in new[] { -W + 0.6f, W - 0.6f }) Mark(paint, -L / 2f + 5f, L / 2f - 5f, t - 0.25f, t + 0.25f, 4f);
        for (float s = -L / 2f + 62f; s < L / 2f - 62f; s += 24f) Mark(paint, s, s + 13f, -0.28f, 0.28f, 4f);
        foreach (float e in new[] { -1f, 1f }) for (int i = 0; i < 8; i++) { float t = (i < 4 ? -13f : 3.4f) + i % 4 * 2.6f, s = e * (L / 2f - 20f); Mark(paint, s - 12f, s + 12f, t, t + 1.5f, 4f); }
        foreach (float t in new[] { -6.5f, 4.5f }) Mark(paint, -L / 2f + 66f, -L / 2f + 92f, t, t + 2f, 4f);           // the aiming point
        for (int i = 0; i < 5; i++) Mark(rubber, -L / 2f + 38f + i * 13f, -L / 2f + 74f + i * 15f, -4.5f + i % 2 * 0.8f, 4.5f + i % 2 * 0.8f, 0f, 0.142f + i * 0.001f);
        if (HasTex("T_Decal_Num32_D")) Mark(Decal("M_Air_Num32", "T_Decal_Num32_D"), -L / 2f + 38f, -L / 2f + 50f, -4.5f, 4.5f, 0f, 0.137f);
        // taxi line, stands and the edge of the apron in yellow
        Mark(amber, 104f, 246f, W + 14.9f, W + 15.1f, 3f);
        foreach (float s in new[] { 140f, 190f }) { Mark(amber, s - 0.1f, s + 0.1f, W + 5f, W + 26f, 3f); Mark(amber, s - 2.4f, s + 2.4f, W + 9f, W + 9.25f, 3f); }
        foreach (float t in new[] { W + 0.9f, W + 1.4f }) Mark(amber, 100f, 250f, t, t + 0.16f, 3f);
        for (float s = 102f; s < 248f; s += 3f) Mark(amber, s, s + 1.5f, W + 28.6f, W + 28.8f, 3f);
        k.Build("Runway markings", life, Vector3.zero, 0f, 0.0001f).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        GameObject terminal = Terminal(air, f, face, sherpa, tin, wood, dark, steel, iron, rubble, concrete, board, gate, tube);
        Tower(air, f, face, sherpa, tinRed, wood, dark, steel, rubble, concrete, tint, tube);
        GameObject hangar = Hangar(air, f, face, yellow, iron, tin, rubble, concrete, wood, dark, tube);
        Physics.SyncTransforms();

        // ---------------------------------------------------------------- walls of boulders along both sides
        GameObject[] walls = Enumerable.Range(0, 4).Select(i => ExtraPrefab("Bld_Boulders" + i)).Where(p => p != null).ToArray();
        Transform edge = new GameObject("Boundary walls").transform;
        edge.SetParent(air, false);
        int put = 0;
        if (walls.Length > 0)
            for (float s = -L / 2f + 2f; s < L / 2f; s += 4f)
                foreach (float t in new[] { -W - 11f, W + 11f })
                {
                    if (t > 0f && s > L / 2f - 156f) continue;                                                          // the apron is open to the runway
                    GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(walls[put++ % walls.Length]);
                    g.transform.SetParent(edge, false);
                    Quaternion level = Quaternion.Euler(0f, along - 90f + (put % 3 - 1) * 1.2f, 0f);
                    g.transform.SetPositionAndRotation(FlatAt(f, s, t), Quaternion.AngleAxis(-Mathf.Atan(f.grade) * Mathf.Rad2Deg, Quaternion.Euler(0f, along, 0f) * Vector3.right) * level);
                    RoundStones(g, g.GetComponent<MeshFilter>());
                }
        Equipment(life, f, terminal.transform, hangar.transform, face, along);
        PowerLine(life, x);
        Debug.Log("[Namche] airport: terminal, tower, hangar, " + put + " boundary walls, " + life.childCount + " things on the apron.");
    }

    /// Stone, whitewash, painted windows and blue tin. Its platform stands level on the slope, with steps down to the apron.
    static GameObject Terminal(Transform air, XFlat f, float face, House look, Material tin, Material wood, Material dark, Material steel, Material iron, Material rubble, Material concrete, Material board, Material gate, Material tube)
    {
        const float TW = 30f, TD = 9f, TH = 3.5f;
        Kit k = new Kit();
        k.Box(rubble, 0f, -1.35f, 1.4f, TW + 1.6f, 2.9f, TD + 4.4f, 0f, true);                                         // its floor is at 0.1
        k.Box(concrete, 0f, 0.11f, 1.4f, TW + 1.7f, 0.06f, TD + 4.5f);
        Hole Win(float at, float w = 1.7f) { return new Hole(at, w, 1.0f, 2.45f); }
        Facade(k, look, new Vector3(-TW / 2f, 0.14f, TD / 2f), 0f, TW, TH, 0.95f, Win(2.6f), Win(5.6f), new Hole(8.6f, 1.6f, 0f, 2.45f, true), Win(12f, 2.6f), Win(15.6f, 2.6f), Win(19.2f, 2.6f), new Hole(22.4f, 1.6f, 0f, 2.45f, true), Win(25f), Win(27.6f));
        Facade(k, look, new Vector3(TW / 2f, 0.14f, -TD / 2f), 180f, TW, TH, 0.95f, Win(4f), Win(8f), Win(12f), new Hole(17f, 1.4f, 0f, 2.35f, true), Win(21.5f), Win(26f));
        Facade(k, look, new Vector3(-TW / 2f, 0.14f, -TD / 2f), -90f, TD, TH, 0.95f, Win(2.6f, 1.5f), Win(6.4f, 1.5f));
        Facade(k, look, new Vector3(TW / 2f, 0.14f, TD / 2f), 90f, TD, TH, 0.95f, Win(2.6f, 1.5f), Win(6.4f, 1.5f));
        AirGable(k, new Vector3(0f, 0.14f, 0f), TW, TD, TH, 1.9f, 0.9f, tin, wood, look.high, steel);
        // the verandah: painted posts on stone feet and a lean-to roof
        for (int i = 0; i < 9; i++)
        {
            float px = -TW / 2f + 0.3f + i * (TW - 0.6f) / 8f, pz = TD / 2f + 3.1f;
            k.Box(look.low, px, 0.38f, pz, 0.42f, 0.5f, 0.42f, 0f, true);
            k.Box(look.frame, px, 1.62f, pz, 0.17f, 2.0f, 0.17f, 0f, true);
            k.Box(look.trim, px, 2.58f, pz, 0.34f, 0.12f, 0.26f);
            k.Box(look.trim, px, 2.68f, pz, 0.62f, 0.10f, 0.22f);
        }
        k.Box(dark, 0f, 2.82f, TD / 2f + 3.1f, TW, 0.2f, 0.18f);
        k.Sheet(tin, new Vector3(-TW / 2f - 0.6f, 3.46f, TD / 2f - 0.1f), new Vector3(TW / 2f + 0.6f, 3.46f, TD / 2f - 0.1f), new Vector3(TW / 2f + 0.6f, 2.86f, TD / 2f + 3.7f), new Vector3(-TW / 2f - 0.6f, 2.86f, TD / 2f + 3.7f), 0.03f);
        for (float px = -TW / 2f; px <= TW / 2f; px += 0.75f) k.Box(wood, new Vector3(px, 3.06f, TD / 2f + 1.8f), new Vector3(0.08f, 0.12f, 3.7f), Quaternion.Euler(9f, 0f, 0f));
        // the name board on the verandah roof, and the gate sign over the passengers' door; both are read from outside, so their left is at +X
        float bz = TD / 2f + 2.86f;
        k.Box(dark, 0f, 3.98f, bz, 10.3f, 1.46f, 0.08f);
        k.Picture(board, new Vector3(5.05f, 3.33f, bz + 0.05f), new Vector3(-5.05f, 3.33f, bz + 0.05f), new Vector3(-5.05f, 4.63f, bz + 0.05f), new Vector3(5.05f, 4.63f, bz + 0.05f));
        foreach (float px in new[] { -4f, 0f, 4f }) k.Tube(steel, new Vector3(px, 3.1f, TD / 2f + 1.6f), new Vector3(px, 4.5f, bz - 0.04f), 0.03f);
        k.Box(dark, 7.4f, 2.36f, TD / 2f + 3.22f, 2.5f, 0.66f, 0.05f);
        k.Picture(gate, new Vector3(8.6f, 2.06f, TD / 2f + 3.26f), new Vector3(6.2f, 2.06f, TD / 2f + 3.26f), new Vector3(6.2f, 2.66f, TD / 2f + 3.26f), new Vector3(8.6f, 2.66f, TD / 2f + 3.26f));
        foreach (float px in new[] { -6.4f, 7.4f })                                                                      // steps, wide enough for a crowd with bags
            for (int i = 0; i < 9; i++) k.Box(look.low, px, -0.33f - i * 0.17f, TD / 2f + 3.75f + i * 0.31f, 3.2f, 0.7f, 0.33f, 0f, true);
        // inside: a floor, a check-in desk with a scale, notices and strip lights
        k.Box(wood, 0f, 0.15f, 0f, TW - 0.6f, 0.04f, TD - 0.6f);
        k.Box(dark, -3f, 0.68f, -1.6f, 7.5f, 1.05f, 0.7f, 0f, true);
        k.Box(look.frame, -3f, 1.24f, -1.6f, 7.8f, 0.07f, 0.9f);
        k.Box(steel, 2.0f, 0.42f, -1.4f, 0.9f, 0.5f, 0.9f, 0f, true);
        k.Box(iron, 2.0f, 0.70f, -1.4f, 1.0f, 0.05f, 1.0f);
        k.Box(look.high, 10.6f, 1.9f, -0.2f, 0.2f, 3.4f, 7.6f, 0f, true);
        for (int i = 0; i < 6; i++) k.Box(tube, -12.5f + i * 5f, 3.42f, 0.2f, 1.3f, 0.05f, 0.09f);
        // on the roof: solar panels, a dish and a mast
        Material solar = Paint("M_Air_Solar", new Color(0.02f, 0.04f, 0.12f), 0.6f, 0.93f);
        float pitch = Mathf.Atan2(1.9f, TD / 2f) * Mathf.Rad2Deg;
        for (int i = 0; i < 6; i++)
        {
            Vector3 c = new Vector3(-9f + i * 1.75f, 0.14f + TH + 1.9f * (1f - 2.2f / (TD / 2f)) + 0.12f, 2.2f);
            k.Box(solar, c, new Vector3(1.6f, 0.04f, 1.0f), Quaternion.Euler(pitch, 0f, 0f));
            foreach (float e in new[] { -0.8f, 0.8f }) k.Box(steel, c + Vector3.right * e, new Vector3(0.04f, 0.06f, 1.04f), Quaternion.Euler(pitch, 0f, 0f));
        }
        k.Tube(steel, new Vector3(11f, 4.0f, -1.5f), new Vector3(11f, 9.4f, -1.5f), 0.045f);
        for (int i = 0; i < 5; i++) k.Tube(steel, new Vector3(10.5f + i * 0.05f, 7f + i * 0.5f, -1.5f), new Vector3(11.5f - i * 0.05f, 7f + i * 0.5f, -1.5f), 0.014f);
        Quaternion sky = Quaternion.Euler(-40f, 150f, 0f);
        List<Vector3[]> dish = new List<Vector3[]>();
        for (int i = 0; i < 6; i++)
        {
            float r = 0.02f + i / 5f * 0.85f;
            Vector3[] ring = new Vector3[20];
            for (int j = 0; j < 20; j++) { float a = j * Mathf.PI / 10f; ring[j] = new Vector3(8f, 6.0f, -1.2f) + sky * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, r * r * 0.3f); }
            dish.Add(ring);
        }
        int im = k.M(Paint("M_Air_Dish", new Color(0.8f, 0.8f, 0.78f), 0f, 0.4f, false, default, false, true));
        k.L.Rings(dish, p => im);
        k.Tube(steel, new Vector3(8f, 4.4f, -1.2f), new Vector3(8f, 6.0f, -1.2f), 0.04f);
        Vector3 at = FlatAt(f, 182f, 52.8f);
        GameObject g = k.Build("Terminal", air, new Vector3(at.x, FlatAt(f, 194f, 47f).y + 0.12f, at.z), face, 0.002f);
        for (int i = 0; i < 3; i++) Glow(g.transform, new Vector3(-10f + i * 9f, 3.0f, 0.2f), 9f, 2.6f);
        for (int i = 0; i < 2; i++) Glow(g.transform, new Vector3(-8f + i * 15f, 2.5f, TD / 2f + 1.8f), 9f, 2.2f);
        return g;
    }

    /// A square stone tower with a gallery, a cab of glass that leans out against the glare, and a hipped red roof.
    static void Tower(Transform air, XFlat f, float face, House look, Material tinRed, Material wood, Material dark, Material steel, Material rubble, Material concrete, Material tint, Material tube)
    {
        Kit k = new Kit();
        k.Box(rubble, 0f, -0.2f, 0f, 5.6f, 4.0f, 5.6f, 0f, true);
        for (int side = 0; side < 4; side++)
        {
            float s = side * 90f;
            Quaternion q = Quaternion.Euler(0f, s, 0f);
            Facade(k, look, q * new Vector3(-2.1f, 1.8f, 2.1f), s, 4.2f, 6.2f, 0.2f, new Hole(2.1f, 1.1f, 1.0f, 2.2f), new Hole(2.1f, 1.1f, 3.8f, 5.0f));
            k.Box(look.trim, q * new Vector3(0f, 8.05f, 2.35f), new Vector3(5.2f, 0.16f, 0.5f), q);
            for (int i = 0; i < 9; i++) k.Box(dark, q * new Vector3(-2.4f + i * 0.6f, 8.22f, 2.5f), new Vector3(0.12f, 0.14f, 0.95f), q);
            for (int i = 0; i < 9; i++) k.Tube(steel, q * new Vector3(-3.1f + i * 0.775f, 8.4f, 3.1f), q * new Vector3(-3.1f + i * 0.775f, 9.4f, 3.1f), 0.022f, 6);
            foreach (float y in new[] { 8.75f, 9.08f, 9.4f }) k.Tube(steel, q * new Vector3(-3.1f, y, 3.1f), q * new Vector3(3.1f, y, 3.1f), y > 9.3f ? 0.032f : 0.018f, 6);
            for (int i = 0; i <= 4; i++) k.Tube(steel, q * new Vector3(-2f + i, 9.3f, 2.0f), q * new Vector3((-2f + i) * 1.16f, 11.3f, 2.34f), 0.045f, 6);
            int v = k.L.v.Count, m = k.M(tint);
            k.L.v.AddRange(new[] { q * new Vector3(-2f, 9.3f, 2.0f), q * new Vector3(2f, 9.3f, 2.0f), q * new Vector3(2.32f, 11.3f, 2.34f), q * new Vector3(-2.32f, 11.3f, 2.34f) });
            k.L.uv.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
            k.L.tris[m].AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            k.Box(look.frame, q * new Vector3(0f, 8.88f, 2.0f), new Vector3(4.1f, 0.9f, 0.12f), q, true);
            Vector3 top = new Vector3(0f, 12.7f, 0f);
            k.Sheet(tinRed, top + q * Vector3.left * 0.02f, top + q * Vector3.right * 0.02f, q * new Vector3(3f, 11.42f, 3f), q * new Vector3(-3f, 11.42f, 3f), 0.03f);
            k.Box(wood, q * new Vector3(0f, 11.38f, 2.98f), new Vector3(6.0f, 0.16f, 0.05f), q);
        }
        k.Box(concrete, 0f, 8.34f, 0f, 6.4f, 0.14f, 6.4f, 0f, true);
        k.Box(look.high, 0f, 11.36f, 0f, 5.2f, 0.10f, 5.2f);
        k.Box(dark, 0f, 8.95f, 0.9f, 3.0f, 0.9f, 0.7f);
        for (int i = 0; i < 3; i++) { k.Box(dark, -0.9f + i * 0.9f, 9.62f, 0.90f, 0.70f, 0.48f, 0.06f); k.Box(tube, -0.9f + i * 0.9f, 9.62f, 0.86f, 0.60f, 0.38f, 0.02f); }
        k.Tube(steel, new Vector3(0f, 12.6f, 0f), new Vector3(0f, 16.4f, 0f), 0.05f, 0.02f, 8);
        for (int a = 0; a < 3; a++) { Quaternion q = Quaternion.Euler(0f, a * 120f, 0f); k.Tube(steel, q * new Vector3(1.4f, 12.0f, 0f), q * new Vector3(1.4f, 14.2f, 0f), 0.018f, 6); }
        for (int i = 0; i < 22; i++)                                                                                     // outside stairs up the back in two flights
        {
            bool first = i < 11;
            float y = 1.95f + i * 0.29f, px = first ? -2.5f + i * 0.46f : 2.1f - (i - 11) * 0.46f, pz = first ? -2.75f : -3.65f;
            k.Box(steel, new Vector3(px, y, pz), new Vector3(0.46f, 0.05f, 0.86f), Quaternion.identity, true);
            k.Tube(steel, new Vector3(px, y, pz - 0.42f), new Vector3(px, y + 1f, pz - 0.42f), 0.018f, 5);
        }
        GameObject g = k.Build("Control tower", air, FlatAt(f, 112f, 54f) + Vector3.up * 0.1f, face, 0.002f);
        Glow(g.transform, new Vector3(0f, 10.9f, 0f), 7f, 1.6f);
        GameObject spin = new GameObject("Beacon");
        spin.transform.SetParent(g.transform, false);
        spin.transform.localPosition = new Vector3(0f, 12.85f, 0f);
        spin.AddComponent<NamcheBeacon>().bulb = Lamp(spin.transform, "Bulb", Vector3.zero, Paint("M_Air_TowerBeacon", new Color(0.3f, 0.9f, 0.5f), 0f, 0.9f, true, new Color(0.3f, 3f, 1f)));
        spin.transform.localScale = Vector3.one * 2.4f;
    }

    /// Steel frames under tin, with the doors rolled aside.
    static GameObject Hangar(Transform air, XFlat f, float face, Material yellow, Material iron, Material tin, Material rubble, Material concrete, Material wood, Material dark, Material tube)
    {
        const float HW = 24f, HD = 19f, HH = 6.2f;
        Kit k = new Kit();
        k.Box(concrete, 0f, -1.2f, 0f, HW + 1f, 2.6f, HD + 1f, 0f, true);
        for (int i = 0; i < 6; i++)
        {
            float z = -HD / 2f + 0.3f + i * (HD - 0.6f) / 5f;
            foreach (float s in new[] { -1f, 1f })
            {
                k.Box(yellow, s * (HW / 2f - 0.2f), HH / 2f, z, 0.16f, HH, 0.34f, 0f, true);
                Vector3 a = new Vector3(s * (HW / 2f - 0.2f), HH - 0.15f, z), b = new Vector3(0f, HH + 2.6f, z), d = Vector3.down * 0.55f;
                for (int j = 0; j < 8; j++)                                                                              // a lattice rafter
                {
                    Vector3 p0 = Vector3.Lerp(a, b, j / 8f), p1 = Vector3.Lerp(a, b, (j + 1) / 8f);
                    k.Tube(yellow, p0, p1, 0.045f, 6);
                    k.Tube(yellow, p0 + d, p1 + d, 0.045f, 6);
                    k.Tube(yellow, p0 + d, p1, 0.022f, 5);
                    k.Tube(yellow, p0, p0 + d, 0.022f, 5);
                }
            }
        }
        foreach (float s in new[] { -1f, 1f })
        {
            k.Box(rubble, s * HW / 2f, 0.75f, 0f, 0.4f, 1.4f, HD, 0f, true);
            k.Box(iron, new Vector3(s * HW / 2f, HH / 2f + 0.7f, 0f), new Vector3(HD, HH - 1.4f, 0.06f), Quaternion.Euler(0f, 90f, 0f), true);
            k.Sheet(iron, new Vector3(0f, HH + 2.75f, -HD / 2f - 0.4f), new Vector3(0f, HH + 2.75f, HD / 2f + 0.8f), new Vector3(s * (HW / 2f + 0.7f), HH - 0.02f, HD / 2f + 0.8f), new Vector3(s * (HW / 2f + 0.7f), HH - 0.02f, -HD / 2f - 0.4f), 0.03f);
            for (int i = 0; i < 2; i++) k.Box(tin, new Vector3(s * (HW / 2f - 1.9f + i * 0.35f), HH / 2f + 0.05f, HD / 2f + 0.15f + i * 0.14f), new Vector3(3.6f, HH - 0.2f, 0.07f), Quaternion.identity, true);
        }
        k.Box(iron, 0f, HH / 2f + 0.1f, -HD / 2f, HW, HH, 0.06f, 0f, true);
        for (int e = 0; e < 2; e++)
            for (int i = 0; i < 14; i++) { float half = HW / 2f * (1f - (i + 1f) / 14f); k.Box(e == 0 ? iron : tin, 0f, HH + 2.7f * (i + 0.5f) / 14f, e == 0 ? -HD / 2f : HD / 2f, Mathf.Max(half * 2f, 0.1f), 2.7f / 14f + 0.002f, 0.05f); }
        k.Box(yellow, 0f, HH - 0.05f, HD / 2f + 0.3f, HW + 1f, 0.24f, 0.3f);
        k.Box(wood, -HW / 2f + 1.5f, 1.02f, -HD / 2f + 5f, 1.0f, 0.09f, 6f, 0f, true);                                // the workbench
        for (int i = 0; i < 4; i++) k.Box(dark, -HW / 2f + 1.5f, 0.54f, -HD / 2f + 2.3f + i * 1.8f, 0.8f, 0.9f, 0.1f);
        float z1 = HD / 2f + 0.05f;
        k.Picture(Decal("M_Air_LiveryWall", "T_Decal_Livery_D"), new Vector3(6f, HH + 0.3f, z1), new Vector3(-6f, HH + 0.3f, z1), new Vector3(-6f, HH + 1.8f, z1), new Vector3(6f, HH + 1.8f, z1));
        for (int i = 0; i < 3; i++) k.Box(tube, -6f + i * 6f, HH - 0.1f, 0f, 0.5f, 0.12f, 0.5f);
        Vector3 at = FlatAt(f, 232f, 57f);
        GameObject g = k.Build("Hangar", air, new Vector3(at.x, FlatAt(f, 238f, 48f).y + 0.05f, at.z), face, 0.002f);
        for (int i = 0; i < 3; i++) Glow(g.transform, new Vector3(-6f + i * 6f, HH - 0.6f, 0f), 13f, 3f);
        return g;
    }

    /// Everything a working airstrip has lying about. The light things can be pushed, kicked and driven into.
    static void Equipment(Transform life, XFlat f, Transform terminal, Transform hangar, float face, float along)
    {
        const float W = 15f;
        Vector3 T(float px, float pz) { return terminal.TransformPoint(px, 0f, pz); }
        Vector3 H(float px, float pz) { return hangar.TransformPoint(px, 0f, pz); }
        int seed = 0;
        float J() { return Mathf.Repeat(Mathf.Sin(++seed * 12.9898f) * 43758.547f, 1f); }
        for (int i = 0; i < 8; i++) Set(life, "plastic_monobloc_chair_01", T(-13.4f + i * 0.72f, 5.4f), face + 6f * J(), 1f, 3f);
        for (int i = 0; i < 3; i++) Set(life, "painted_wooden_bench", T(0.5f + i * 2.2f, 5.3f), face);
        for (int i = 0; i < 9; i++) Set(life, "vintage_suitcase", T(11.2f + i % 3 * 0.9f, 5.6f + i / 3 * 0.6f), face + 360f * J(), 1f, 8f);
        for (int i = 0; i < 7; i++) Set(life, i % 2 == 0 ? "wicker_basket_01" : "wicker_basket_02", FlatAt(f, 172f + i * 1.1f, W + 25f + J()), 360f * J(), 1.35f, 5f);
        foreach (var p in new[] { (150f, 24f, 30f), (204f, 26f, 210f), (199f, 23f, 80f) }) Set(life, "hand_truck", FlatAt(f, p.Item1, W + p.Item2), p.Item3, 1f, 14f);
        for (int i = 0; i < 14; i++) Set(life, i % 3 == 0 ? "wooden_crate_02" : i % 3 == 1 ? "wooden_crate_01" : "plastic_crate_01", FlatAt(f, 212f + i % 5 * 1.25f, W + 22f + i / 5 * 1.3f), 90f * (i % 4) + 14f * J(), 1f, 24f);
        for (int i = 0; i < 12; i++) Set(life, i % 4 == 0 ? "Barrel_02" : i % 4 == 1 ? "barrel_03" : "Barrel_01", H(10.4f - i % 4 * 0.75f, -8.1f + i / 4 * 0.78f), 360f * J(), 1f, 40f);
        for (int i = 0; i < 8; i++) Set(life, i % 2 == 0 ? "metal_jerrycan" : "metal_jerrycan_green", H(-8.8f + i % 4 * 0.45f, -8.4f + i / 4 * 0.5f), 90f + 20f * J(), 1f, 12f);
        for (int i = 0; i < 5; i++) Set(life, "old_tyre", H(-9.6f + i * 0.95f, 7.2f - J()), 360f * J(), 1f, 12f);
        Set(life, "portable_generator", H(7.6f, -4f), face + 80f, 1f, 60f);
        Set(life, "wooden_ladder", H(-11.2f, 3.4f), face + 90f);
        for (int i = 0; i < 6; i++) Set(life, "cement_bag", H(8.4f + i % 3 * 0.75f, 5.5f + i / 3 * 0.6f), face + 12f * J(), 1f, 25f);
        for (int i = 0; i < 2; i++) Set(life, "flood_lights", FlatAt(f, 124f + i * 118f, W + 28f), face + 180f);
        GameObject lamp = ExtraPrefab("Bld_Lamp");                                                                       // the solar lamps of the villages, not city ones
        for (int i = 0; i < 6 && lamp != null; i++)
        {
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(lamp);
            g.transform.SetParent(life, false);
            g.transform.SetPositionAndRotation(OnLand(FlatAt(f, 104f + i * 28f, W + 31.2f)), Quaternion.Euler(0f, face, 0f));
        }
        for (int i = 0; i < 9; i++) Set(life, "concrete_road_barrier", FlatAt(f, 98f, W + 2f + i * 3.1f), along + 90f + 5f * J());
        for (int i = 0; i < 3; i++) Set(life, "propane_tank", T(-13f + i * 0.7f, -6.4f), 360f * J(), 1f, 18f);
    }

    static void Glow(Transform on, Vector3 at, float range, float power)
    {
        Light l = new GameObject("Lamp").AddComponent<Light>();
        l.transform.SetParent(on, false);
        l.transform.localPosition = at;
        l.type = LightType.Point;
        l.color = new Color(1f, 0.86f, 0.66f);
        l.range = range;
        l.intensity = power;
        l.shadows = LightShadows.None;
    }

    /// Poles and sagging wires along the road from the village to the airstrip.
    static void PowerLine(Transform parent, XFile x)
    {
        XRoute road = x.routes.FirstOrDefault(r => r.name == "airstrip");
        if (road == null) return;
        Material wood = Surf("M_Air_Pole", "DarkWood", 0.5f), wire = Paint("M_Air_Wire", new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.4f), pot = Paint("M_Air_Insulator", new Color(0.34f, 0.18f, 0.12f), 0f, 0.8f), steel = Paint("M_Air_Metal", new Color(0.56f, 0.57f, 0.60f), 0.9f, 0.62f);
        Vector3[] p = Enumerable.Range(0, road.pts.Length / 3).Select(i => new Vector3(road.pts[i * 3], road.pts[i * 3 + 1], road.pts[i * 3 + 2])).ToArray();
        List<(Vector3 foot, Vector3 dir)> poles = new List<(Vector3, Vector3)>();
        for (int i = 1; i < p.Length - 1; i += 2)
        {
            Vector3 d = p[i + 1] - p[i - 1];
            d.y = 0f;
            d.Normalize();
            Vector3 at = OnLand(p[i] + new Vector3(d.z, 0f, -d.x) * -5.2f);
            if (Clear(at, 0.4f)) poles.Add((at, d));
        }
        for (int i = 0; i < poles.Count; i += 8)                                                                        // eight to a mesh, so the far ones can be skipped
        {
            Kit k = new Kit();
            Vector3 o = poles[i].foot;
            Vector3 Arm(int j, int w) { Vector3 d = poles[j].dir; return poles[j].foot - o + Vector3.up * 7.35f + new Vector3(d.z, 0f, -d.x) * ((w - 1) * 0.72f); }
            for (int j = i; j < Mathf.Min(i + 8, poles.Count); j++)
            {
                Vector3 foot = poles[j].foot - o, d = poles[j].dir, side = new Vector3(d.z, 0f, -d.x);
                k.Tube(wood, foot + Vector3.down * 1.2f, foot + Vector3.up * 7.9f, 0.15f, 0.095f, 10);
                k.Box(wood, foot + Vector3.up * 7.15f, new Vector3(1.9f, 0.13f, 0.11f), Quaternion.LookRotation(d));
                foreach (float s in new[] { -1f, 1f }) k.Tube(steel, foot + Vector3.up * 6.5f, foot + Vector3.up * 7.1f + side * (s * 0.62f), 0.018f, 5);
                for (int w = 0; w < 3; w++) k.Tube(pot, Arm(j, w) + Vector3.down * 0.15f, Arm(j, w), 0.05f, 0.035f, 8);
                if (j + 1 >= poles.Count) continue;
                for (int w = 0; w < 3; w++)
                {
                    Vector3 a = Arm(j, w), b = Arm(j + 1, w);
                    float far = Vector3.Distance(a, b);
                    if (far > 110f) continue;
                    Vector3 Hang(float t) { return Vector3.Lerp(a, b, t) + Vector3.down * (far * 0.112f * t * (1f - t)); }
                    for (int n = 0; n < 12; n++) k.L.Tube(k.M(wire), Hang(n / 12f), Hang((n + 1) / 12f), 0.012f, 0.012f, 4, false);
                }
            }
            k.Build("Power line " + i / 8, parent, o, 0f, 0.02f);
        }
        Debug.Log("[Namche] power line: " + poles.Count + " poles");
    }
}
