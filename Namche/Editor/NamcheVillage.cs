using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// The people of the village, and what makes every house a little different: flowers, chillies, washing, solar panels, smoke and other colours.
public static partial class NamcheSetup
{
    class Look { public string[] wear; public Color jacket; public bool bald; public float size = 1f; }

    static Look[] Looks()
    {
        return new[]
        {
            new Look { wear = new[] { "Hat_Topi", "Wear_Tunic" }, jacket = new Color(0.15f, 0.15f, 0.17f) },                            // daura suruwal with a dhaka topi
            new Look { wear = new[] { "Hat_Fur", "Wear_Chuba" }, jacket = new Color(0.52f, 0.43f, 0.30f), size = 1.03f },               // the Sherpa chuba
            new Look { wear = new[] { "Wear_Monk", "Wear_Shawl" }, jacket = new Color(0.40f, 0.06f, 0.07f), bald = true, size = 0.98f },
            new Look { wear = new[] { "Hat_Scarf", "Wear_Woman" }, jacket = new Color(0.42f, 0.12f, 0.28f), size = 0.92f },             // chuba with the striped apron
            new Look { wear = new[] { "Hat_Topi", "Wear_Tunic", "Wear_Doko" }, jacket = new Color(0.16f, 0.27f, 0.42f), size = 0.96f }, // porter
            new Look { wear = new[] { "Hat_Topi", "Wear_Tunic" }, jacket = new Color(0.36f, 0.22f, 0.12f), size = 0.97f },
            // from namche-gen: young people in street clothes (6 to 9)
            new Look { wear = new[] { "Hat_CapRed", "Wear_HoodieBlack", "Wear_Chain" }, jacket = new Color(0.1f, 0.1f, 0.11f), size = 0.98f },
            new Look { wear = new[] { "Hat_BeanieOlive", "Wear_HoodieOlive" }, jacket = new Color(0.33f, 0.36f, 0.22f), size = 0.99f },
            new Look { wear = new[] { "Hat_CapWhite", "Wear_HoodiePurple", "Wear_Chain" }, jacket = new Color(0.27f, 0.17f, 0.4f), size = 0.97f },
            new Look { wear = new[] { "Hat_CapBlack", "Wear_HoodieRed" }, jacket = new Color(0.62f, 0.13f, 0.16f), size = 0.95f },
            // more Nepali dress (10 to 14): daura suruwal with the dhaka topi, gunyu cholo, the Sherpa bakhu
            new Look { wear = new[] { "Hat_Dhaka", "Wear_Daura" }, jacket = new Color(0.12f, 0.12f, 0.14f), size = 1.0f },
            new Look { wear = new[] { "Wear_GunyuRed", "Wear_Shawl" }, jacket = new Color(0.5f, 0.1f, 0.14f), size = 0.92f },
            new Look { wear = new[] { "Hat_Scarf", "Wear_GunyuPink" }, jacket = new Color(0.7f, 0.33f, 0.5f), size = 0.91f },
            new Look { wear = new[] { "Wear_GunyuGreen", "Wear_Shawl" }, jacket = new Color(0.17f, 0.4f, 0.22f), size = 0.93f },
            new Look { wear = new[] { "Hat_Fur", "Wear_Bakhu" }, jacket = new Color(0.55f, 0.15f, 0.12f), size = 0.92f },
            // working people (15, 16): a pilot in a navy uniform, a trekker in a bright shell
            new Look { wear = new[] { "Hat_CapBlack" }, jacket = new Color(0.09f, 0.12f, 0.24f), size = 1.0f },
            new Look { wear = new[] { "Hat_BeanieSaffron" }, jacket = new Color(0.86f, 0.36f, 0.1f), size = 1.02f },
            // everyday Khumbu and more Nepali dress (17 to 22): down jackets, haku patasi, bhadgaule topi
            new Look { wear = new[] { "Hat_BeanieOlive", "Wear_DownRed" }, jacket = new Color(0.6f, 0.12f, 0.12f), size = 1.0f },
            new Look { wear = new[] { "Wear_DownBlue" }, jacket = new Color(0.14f, 0.3f, 0.66f), size = 0.98f },
            new Look { wear = new[] { "Hat_Fur", "Wear_DownYellow" }, jacket = new Color(0.82f, 0.64f, 0.12f), size = 1.01f },
            new Look { wear = new[] { "Hat_CapBlack", "Wear_DownBlack", "Wear_Chain" }, jacket = new Color(0.1f, 0.1f, 0.11f), size = 0.97f },
            new Look { wear = new[] { "Wear_Haku", "Wear_Shawl" }, jacket = new Color(0.1f, 0.08f, 0.09f), size = 0.92f },
            new Look { wear = new[] { "Hat_Bhadgaule", "Wear_Daura" }, jacket = new Color(0.12f, 0.12f, 0.14f), size = 0.99f },
        };
    }

    static Texture2D nepaliLines;
    static int people;

    static void Villagers(Dictionary<string, Material> mats)
    {
        string file = Data("village.json");
        if (!File.Exists(file)) { Warn("the village file is missing"); return; }
        Step("Villagers and house details", 0, 1);
        MakeFolder(Gen + "/Rooms");
        RFile d = JsonUtility.FromJson<RFile>(File.ReadAllText(file));
        byte[] raw = File.ReadAllBytes(Data("village.bin"));
        Dictionary<string, RItem> items = d.items.ToDictionary(i => i.name);
        Dictionary<string, GameObject> made = new Dictionary<string, GameObject>();
        foreach (RItem i in d.items) made[i.name] = Furnish(i, raw, mats, items, made);
        foreach (var kv in extraMade) if (!made.ContainsKey(kv.Key)) made[kv.Key] = kv.Value;
        people = 0;
        nepaliLines = Tex("T_NepaliLines");
        NamchePlayer player = UnityEngine.Object.FindAnyObjectByType<NamchePlayer>();
        GameObject village = GameObject.Find("Village");
        if (player == null || village == null) { Warn("no player or village, so no villagers"); return; }
        Physics.SyncTransforms();
        GameObject[] kinds = Looks().Select(l => Person(l.wear.All(w => made.ContainsKey(w)) ? l : Looks()[0], made)).ToArray();     // a look whose clothes are missing falls back to the first, so the numbers stay
        if (kinds.Any(k => k == null)) { foreach (GameObject k in kinds) if (k != null) UnityEngine.Object.DestroyImmediate(k); Warn("the villagers could not be made"); }
        else
        {
            People(kinds, player.transform.position);
            foreach (GameObject k in kinds) UnityEngine.Object.DestroyImmediate(k);
        }
        HouseDetails(village.transform, player.transform.position, mats, made);
        Physics.SyncTransforms();
        Debug.Log("[Namche] " + people + " villagers.");
    }

    // ------------------------------------------------------------------ people

    static readonly Dictionary<bool, Mesh> peopleMesh = new Dictionary<bool, Mesh>();
    static readonly Dictionary<bool, string[]> peopleMats = new Dictionary<bool, string[]>();

    /// The climber's body without his pack, climbing gear and cap.
    static Mesh PersonMesh(SkinnedMeshRenderer r, bool bald, out string[] names)
    {
        Mesh done;
        if (peopleMesh.TryGetValue(bald, out done) && done != null) { names = peopleMats[bald]; return done; }
        Mesh m = r.sharedMesh, c = UnityEngine.Object.Instantiate(m);
        BoneWeight[] w = m.boneWeights;
        string[] bone = r.bones.Select(b => b == null ? "" : b.name).ToArray();
        List<int[]> keep = new List<int[]>();
        List<string> use = new List<string>();
        for (int s = 0; s < m.subMeshCount; s++)
        {
            string n = r.sharedMaterials[s] == null ? "" : r.sharedMaterials[s].name.Split('.')[0];
            if (n.EndsWith("Pack") || bald && n.EndsWith("Hair")) continue;
            int[] t = m.GetTriangles(s);
            List<int> k = new List<int>(t.Length);
            for (int i = 0; i < t.Length; i += 3)
            {
                string b = bone[w[t[i]].boneIndex0];                  // the strongest bone comes first
                if (n.EndsWith("Gear") && !(b.StartsWith("Foot") || b.StartsWith("Toe") || b.StartsWith("Shin"))) continue;
                if (n.EndsWith("Clothing") && b == "Head") continue;
                k.Add(t[i]); k.Add(t[i + 1]); k.Add(t[i + 2]);
            }
            if (k.Count == 0) continue;
            keep.Add(k.ToArray());
            use.Add(n);
        }
        c.name = bald ? "Villager_Bald" : "Villager";
        c.subMeshCount = keep.Count;
        for (int s = 0; s < keep.Count; s++) c.SetTriangles(keep[s], s, false);
        c.bounds = m.bounds;
        c = Save(c, Gen + "/Rooms/" + c.name + ".asset");
        peopleMesh[bald] = c;
        names = peopleMats[bald] = use.ToArray();
        return c;
    }

    static GameObject Person(Look look, Dictionary<string, GameObject> made)
    {
        GameObject model = Bring("SK_Climber", true);
        if (model == null) return null;
        Face(model, Find(model, "ToeL"), Find(model, "FootL"));
        GameObject man = new GameObject("Villager"), b = new GameObject("Body");
        b.transform.SetParent(man.transform, false);
        model.transform.SetParent(b.transform, true);
        SkinnedMeshRenderer body = null;
        foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (r.name == "Climber_LOD2") body = r; else UnityEngine.Object.DestroyImmediate(r.gameObject);
        if (body == null) { Warn("the climber has no third detail level for the villagers"); UnityEngine.Object.DestroyImmediate(man); return null; }
        string[] names;
        Mesh mesh = PersonMesh(body, look.bald, out names);
        string id = ColorUtility.ToHtmlStringRGB(look.jacket);
        Material jacket = new Material(Use("M_Climber_Jacket"));
        jacket.SetTexture("_BaseMap", Tex("T_Jacket_Plain_D"));
        jacket.SetColor("_BaseColor", look.jacket);
        jacket = Save(jacket, Gen + "/Materials/M_Villager_" + id + "_" + string.Join("", look.wear) + ".mat");
        body.sharedMesh = mesh;
        body.sharedMaterials = names.Select(n => n.EndsWith("Jacket") ? jacket : Use(n)).ToArray();
        body.quality = SkinQuality.Bone2;
        body.skinnedMotionVectors = false;
        Bounds box = body.localBounds;
        box.Expand(1f);
        body.localBounds = box;
        List<Renderer> shown = new List<Renderer> { body };
        foreach (string n in look.wear)                                // stiff pieces that follow one bone each
        {
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(made[n]);
            g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            g.transform.SetParent(Find(model, WearBone(n)), true);
            g.name = n;
            shown.Add(g.GetComponent<MeshRenderer>());
        }
        NamcheBody nb = b.AddComponent<NamcheBody>();
        nb.extra = true;
        man.transform.localScale = Vector3.one * look.size;
        CapsuleCollider c = man.AddComponent<CapsuleCollider>();
        c.center = new Vector3(0, 0.9f, 0);
        c.height = 1.8f;
        c.radius = 0.27f;
        SetLayer(man, NamchePlayer.ActorLayer);
        NamcheVillager v = man.AddComponent<NamcheVillager>();
        v.body = nb;
        v.shown = shown.ToArray();
        v.script = nepaliLines;
        v.woman = WomanWear(look.wear);
        GameObject use = new GameObject("Talk");
        use.transform.SetParent(man.transform, false);
        use.transform.localPosition = Vector3.up;
        NamcheUse u = use.AddComponent<NamcheUse>();
        u.kind = "Talk";
        u.reach = 1.6f;
        return man;
    }

    static NamcheVillager Put(GameObject kind, Vector3 at, float turn, int[] lines, Transform parent)
    {
        GameObject g = UnityEngine.Object.Instantiate(kind);
        g.name = "Villager " + ++people;
        g.transform.SetParent(parent, true);
        g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, turn, 0));
        NamcheVillager v = g.GetComponent<NamcheVillager>();
        v.lines = lines;
        return v;
    }

    static void People(GameObject[] kinds, Vector3 start)
    {
        Transform all = new GameObject("Villagers").transform;
        UnityEngine.Random.State was = UnityEngine.Random.state;
        UnityEngine.Random.InitState(11);

        // shopkeepers and people at home: they live inside the room, so they only exist while it is open
        int keepers = 0, homes = 0;
        foreach (NamcheHouse h in UnityEngine.Object.FindObjectsByType<NamcheHouse>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(x => (x.transform.position - start).sqrMagnitude))
        {
            if (h.room == null) continue;
            string n = h.room.name;
            float floor = n.StartsWith("Home_A") ? 0.47f : n.StartsWith("Home_L") ? 0.59f : 0.49f;
            if (n == "Shop_Cloth" || n == "Shop_Arms" || n.StartsWith("Home_L"))
            {
                Vector3 at = n == "Shop_Cloth" ? new Vector3(-2.45f, floor, 0f) : n == "Shop_Arms" ? new Vector3(-2.45f, floor, 0f) : new Vector3(-2.35f, floor, -1.2f);
                NamcheVillager v = Put(kinds[n == "Shop_Cloth" ? 3 : n == "Shop_Arms" ? 0 : 1], h.transform.TransformPoint(at), h.transform.eulerAngles.y + 90f, n == "Shop_Cloth" ? new[] { 0, 8 } : n == "Shop_Arms" ? new[] { 0, 9 } : new[] { 0, 10, 1 }, h.room.transform);
                v.keeper = true;
                UnityEngine.Object.DestroyImmediate(v.GetComponentInChildren<NamcheUse>());            // E belongs to the counter
                keepers++;
            }
            else if (homes < 10)
            {
                float x = n.StartsWith("Home_A") ? 2.8f : n.StartsWith("Home_B") ? 2.7f : 3.7f, z = n.StartsWith("Home_A") ? 0.75f : 1.45f;
                NamcheVillager v = Put(kinds[homes % 3 == 0 ? 3 : homes % 3 == 1 ? 1 : 5], h.transform.TransformPoint(new Vector3(x - 0.42f, floor, z)), h.transform.eulerAngles.y - 90f, new[] { 0, 1, 7, 13 }, h.room.transform);
                v.sits = true;
                foreach (Renderer r in v.shown.Where(r => r.name.StartsWith("Wear_") && r.name != "Wear_Shawl").ToArray()) { v.shown = v.shown.Where(q => q != r).ToArray(); UnityEngine.Object.DestroyImmediate(r.gameObject); }   // a long skirt cannot bend
                homes++;
            }
        }

        // outside: people with names, characters and a day of their own (NamcheNavBuild.cs)
        Townsfolk(kinds, start, all);
        UnityEngine.Random.state = was;
        if (keepers < 3) Warn("only " + keepers + " shopkeepers were placed");
    }

    /// No wall, stairs, steep slope or deep step between two places on the land.
    static bool ClearWay(Vector3 a, Vector3 b)
    {
        float last = a.y;
        for (int i = 2; i <= 16; i++)                              // not the first bit, where he stands himself
        {
            Vector3 p = OnLand(Vector3.Lerp(a, b, i / 16f));
            if (Mathf.Abs(p.y - last) > 0.55f) return false;
            last = p.y;
            if (Physics.CheckCapsule(p + Vector3.up * 0.75f, p + Vector3.up * 1.5f, 0.35f, ~(1 << NamchePlayer.WaterLayer), QueryTriggerInteraction.Ignore)) return false;
        }
        return true;
    }

    // ------------------------------------------------------------------ houses

    static Material Tinted(string from, string name, Color c)
    {
        Material m = new Material(Use(from));
        m.SetColor("_BaseColor", c);
        return Save(m, Gen + "/Materials/" + name + ".mat");
    }

    static void HouseDetails(Transform village, Vector3 start, Dictionary<string, Material> mats, Dictionary<string, GameObject> made)
    {
        Material red = Use("M_RedWood"), blue = Use("M_BlueWood");
        Material[] trims = { red, blue, Tinted("M_Wood", "M_TrimGreen", new Color(0.42f, 1.0f, 0.62f)), Tinted("M_Wood", "M_TrimYellow", new Color(1.9f, 1.45f, 0.45f)), Tinted("M_Wood", "M_TrimTurquoise", new Color(0.35f, 1.15f, 1.25f)), Tinted("M_Wood", "M_TrimBrown", new Color(1.15f, 0.8f, 0.6f)) };
        Material plaster = Use("M_Plaster");
        Material[] walls = { plaster, plaster, Tinted("M_Plaster", "M_WallOchre", new Color(1f, 0.84f, 0.58f)), Tinted("M_Plaster", "M_WallBlue", new Color(0.70f, 0.84f, 0.96f)), Tinted("M_Plaster", "M_WallRose", new Color(0.95f, 0.72f, 0.64f)) };
        string[] yard = { "Yard_Drum", "Yard_Bench", "Yard_Wood", "Yard_Doko", "Yard_Pots" };
        List<Transform> houses = new List<Transform>();
        foreach (Transform g in village) if (g.name.StartsWith("House_") || g.name == "Lodge") foreach (Transform h in g) houses.Add(h);
        houses = houses.OrderBy(h => (h.position - start).sqrMagnitude).ToList();
        Transform all = new GameObject("House details").transform;
        int smoke = 0;
        for (int i = 0; i < houses.Count; i++)
        {
            Transform h = houses[i];
            string type = Type(h.parent.name);
            int pick = (i * 7 + 3) % 30;
            Material trim = trims[pick % trims.Length], wall = walls[(i * 3 + 1) % walls.Length];
            foreach (MeshRenderer r in h.GetComponentsInChildren<MeshRenderer>())                           // only the house itself, not the room or the door
            {
                if (r.transform.parent != h || !r.name.Contains("_LOD")) continue;
                Material[] a = r.sharedMaterials;
                for (int k = 0; k < a.Length; k++) { if (a[k] == red || a[k] == blue) a[k] = trim; else if (a[k] == plaster) a[k] = wall; }
                r.sharedMaterials = a;
            }
            GameObject set = (GameObject)PrefabUtility.InstantiatePrefab(made["Out_" + type + i % 3]);
            set.transform.SetParent(all, false);
            set.transform.SetPositionAndRotation(h.position, h.rotation);
            set.transform.localScale = h.lossyScale;
            Fade(set, 0.07f);
            float x = type == "A" ? 3.1f : type == "B" ? 3f : type == "C" ? 4f : 5f, z = type == "A" ? 3.1f : type == "B" ? 4.7f : type == "C" ? 5.1f : 4.9f;
            for (int s = -1; s <= 1; s += 2)
            {
                string n = yard[(i * 2 + (s > 0 ? 1 : 0)) % yard.Length];
                for (int far = 0; far < 2; far++)                                                          // at the wall, or in front of the porch
                {
                    Vector3 p = h.TransformPoint(new Vector3(x + 0.5f + far * 2.3f, 0f, s * z));
                    float y = Land(p);
                    if (y < p.y - 2.2f || y > p.y + 0.9f) continue;
                    p.y = y;
                    if (Mathf.Abs(Land(p + h.forward * 0.6f) - Land(p - h.forward * 0.6f)) > 0.3f) continue;
                    if (Physics.CheckBox(p + Vector3.up * 0.85f, new Vector3(0.3f, 0.5f, 0.85f), h.rotation, ~(1 << NamchePlayer.WaterLayer), QueryTriggerInteraction.Ignore)) continue;
                    GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(made[n]);
                    g.transform.SetParent(all, false);
                    g.transform.SetPositionAndRotation(p - Vector3.up * 0.03f, h.rotation * Quaternion.Euler(0, 90f, 0));
                    Fade(g, 0.025f);
                    break;
                }
            }
            if (type == "L" || smoke >= 14 || i % 2 == 1) continue;
            Vector3 top = h.TransformPoint(type == "A" ? new Vector3(-2.4f, 4.75f, -2.81f) : type == "B" ? new Vector3(-2.3f, 7.3f, -4.96f) : new Vector3(-3.3f, 7.8f, -5.46f));
            Smoke(top, all);
            smoke++;
        }
    }

    static void Fade(GameObject g, float until)
    {
        LODGroup l = g.AddComponent<LODGroup>();
        l.SetLODs(new[] { new LOD(until, g.GetComponentsInChildren<Renderer>()) });
        l.RecalculateBounds();
    }

    static void Smoke(Vector3 at, Transform parent)
    {
        GameObject g = new GameObject("Smoke");
        g.transform.SetParent(parent, false);
        ParticleSystem p = Dust(g);
        g.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0, 0));
        ParticleSystem.MainModule m = p.main;
        m.loop = true;
        m.playOnAwake = true;
        m.prewarm = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        m.startColor = new Color(0.72f, 0.73f, 0.76f, 0.22f);
        m.gravityModifier = -0.015f;
        m.maxParticles = 30;
        ParticleSystem.ShapeModule s = p.shape;
        s.angle = 7f;
        s.radius = 0.05f;
        ParticleSystem.EmissionModule e = p.emission;
        e.rateOverTime = 3.5f;
        ParticleSystem.SizeOverLifetimeModule big = p.sizeOverLifetime;
        big.enabled = true;
        big.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 3.2f));
        ParticleSystem.VelocityOverLifetimeModule wind = p.velocityOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        wind.x = new ParticleSystem.MinMaxCurve(0.35f);
        wind.y = new ParticleSystem.MinMaxCurve(0f);
        wind.z = new ParticleSystem.MinMaxCurve(0.15f);
    }
}
