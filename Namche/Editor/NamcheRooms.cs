using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Opens about 40% of the houses: cuts the painted door out of the wall, hangs a real one, and puts a furnished room inside. Also the shops, the weapons and the targets.
public static partial class NamcheSetup
{
    [Serializable] class RPart { public string mat; public int verts, tris; }
    [Serializable] class RUse { public string kind; public float[] at; public float r; }
    [Serializable] class RLamp { public float[] at; public float power; public int fire; }
    [Serializable] class RSolid { public float[] at, size; public float turn; }
    [Serializable] class RItem { public string name; public int offset; public RPart[] parts; public RUse[] uses; public RLamp[] lamps; public RSolid[] solid; }
    [Serializable] class RDoor { public string type; public float x, z, y, top; }
    [Serializable] class RFile { public RItem[] items; public RDoor[] doors; }

    const float OpenShare = 0.4f;
    static Vector3 V3(float[] a) { return new Vector3(a[0], a[1], a[2]); }

    static Material Plain(Dictionary<string, Material> mats, string name, Color c, float metal, float smooth, float glow = 0f)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.enableInstancing = true;
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", smooth);
        if (glow > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            m.SetColor("_EmissionColor", c * glow);
        }
        return mats[name] = Save(m, Gen + "/Materials/" + name + ".mat");
    }

    static void Rooms(Dictionary<string, Material> mats)
    {
        string file = Data("rooms.json");
        if (!File.Exists(file)) { Warn("the rooms file is missing"); return; }
        Step("Rooms and shops", 0, 1);
        RFile d = JsonUtility.FromJson<RFile>(File.ReadAllText(file));
        byte[] raw = File.ReadAllBytes(Data("rooms.bin"));
        MakeFolder(Gen + "/Rooms");
        Plain(mats, "M_Copper", new Color(0.86f, 0.46f, 0.28f), 1f, 0.68f);
        Plain(mats, "M_GunMetal", new Color(0.20f, 0.21f, 0.23f), 0.9f, 0.62f);
        Plain(mats, "M_Glow", new Color(1f, 0.55f, 0.18f), 0f, 0.2f, 3.2f);
        Plain(mats, "M_Flash", new Color(1f, 0.82f, 0.5f), 0f, 0f, 14f);
        Material cloth = Plain(mats, "M_Room", Color.white, 0f, 0.16f);
        cloth.SetTexture("_BaseMap", Tex("T_Room_D"));
        cloth.SetTexture("_BumpMap", Tex("T_Room_N"));
        cloth.EnableKeyword("_NORMALMAP");
        cloth.SetFloat("_BumpScale", 0.8f);

        Dictionary<string, RItem> items = d.items.ToDictionary(i => i.name);
        Dictionary<string, GameObject> made = new Dictionary<string, GameObject>();
        foreach (RItem i in d.items) made[i.name] = Furnish(i, raw, mats, items, made);
        ExtraItems(mats);
        foreach (var kv in extraMade) if (!made.ContainsKey(kv.Key)) made[kv.Key] = kv.Value;

        // the houses closest to the start are opened first
        NamchePlayer player = UnityEngine.Object.FindAnyObjectByType<NamchePlayer>();
        GameObject village = GameObject.Find("Village");
        if (player == null || village == null) { Warn("no player or village, so no rooms"); return; }
        Physics.SyncTransforms();
        List<Transform> houses = new List<Transform>();
        int total = 0;
        foreach (Transform g in village.transform)
            if (g.name.StartsWith("House_") || g.name == "Lodge")
                foreach (Transform h in g) { total++; if (CanEnter(h, d.doors.First(x => x.type == Type(g.name)))) houses.Add(h); }
        Vector3 start = player.transform.position;
        houses = houses.OrderBy(h => (h.position - start).sqrMagnitude).ToList();
        int wanted = Mathf.RoundToInt(total * OpenShare), opened = 0;
        Transform clothShop = houses.FirstOrDefault(h => h.parent.name.StartsWith("House_C")), armsShop = houses.Where(h => h.parent.name.StartsWith("House_C")).Skip(1).FirstOrDefault();
        NamcheGame game = UnityEngine.Object.FindAnyObjectByType<NamcheGame>();
        foreach (Transform h in houses.Take(wanted).Union(new[] { clothShop, armsShop }).Where(h => h != null))
        {
            string type = Type(h.parent.name), room = h == clothShop ? "Shop_Cloth" : h == armsShop ? "Shop_Arms" : "Home_" + type + (type == "L" ? 0 : opened % 2);
            string other = "Home_" + type + "_V" + (opened % 3);                // three out of five homes get one of the new layouts from namche-gen
            if (room.StartsWith("Home_") && made.ContainsKey(other)) room = other;
            RItem ri;
            items.TryGetValue(room, out ri);
            OpenHouse(h, d.doors.First(x => x.type == type), ri, made, room);
            opened++;
            if (h != clothShop && h != armsShop || game == null) continue;
            Vector3 doorAt = h.TransformPoint(new Vector3(3.72f, 0.5f, 0f)), spot = OpenSpot(h.TransformPoint(new Vector3(8.2f, 0f, 0f)), 0.6f, -9999f, 0.93f);
            NamcheGame.Place p = new NamcheGame.Place { name = h == clothShop ? "Cloth shop" : "Weapon shop", at = spot, heading = Quaternion.LookRotation(Vector3.ProjectOnPlane(doorAt - spot, Vector3.up)).eulerAngles.y };
            game.places = game.places.Concat(new[] { p }).ToArray();
        }
        if (opened < wanted) Warn("only " + opened + " houses could be opened, wanted " + wanted);
        Debug.Log("[Namche] " + opened + " of " + total + " houses can be entered.");
        NamcheInstances rocks = UnityEngine.Object.FindAnyObjectByType<NamcheInstances>();
        if (rocks != null)                                       // no loose rocks or grass on the way to a door
        {
            rocks.free.Clear();
            foreach (NamcheHouse h in village.GetComponentsInChildren<NamcheHouse>(true))
                for (int i = 0; i < 5; i++)
                {
                    Vector3 l = h.leaf.localPosition, p = h.transform.TransformPoint(new Vector3(l.x + 0.7f + i * 0.9f, 0f, l.z + 0.5f));
                    rocks.free.Add(new Vector3(p.x, p.z, h.room.name.StartsWith("Home_B") || h.room.name.StartsWith("Home_L") ? 1.3f : 0.95f));
                }
            rocks.Rebuild();
        }
        Weapons(player, made);
        if (armsShop != null) Targets(OpenSpot(armsShop.TransformPoint(new Vector3(17f, 0f, 0f)), 2.2f), armsShop.eulerAngles.y + 90f, 3, made["Target"]);
        Targets(stuntAt + Quaternion.Euler(0, stuntTurn, 0) * new Vector3(18f, 0f, 24f), stuntTurn + 180f, 5, made["Target"]);
        Physics.SyncTransforms();
    }

    static string Type(string group) { return group == "Lodge" ? "L" : group.Substring(6, 1); }

    static float Land(Vector3 p)
    {
        float y = -9999f;
        foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, 3000f, p.z), Vector3.down, 6000f)) if (h.collider is TerrainCollider) y = Mathf.Max(y, h.point.y);
        return y;
    }

    /// The ground must stay below the floor, and the way to the door must be free.
    static bool CanEnter(Transform h, RDoor d)
    {
        for (int i = -1; i <= 1; i++)
            for (int k = -1; k <= 1; k++)
            {
                Vector3 p = h.TransformPoint(new Vector3(i * (d.x - 0.2f), d.y, k * (d.x + 0.6f)));
                if (Land(p) > p.y - 0.02f) return false;
            }
        Vector3 mid = h.TransformPoint(new Vector3(d.x + 2.4f, d.y, d.z + 0.5f));
        if (Mathf.Abs(Land(mid) - mid.y) > 1.5f) return false;
        foreach (Collider c in Physics.OverlapBox(h.TransformPoint(new Vector3(d.x + 1.3f, d.y + 1.3f, d.z + 0.5f)), new Vector3(0.7f, 0.5f, 0.3f), h.rotation, NamchePlayer.SolidMask))
            if (!c.transform.IsChildOf(h)) return false;
        return true;
    }

    /// Turns one entry of the file into a prefab: mesh, solid boxes, lamps and things to use.
    static GameObject Furnish(RItem it, byte[] raw, Dictionary<string, Material> mats, Dictionary<string, RItem> items, Dictionary<string, GameObject> made)
    {
        int o = it.offset, all = it.parts.Sum(p => p.verts), v = 0;
        Vector3[] at = new Vector3[all], up = new Vector3[all];
        Vector2[] uv = new Vector2[all];
        List<int[]> tris = new List<int[]>();
        Material[] use = new Material[it.parts.Length];
        for (int k = 0; k < it.parts.Length; k++)
        {
            RPart p = it.parts[k];
            float[] f = new float[p.verts * 8];
            Buffer.BlockCopy(raw, o, f, 0, f.Length * 4);
            o += f.Length * 4;
            int[] t = new int[p.tris];
            Buffer.BlockCopy(raw, o, t, 0, t.Length * 4);
            o += t.Length * 4;
            int n = p.verts * 3, u = p.verts * 6;
            for (int i = 0; i < p.verts; i++)
            {
                at[v + i] = new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]);
                up[v + i] = new Vector3(f[n + i * 3], f[n + i * 3 + 1], f[n + i * 3 + 2]);
                uv[v + i] = new Vector2(f[u + i * 2], f[u + i * 2 + 1]);
            }
            if (p.mat.StartsWith("M_X_Flag_")) FlagPrint(at, up, uv, v, p.verts);
            for (int i = 0; i < t.Length; i++) t[i] += v;
            tris.Add(t);
            v += p.verts;
            if (!mats.TryGetValue(p.mat, out use[k])) Warn(it.name + " has an unknown material: " + p.mat);
        }
        Mesh m = new Mesh();
        m.name = it.name;
        m.indexFormat = all > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        m.vertices = at;
        m.normals = up;
        m.uv = uv;
        m.subMeshCount = tris.Count;
        for (int k = 0; k < tris.Count; k++) m.SetTriangles(tris[k], k);
        m.RecalculateBounds();
        m.RecalculateTangents();
        m = Save(m, Gen + "/Rooms/" + it.name + ".asset");
        GameObject g = new GameObject(it.name);
        g.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        r.sharedMaterials = use;
        if (it.name.StartsWith("Home_") || it.name.StartsWith("Shop_")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;      // the house itself already shades it
        foreach (RSolid s in it.solid)
        {
            GameObject q = new GameObject("Solid");
            q.transform.SetParent(g.transform, false);
            q.transform.localPosition = V3(s.at);
            q.transform.localRotation = Quaternion.Euler(0, s.turn, 0);
            q.AddComponent<BoxCollider>().size = V3(s.size);
        }
        foreach (RLamp l in it.lamps)
        {
            GameObject q = new GameObject(l.fire == 1 ? "Fire" : "Lamp");
            q.transform.SetParent(g.transform, false);
            q.transform.localPosition = V3(l.at);
            Light b = q.AddComponent<Light>();
            b.type = LightType.Point;
            b.color = l.fire == 1 ? new Color(1f, 0.55f, 0.25f) : new Color(1f, 0.78f, 0.52f);
            b.intensity = l.power * 1.5f;
            b.range = 4f + l.power * 1.8f;
            b.shadows = LightShadows.None;
        }
        foreach (RUse u in it.uses)
        {
            GameObject q = new GameObject(u.kind);
            q.transform.SetParent(g.transform, false);
            q.transform.localPosition = V3(u.at);
            NamcheUse n = q.AddComponent<NamcheUse>();
            n.kind = u.kind;
            n.reach = u.r;
        }
        GameObject done = PrefabUtility.SaveAsPrefabAsset(g, Gen + "/Rooms/" + it.name + ".prefab");
        UnityEngine.Object.DestroyImmediate(g);
        return done;
    }

    static readonly Dictionary<Mesh, Mesh> cut = new Dictionary<Mesh, Mesh>();

    /// The same house without its painted door.
    static Mesh WithoutDoor(Mesh m, RDoor d)
    {
        Mesh done;
        if (cut.TryGetValue(m, out done) && done != null) return done;
        Vector3[] v = m.vertices;
        Mesh c = UnityEngine.Object.Instantiate(m);
        c.name = m.name + "_Open";
        int gone = 0;
        for (int s = 0; s < m.subMeshCount; s++)
        {
            int[] t = m.GetTriangles(s);
            List<int> keep = new List<int>(t.Length);
            for (int i = 0; i < t.Length; i += 3)
            {
                bool door = true;
                for (int k = 0; k < 3 && door; k++)
                {
                    Vector3 p = v[t[i + k]];
                    door = Mathf.Abs(p.x - d.x) < 0.03f && p.z > d.z - 0.04f && p.z < d.z + 1.04f && p.y > d.y - 0.1f && p.y < d.top + 0.1f;
                }
                if (door) gone++; else { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
            }
            c.SetTriangles(keep, s, false);
        }
        c.bounds = m.bounds;
        if (gone == 0) Warn(m.name + " has no door to cut out");
        return cut[m] = Save(c, Gen + "/Rooms/" + c.name + ".asset");
    }

    static void OpenHouse(Transform h, RDoor d, RItem it, Dictionary<string, GameObject> made, string room)
    {
        foreach (MeshFilter f in h.GetComponentsInChildren<MeshFilter>()) if (!f.name.EndsWith("_LOD2")) f.sharedMesh = WithoutDoor(f.sharedMesh, d);
        foreach (MeshCollider c in h.GetComponentsInChildren<MeshCollider>()) if (!c.sharedMesh.name.EndsWith("_Open")) c.sharedMesh = WithoutDoor(c.sharedMesh, d);
        NamcheHouse n = h.gameObject.AddComponent<NamcheHouse>();
        GameObject leaf = (GameObject)PrefabUtility.InstantiatePrefab(made["Door_" + d.type]);
        leaf.transform.SetParent(h, false);
        leaf.transform.localPosition = new Vector3(d.x, d.y, d.z + 0.01f);
        BoxCollider solid = leaf.AddComponent<BoxCollider>();
        solid.size = new Vector3(0.08f, d.top - d.y, 0.98f);
        solid.center = new Vector3(0f, (d.top - d.y) / 2f, 0.49f);
        n.leaf = leaf.transform;
        n.leafSolid = solid;
        n.half = new Vector3(d.x + 0.2f, 1.8f, d.type == "A" ? 3.9f : d.type == "B" ? 5.6f : d.type == "C" ? 6.1f : 5.9f);
        LODGroup lg = h.GetComponent<LODGroup>();
        if (lg != null)                                          // the door is drawn as long as the hole is there
        {
            LOD[] l = lg.GetLODs();
            for (int i = 0; i < l.Length && i < 2; i++) l[i].renderers = l[i].renderers.Concat(new Renderer[] { leaf.GetComponent<MeshRenderer>() }).ToArray();
            lg.SetLODs(l);
            MeshRenderer stairs = Stairs(h, d, room.StartsWith("Shop_") || d.type == "L");
            if (stairs != null)
            {
                for (int i = 0; i < l.Length && i < 2; i++) l[i].renderers = l[i].renderers.Concat(new Renderer[] { stairs }).ToArray();
                lg.SetLODs(l);
            }
        }
        GameObject use = new GameObject("Door");
        use.transform.SetParent(h, false);
        use.transform.localPosition = new Vector3(d.x, d.y + 1f, d.z + 0.5f);
        NamcheUse nu = use.AddComponent<NamcheUse>();
        nu.house = n;
        nu.reach = 1.5f;
        GameObject r = (GameObject)PrefabUtility.InstantiatePrefab(made[room]);
        r.transform.SetParent(h, false);
        n.room = r;
        n.fires = r.GetComponentsInChildren<Light>(true).Where(l => l.name == "Fire").ToArray();
        foreach (NamcheUse u in r.GetComponentsInChildren<NamcheUse>(true))
        {
            u.house = n;
            if (u.kind != "Wheel") continue;
            GameObject dr = (GameObject)PrefabUtility.InstantiatePrefab(made["Drum"]);
            dr.transform.SetParent(r.transform, false);
            dr.transform.localPosition = u.transform.localPosition + Vector3.up * 0.48f;
            n.drum = dr.transform;
        }
        r.SetActive(false);
        string sign = room == "Shop_Cloth" ? "Sign_C" : room == "Shop_Arms" ? "Sign_G" : d.type == "L" ? "Sign_T" : null;
        if (sign == null) return;
        GameObject b = (GameObject)PrefabUtility.InstantiatePrefab(made[sign]);
        b.transform.SetParent(h, false);
        b.transform.localPosition = new Vector3(d.x + (d.type == "L" ? 0.45f : 0.72f), d.top + (d.type == "L" ? 0.32f : 0.62f), d.z + 0.5f);
    }

    /// The floor lies up to 1.5 m above the ground, so stone stairs lead from the door down to the porch and the land.
    /// Shops and lodges get a broad, easy flight: a landing at the door, low steps, stone side walls and a wide last step bedded into the ground.
    static MeshRenderer Stairs(Transform h, RDoor d, bool grand)
    {
        float tread = grand ? 0.36f : 0.3f, rise = grand ? 0.15f : 0.19f;
        float wide = grand ? 1.15f : d.type == "B" || d.type == "L" ? 1f : 0.72f;       // round the porch post
        float lastX = -1f, lastY = 0f, lowest = 0f;
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> t = new List<int>();
        GameObject g = new GameObject("Stairs");
        g.transform.SetParent(h, false);
        float y = d.y, mid = d.z + 0.5f, from = -1f, top = 0f;
        for (float x = d.x + 0.06f; x < d.x + 6f; x += tread)
        {
            bool land;
            bool near = x < d.x + 0.6f, l1, l2;                   // the sill is as wide as the door; further out the stairs go down until both sides touch the ground
            float side = near ? 0.35f : wide * 0.9f, a = Under(h, x + tread / 2f, d.y, mid + side, out l1), b = Under(h, x + tread / 2f, d.y, mid - side, out l2), s = near ? Mathf.Max(a, b) : Mathf.Min(a, b);
            land = l1 && l2;
            if (y - s > 0.06f)                                    // even a low sill: the door beam leaves no room to step up
            {
                if (from < 0f) { from = x + tread / 2f; top = y; }
                if (!(grand && near)) y = Mathf.Max(y - rise, s);              // the first tread at a shop door is a level landing
                float foot = Mathf.Min(a, b) - 0.35f;
                if (y - s > 0.03f)
                {
                    float w = grand && y - rise <= s + 0.03f ? wide * 1.2f : wide;   // the bottom step flares out
                    Block(v, uv, t, new Vector3(x, foot, mid - w), new Vector3(x + tread + 0.02f, y, mid + w));
                    if (grand) for (int k = -1; k <= 1; k += 2)                 // knee-high side walls that follow the flight down
                            Block(v, uv, t, new Vector3(x, foot, mid + k * (wide + 0.02f) - 0.07f), new Vector3(x + tread + 0.02f, y + 0.32f, mid + k * (wide + 0.02f) + 0.07f));
                    lastX = x + tread + 0.02f; lastY = y; lowest = foot;
                }
                continue;
            }
            if (from >= 0f) { Ramp(g.transform, new Vector3(from, top, mid), new Vector3(x + tread * 0.5f, s, mid), wide, 0.9f); from = -1f; }
            y = s;
            if (land) break;
        }
        if (from >= 0f) Ramp(g.transform, new Vector3(from, top, mid), new Vector3(d.x + 6f, y, mid), wide, 0.9f);
        if (grand && lastX > 0f)                                         // a stone apron at the foot, sunk so its edge meets the land
        {
            bool l1, l2;
            float ground = Mathf.Min(Under(h, lastX + 0.5f, lastY, mid + wide, out l1), Under(h, lastX + 0.5f, lastY, mid - wide, out l2));
            Block(v, uv, t, new Vector3(lastX, Mathf.Min(lowest, ground - 0.3f), mid - wide * 1.45f), new Vector3(lastX + 0.9f, ground + 0.04f, mid + wide * 1.45f));
        }
        if (v.Count == 0) { UnityEngine.Object.DestroyImmediate(g); return null; }
        Mesh m = new Mesh { name = "Stairs" };
        m.SetVertices(v);
        m.SetUVs(0, uv);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateTangents();
        m = Save(m, Gen + "/Rooms/Stairs_" + h.parent.name + "_" + h.GetSiblingIndex() + ".asset");
        g.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = Use("M_StoneBlock");
        return r;
    }

    /// Height of the porch or the land below a point in front of the house, measured in the house's own space.
    static float Under(Transform h, float x, float y, float z, out bool land)
    {
        float best = -99f;
        land = true;
        foreach (RaycastHit k in Physics.RaycastAll(h.TransformPoint(new Vector3(x, y + 0.9f, z)), Vector3.down, 12f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore))
        {
            bool ground = k.collider is TerrainCollider;
            if (!ground && !k.collider.transform.IsChildOf(h)) continue;
            float at = h.InverseTransformPoint(k.point).y;
            if (at > best) { best = at; land = ground; }
        }
        return best < -90f ? y : best;
    }

    static void Ramp(Transform g, Vector3 a, Vector3 b, float wide, float sink)
    {
        b += (b - a).normalized * sink;                          // on into the ground, so that no edge is left to stumble over
        GameObject r = new GameObject("Ramp");                   // walking on a slope is smoother than on single steps
        r.transform.SetParent(g, false);
        Vector3 d = b - a;
        r.transform.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        r.transform.localPosition = (a + b) / 2f;
        BoxCollider c = r.AddComponent<BoxCollider>();
        c.size = new Vector3(wide * 2f, 0.1f, d.magnitude);
        c.center = new Vector3(0f, -0.05f, 0f);
    }

    static void Block(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b)
    {
        const float tile = 1.6f;
        Vector3[] c = { new Vector3(a.x, b.y, a.z), new Vector3(a.x, b.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, a.z), new Vector3(a.x, a.y, a.z), new Vector3(a.x, a.y, b.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, a.y, a.z) };
        int[][] f = { new[] { 0, 1, 2, 3 }, new[] { 3, 2, 6, 7 }, new[] { 2, 1, 5, 6 }, new[] { 0, 3, 7, 4 } };
        for (int i = 0; i < 4; i++)
        {
            int n = v.Count;
            foreach (int k in f[i]) { Vector3 p = c[k]; v.Add(p); uv.Add((i == 0 ? new Vector2(p.z, p.x) : i == 1 ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / tile); }
            t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }
    }

    static void Weapons(NamchePlayer player, Dictionary<string, GameObject> made)
    {
        NamcheArms a = player.gameObject.AddComponent<NamcheArms>();
        List<GameObject> guns = new List<GameObject>();
        foreach (string n in new[] { "pistol", "shotgun", "rifle", "khukuri", "ar", "smg", "sniper", "ak", "rev", "axe", "hasiya", "lathi" })       // in the order of NamcheArms.All
        {
            if (!made.ContainsKey("Gun_" + n)) { Warn("the gun model Gun_" + n + " is missing; run Tools/namche-gen"); guns.Add(new GameObject("Gun_" + n + " (missing)")); continue; }
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(made["Gun_" + n]);
            g.transform.SetParent(player.transform, false);
            g.layer = NamchePlayer.ActorLayer;
            g.SetActive(false);
            guns.Add(g);
        }
        a.models = guns.ToArray();
        a.dust = Dust(Pivot("Shot dust", player.transform, Vector3.zero).gameObject);
        ParticleSystem.MainModule mm = a.dust.main;
        mm.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule em = a.dust.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = 0f;
        a.flash = Pivot("Shot light", player.transform, Vector3.zero).gameObject.AddComponent<Light>();
        a.flash.type = LightType.Point;
        a.flash.color = new Color(1f, 0.75f, 0.4f);
        a.flash.intensity = 6f;
        a.flash.range = 9f;
        a.flash.enabled = false;
        a.flare = Pivot("Shot flame", player.transform, Vector3.zero);
        for (int i = 0; i < 3; i++)                              // three crossed spikes of flame
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(a.flare, false);
            q.transform.localPosition = new Vector3(0, 0, 0.09f);
            q.transform.localRotation = Quaternion.Euler(0, 0, i * 60f);
            q.transform.localScale = new Vector3(0.07f, 0.012f, i == 0 ? 0.3f : 0.14f);
            MeshRenderer r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = Use("M_Flash");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        a.flare.gameObject.SetActive(false);
        a.jacket = Use("M_Climber_Jacket");
        a.jacketFirst = Tex("T_Climber_Jacket_D");
        a.jacketPlain = Tex("T_Jacket_Plain_D");
        a.jacketCamo = Tex("T_Jacket_Camo_D");
        a.menu = UnityEngine.Object.FindAnyObjectByType<NamcheMenu>();
        player.gameObject.AddComponent<NamcheShop>();
    }

    static void Targets(Vector3 at, float turn, int count, GameObject prefab)
    {
        Transform all = new GameObject("Shooting range").transform;
        for (int i = 0; i < count; i++)
        {
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            g.transform.SetParent(all, false);
            g.transform.position = OnLand(at + Quaternion.Euler(0, turn, 0) * new Vector3((i - (count - 1) / 2f) * 1.7f, 0f, i % 2 * 3f));
            g.transform.rotation = Quaternion.Euler(0, turn, 0);
            BoxCollider c = g.AddComponent<BoxCollider>();
            c.center = new Vector3(0, 0.95f, 0);
            c.size = new Vector3(0.9f, 1.8f, 0.08f);
            g.AddComponent<NamcheTarget>();
        }
    }
}
