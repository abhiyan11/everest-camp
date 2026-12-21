using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// What Tools/namche-gen (Rust) made: new clothes and guns, buildings, the airstrip, roads and alleys, room layouts and where they all go.
/// Data~/extra.json + extra.bin hold the meshes in the rooms format; Data~/places.json says where they stand.
public static partial class NamcheSetup
{
    [Serializable] class XPlace { public string item; public float x, y, z, turn; }
    [Serializable] class XFlat { public float x, z, heading, length, width, c0, grade, cross, edge, offsetT; }
    [Serializable] public class XSpot { public string kind; public float x, y, z; public Vector3 At { get { return new Vector3(x, y, z); } } }
    [Serializable] class XRoute { public string name; public float[] pts; }
    [Serializable] class XFile { public XPlace[] places = new XPlace[0]; public XFlat[] flatten = new XFlat[0]; public XSpot[] spots = new XSpot[0]; public XRoute[] routes = new XRoute[0]; }

    /// The roads from the village square out to the hamlets, as points every 30 m or so.
    static Vector3[][] ExtraRoutes()
    {
        return Extra().routes.Where(r => r.pts != null && r.pts.Length >= 6).Select(r => Enumerable.Range(0, r.pts.Length / 3).Select(i => new Vector3(r.pts[i * 3], r.pts[i * 3 + 1], r.pts[i * 3 + 2])).ToArray()).ToArray();
    }

    static readonly Dictionary<string, GameObject> extraMade = new Dictionary<string, GameObject>();
    static XFile extraFile;

    static XFile Extra()
    {
        if (extraFile != null) return extraFile;
        string f = Data("places.json");
        extraFile = File.Exists(f) ? JsonUtility.FromJson<XFile>(File.ReadAllText(f)) : new XFile();
        return extraFile;
    }

    public static XSpot[] ExtraSpots(string kind) { return Extra().spots.Where(s => s.kind == kind).ToArray(); }

    /// Materials for the new things, then every mesh as a prefab. Called from Rooms, before the rooms and the guns need them.
    static void ExtraItems(Dictionary<string, Material> mats)
    {
        extraMade.Clear();
        extraFile = null;
        string file = Data("extra.json");
        if (!File.Exists(file)) { Warn("extra.json is missing: run Tools/namche-gen (cargo run --release) to make the airstrip, roads, new clothes and guns"); return; }
        Step("New buildings, clothes and guns", 0, 1);
        Color C(string hex) { Color c; ColorUtility.TryParseHtmlString(hex, out c); return c; }
        foreach (var kv in new Dictionary<string, string>
        {
            { "Black", "#1d1d21" }, { "Red", "#a8232b" }, { "Olive", "#59613c" }, { "Purple", "#4a2f6b" }, { "White", "#e9e6df" }, { "Maroon", "#5c1820" },
            { "Indigo", "#25305a" }, { "Saffron", "#d98a24" }, { "Green", "#2d6a3c" }, { "Pink", "#c45a8a" },
            { "Blue", "#2457b8" }, { "Yellow", "#e0b021" }, { "Brown", "#5e4128" }, { "YakBlack", "#17140f" },
        }) Plain(mats, "M_X_Cloth_" + kv.Key, C(kv.Value), 0f, 0.12f);
        foreach (var kv in new Dictionary<string, string> { { "Blue", "#1f4fb0" }, { "White", "#f2f2f2" }, { "Red", "#c8252c" }, { "Green", "#2a8a3c" }, { "Yellow", "#e8c51c" } })
        {
            Material m = Plain(mats, "M_X_Flag_" + kv.Key, C(kv.Value), 0f, 0.1f);
            m.doubleSidedGI = true;
            m.SetFloat("_Cull", 0f);                                        // prayer flags are seen from both sides
        }
        Plain(mats, "M_X_RoofBlue", C("#2a55a8"), 0.6f, 0.45f);
        Plain(mats, "M_X_RoofGreen", C("#2f7a46"), 0.6f, 0.45f);
        Plain(mats, "M_X_RoofRed", C("#9c2d24"), 0.6f, 0.45f);
        Plain(mats, "M_X_Paint_Red", C("#c0262d"), 0f, 0.55f);
        Plain(mats, "M_X_Paint_Yellow", C("#e3b81f"), 0f, 0.4f);
        Plain(mats, "M_X_Paint_Orange", C("#f06a1a"), 0f, 0.3f);
        Plain(mats, "M_X_Paint_Green", C("#2f8a52"), 0f, 0.4f);
        Plain(mats, "M_X_Bamboo", C("#b59a5a"), 0f, 0.35f);
        Plain(mats, "M_X_Polymer", C("#24262a"), 0.1f, 0.35f);
        Plain(mats, "M_X_Tan", C("#9c8160"), 0.05f, 0.3f);
        Plain(mats, "M_X_Asphalt", C("#3b3d40"), 0f, 0.18f);
        Plain(mats, "M_X_Road", C("#7d6a52"), 0f, 0.08f);
        Plain(mats, "M_X_Verge", C("#6a6146"), 0f, 0.04f);
        Material Rocky(string n, string tex, Color c, float tile)
        {
            Material m = Plain(mats, n, c, 0f, 0.12f);
            m.SetTexture("_BaseMap", Tex(tex));
            m.SetTextureScale("_BaseMap", Vector2.one * tile);
            return m;
        }
        Rocky("M_X_Boulder", "T_L_rock_D", new Color(1.25f, 1.2f, 1.12f), 0.8f);
        Rocky("M_X_Soil", "T_L_path_D", new Color(0.72f, 0.58f, 0.47f), 1f);
        foreach (var kv in new Dictionary<string, string> { { "M_X_Crop", "#4f7a2c" }, { "M_X_CropDark", "#36591f" } }) { Material m = Plain(mats, kv.Key, C(kv.Value), 0f, 0.2f); m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; }
        Material paving = Plain(mats, "M_X_Paving", Color.white, 0f, 0.15f);
        Material stone = Use("M_StoneBlock");
        if (stone != null && stone.HasProperty("_BaseMap")) { paving.SetTexture("_BaseMap", stone.GetTexture("_BaseMap")); paving.SetColor("_BaseColor", new Color(0.82f, 0.8f, 0.76f)); }
        foreach (string m in new[] { "M_X_Road", "M_X_Verge", "M_X_Paving", "M_X_Asphalt" }) { mats[m].SetFloat("_ReceiveShadows", 1f); mats[m].renderQueue = 2010; }
        UltraMaterials(mats);
        RFile d = JsonUtility.FromJson<RFile>(File.ReadAllText(file));
        byte[] raw = File.ReadAllBytes(Data("extra.bin"));
        Dictionary<string, RItem> items = d.items.ToDictionary(i => i.name);
        for (int i = 0; i < d.items.Length; i++)
        {
            if (i % 20 == 0) Step("New buildings, clothes and guns", i, d.items.Length);
            extraMade[d.items[i].name] = Furnish(d.items[i], raw, mats, items, extraMade);
        }
        Debug.Log("[Namche] " + extraMade.Count + " new items from namche-gen.");
    }

    static GameObject ExtraPrefab(string name) { GameObject g; return extraMade.TryGetValue(name, out g) ? g : null; }

    /// Which bone a stiff piece of clothing rides on.
    static string WearBone(string n)
    {
        if (n.StartsWith("Hat")) return "Head";
        if (n == "Wear_Shawl" || n == "Wear_Doko" || n.StartsWith("Wear_Hoodie") || n == "Wear_Chain") return "Chest";
        return "Hips";
    }

    static bool WomanWear(string[] wear) { return wear.Any(w => w == "Wear_Woman" || w.StartsWith("Wear_Gunyu") || w == "Wear_Bakhu" || w == "Wear_Haku"); }

    /// The airstrip pressed into the land, trees and rocks cleared, then every building, road and alley set down.
    static void ExtraWorld()
    {
        XFile x = Extra();
        if (x.places.Length == 0 || extraMade.Count == 0) return;
        Step("Airstrip, roads and new buildings", 0, 1);
        Terrain[] terrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        foreach (XFlat f in x.flatten) Flatten(terrains, f);
        Transform root = new GameObject("Extra").transform;
        Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        NamcheInstances rocks = UnityEngine.Object.FindAnyObjectByType<NamcheInstances>();
        int n = 0;
        foreach (XPlace p in x.places)
        {
            GameObject prefab = ExtraPrefab(p.item);
            if (prefab == null) { Warn("namche-gen placed an unknown item: " + p.item); continue; }
            string kind = p.item.StartsWith("Road_") ? "Roads" : p.item.StartsWith("Alley_") ? "Alleys" : p.item.StartsWith("Field_") ? "Fields" : p.item.StartsWith("Air_") ? "Airstrip" : "Buildings";
            Transform parent;
            if (!groups.TryGetValue(kind, out parent)) { parent = new GameObject(kind).transform; parent.SetParent(root, false); groups[kind] = parent; }
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(new Vector3(p.x, p.y, p.z), Quaternion.Euler(0f, p.turn, 0f));
            MeshRenderer r = g.GetComponent<MeshRenderer>();
            bool ribbon = kind == "Roads" || kind == "Alleys" || kind == "Fields" || p.item == "Air_Runway" || p.item == "Air_Apron";
            if (ribbon && kind != "Fields") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;      // flat on the ground: casting shadows costs and shows nothing
            else if (!ribbon)
            {
                float size = r.bounds.size.magnitude;                                            // small things fade out sooner than big ones
                LODGroup lg = g.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(Mathf.Clamp(0.9f / Mathf.Max(size, 1f), 0.004f, 0.05f), new Renderer[] { r }) });
                lg.fadeMode = LODFadeMode.CrossFade;
                lg.animateCrossFading = true;
                if (rocks != null) rocks.free.Add(new Vector3(p.x, p.z, Mathf.Min(size * 0.45f, 14f)));
            }
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            if (p.item.StartsWith("Bld_Boulders") || p.item.StartsWith("Bld_Rocks") || p.item.StartsWith("Bld_Darchor")) GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.OccludeeStatic);   // many copies share one mesh
            if (p.item.StartsWith("Air_Plane")) GameObjectUtility.SetStaticEditorFlags(g, 0);    // planes take off
            n++;
        }
        if (rocks != null)
        {
            foreach (XFlat f in x.flatten)
                for (float s = -f.length / 2f; s <= f.length / 2f; s += 20f)
                    for (float t = -f.width / 2f + f.offsetT; t <= f.width / 2f + f.offsetT; t += 20f)
                    {
                        Vector3 at = FlatAt(f, s, t);
                        rocks.free.Add(new Vector3(at.x, at.z, 16f));
                    }
            rocks.Rebuild();
        }
        Scenic(root);
        AirportLife(root);                                                        // the detailed planes, flags, loads and drums
        Trails(root);                                                             // flagstones, prayer flags and mani stones along the roads
        Heritage(root);                                                           // the Sketchfab Sherpa house, when its model is there
        Ambience(root, x);
        Transport(root);
        NamcheGame game = UnityEngine.Object.FindAnyObjectByType<NamcheGame>();
        XSpot air = x.spots.FirstOrDefault(s => s.kind == "airstrip");
        if (game != null && air != null && game.places.All(p => p.name != "Airstrip"))
        {
            XFlat f = x.flatten[0];
            game.places = game.places.Concat(new[] { new NamcheGame.Place { name = "Airstrip", at = air.At + Vector3.up * 0.5f, heading = f.heading - 90f } }).ToArray();
        }
        Debug.Log("[Namche] " + n + " new things placed: airstrip, roads, alleys, lodges, tea houses, shrines.");
    }

    static Vector3 FlatAt(XFlat f, float s, float t)
    {
        float a = f.heading * Mathf.Deg2Rad, dx = Mathf.Sin(a), dz = Mathf.Cos(a);
        return new Vector3(f.x + dx * s + dz * t, f.c0 + f.grade * s + f.cross * t, f.z + dz * s - dx * t);
    }

    /// Lays the land under the airstrip on its plane, blending back into the slope over `edge` metres, and takes away its trees.
    static void Flatten(Terrain[] terrains, XFlat f)
    {
        float a = f.heading * Mathf.Deg2Rad, dx = Mathf.Sin(a), dz = Mathf.Cos(a);
        float hl = f.length / 2f, t0 = -f.width / 2f + f.offsetT, t1 = f.width / 2f + f.offsetT;
        foreach (Terrain ter in terrains)
        {
            TerrainData td = ter.terrainData;
            Vector3 o = ter.transform.position, size = td.size;
            float reach = Mathf.Sqrt(hl * hl + Mathf.Max(t0 * t0, t1 * t1)) + f.edge;
            if (f.x + reach < o.x || f.x - reach > o.x + size.x || f.z + reach < o.z || f.z - reach > o.z + size.z) continue;
            int res = td.heightmapResolution;
            float[,] h = td.GetHeights(0, 0, res, res);
            bool changed = false;
            for (int r = 0; r < res; r++)
                for (int c = 0; c < res; c++)
                {
                    float wx = o.x + c / (float)(res - 1) * size.x - f.x, wz = o.z + r / (float)(res - 1) * size.z - f.z;
                    float s = wx * dx + wz * dz, t = wx * dz - wz * dx;
                    float out_ = Mathf.Max(Mathf.Max(Mathf.Abs(s) - hl, 0f), Mathf.Max(t0 - t, t - t1, 0f));
                    if (out_ >= f.edge) continue;
                    float k = 1f - out_ / f.edge;
                    k = k * k * (3f - 2f * k);
                    float target = f.c0 + f.grade * Mathf.Clamp(s, -hl, hl) + f.cross * Mathf.Clamp(t, t0, t1);
                    h[r, c] = Mathf.Lerp(h[r, c], (target - o.y) / size.y, k);
                    changed = true;
                }
            if (!changed) continue;
            td.SetHeights(0, 0, h);
            int ar = td.alphamapResolution, layers = td.alphamapLayers;
            int grass = Array.FindIndex(td.terrainLayers, l => l.name == "grass"), dry = Array.FindIndex(td.terrainLayers, l => l.name == "drygrass"), worn = Array.FindIndex(td.terrainLayers, l => l.name == "path");
            if (grass >= 0 && dry >= 0)
            {
                float[,,] am = td.GetAlphamaps(0, 0, ar, ar);
                for (int r = 0; r < ar; r++)
                    for (int c = 0; c < ar; c++)
                    {
                        float wx = o.x + (c + 0.5f) / ar * size.x - f.x, wz = o.z + (r + 0.5f) / ar * size.z - f.z, s = wx * dx + wz * dz, t = wx * dz - wz * dx;
                        float gone = Mathf.Max(Mathf.Max(Mathf.Abs(s) - hl, 0f), Mathf.Max(t0 - t, t - t1, 0f)), k = 1f - Mathf.Clamp01((gone - 6f) / (f.edge + 14f));
                        if (k <= 0f) continue;
                        float n = Mathf.PerlinNoise(wx * 0.035f + 90f, wz * 0.035f + 40f), e = worn >= 0 ? Mathf.Clamp01(Mathf.PerlinNoise(wx * 0.11f + 7f, wz * 0.11f + 3f) * 3f - 1.75f) * 0.8f : 0f;
                        for (int l = 0; l < layers; l++) am[r, c, l] *= 1f - k;
                        am[r, c, grass] += k * (1f - e) * n;
                        am[r, c, dry] += k * (1f - e) * (1f - n);
                        if (worn >= 0) am[r, c, worn] += k * e;
                    }
                td.SetAlphamaps(0, 0, am);
            }
            td.treeInstances = td.treeInstances.Where(ti =>
            {
                float wx = o.x + ti.position.x * size.x - f.x, wz = o.z + ti.position.z * size.z - f.z;
                float s = wx * dx + wz * dz, t = wx * dz - wz * dx;
                return Mathf.Abs(s) > hl + 10f || t < t0 - 10f || t > t1 + 10f;
            }).ToArray();
            EditorUtility.SetDirty(td);
        }
    }

    /// Sounds of life: a plane at the strip, monks chanting, the market, dogs at night and yak bells at the pastures.
    /// Local transport: yak, dzo and mule trains on the roads, and a helicopter based on the Namche helipad.
    static void Transport(Transform root)
    {
        Transform t = new GameObject("Transport").transform;
        t.SetParent(root, false);
        GameObject Make(string name, Transform parent)
        {
            GameObject pf = ExtraPrefab(name);
            if (pf == null) { Warn(name + " is missing; run Tools/namche-gen"); return null; }
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            g.transform.SetParent(parent, false);
            foreach (Collider c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            return g;
        }
        Vector3[][] roads = ExtraRoutes();
        string[] kinds = { "Ani_Yak", "Ani_Dzo", "Ani_Mule" };
        int trains = 0;
        for (int i = 0; i < roads.Length && trains < 8; i++)
        {
            if (roads[i].Length < 4) continue;
            string kind = kinds[i % kinds.Length];
            Transform train = new GameObject("Caravan " + kind.Substring(4)).transform;
            train.SetParent(t, false);
            List<Transform> herd = new List<Transform>();
            for (int k = 0; k < 3 + i % 3; k++) { GameObject a = Make(kind, train); if (a != null) herd.Add(a.transform); }
            if (herd.Count == 0) continue;
            train.gameObject.AddComponent<NamcheCaravan>().Setup(roads[i].Select(OnLand).ToArray(), herd.ToArray(), kind == "Ani_Mule" ? 1.3f : 1.0f);
            trains++;
        }
        XSpot[] pads = ExtraSpots("helipad"), strips = ExtraSpots("airstrip");
        GameObject heli = pads.Length > 0 ? Make("Veh_Heli", t) : null;
        if (heli != null)
        {
            GameObject rotor = Make("Veh_HeliRotor", heli.transform), tail = Make("Veh_HeliTail", heli.transform);
            if (rotor != null) rotor.transform.localPosition = new Vector3(0f, 2.32f, 0.2f);
            if (tail != null) tail.transform.localPosition = new Vector3(0.14f, 1.95f, -4.6f);
            Vector3 pad = pads[0].At + Vector3.up * 0.1f, strip = strips.Length > 0 ? strips[0].At : pad + new Vector3(-3000f, 0f, 1500f);
            heli.AddComponent<NamcheHeli>().Setup(rotor != null ? rotor.transform : null, tail != null ? tail.transform : null, pad, strip, new Vector3(5500f, pad.y, 6500f));
        }
        Debug.Log("[Namche] transport: " + trains + " pack trains" + (heli != null ? " and a helicopter" : ""));
    }

    static void Ambience(Transform root, XFile x)
    {
        NamcheAmbience amb = new GameObject("Ambience").AddComponent<NamcheAmbience>();
        amb.transform.SetParent(root, false);
        if (x.flatten.Length > 0)
        {
            XFlat f = x.flatten[0];
            amb.runwayCentre = new Vector3(f.x, f.c0, f.z);
            amb.runwayHeading = f.heading;
            amb.runwayLength = f.length - 40f;
            amb.runwayGrade = f.grade;
            Transform planes = root.Find("Airstrip");
            if (planes != null) amb.plane = planes.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Air_Plane"));
        }
        List<Vector3> chant = new List<Vector3>(), crowd = new List<Vector3>(), bells = new List<Vector3>(), dogs = new List<Vector3>();
        foreach (Site s in Sites())
        {
            Vector3 at = new Vector3(s.x, s.y, s.z);
            if (s.type == "gompa") chant.Add(at);
            if (s.type == "kharka") bells.Add(at);
            if (s.type == "hamlet") dogs.Add(at);
        }
        chant.Add(new Vector3(40f, 552f, -395f));                                  // the monastery
        dogs.Add(new Vector3(-196f, 467f, -190f));
        crowd.Add(new Vector3(-196f, 467f, -190f));
        foreach (XSpot s in x.spots) if (s.kind == "stall") crowd.Add(s.At);
        amb.chant = chant.ToArray();
        amb.crowd = crowd.ToArray();
        amb.bells = bells.ToArray();
        amb.dogs = dogs.ToArray();
        // the valley's own reverb around the village: steps, voices and shots ring off the stone
        AudioReverbZone z = new GameObject("Village reverb").AddComponent<AudioReverbZone>();
        z.transform.SetParent(root, false);
        z.transform.position = new Vector3(-196f, 467f, -190f);
        z.reverbPreset = AudioReverbPreset.Mountains;
        z.minDistance = 350f;
        z.maxDistance = 700f;
    }

    [MenuItem("Namche/Go to/Airstrip")]
    static void G8()
    {
        XSpot s = Extra().spots.FirstOrDefault(p => p.kind == "airstrip_low");
        if (s == null) { Warn("no airstrip yet: run Tools/namche-gen, then build the map"); return; }
        Go(s.x, s.y + 25f, s.z, Extra().flatten[0].heading, 6f);
    }
}
