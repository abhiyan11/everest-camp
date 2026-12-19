using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// The villagers' world: a walking map of the village baked from the colliders, the places they go to,
/// and the people themselves with names, characters, voices and a day plan.
public static partial class NamcheSetup
{
    [Serializable] class Site { public string type, name; public float x, y, z, r; public float[] door, work, pray; }
    [Serializable] class SiteFile { public Site[] sites; }

    const float NavHalf = 420f, NavCell = 2f;
    static readonly Vector3 NavCentre = new Vector3(-196f, 0f, -190f);

    /// Every 2 m over the village: can a person stand here, and how high is it. Roofs, walls, water and steep ground are left out.
    static NamcheTown Town(NamcheGame game, Vector3 start)
    {
        Step("Walking map of the village", 0, 1);
        GameObject g = new GameObject("Town");
        NamcheTown t = g.AddComponent<NamcheTown>();
        t.linesFile = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Lines.json");
        if (t.linesFile == null) Warn("Lines.json is missing, so villagers only say their recorded lines");
        int n = Mathf.RoundToInt(NavHalf * 2f / NavCell);
        t.origin = new Vector2(NavCentre.x - NavHalf, NavCentre.z - NavHalf);
        t.cell = NavCell;
        t.width = t.height = n;
        byte[] grid = new byte[n * n * 2];
        Collider[] hits = new Collider[16];
        int open = 0, mask = ~(1 << NamchePlayer.ActorLayer);
        Physics.SyncTransforms();
        for (int z = 0; z < n; z++)
        {
            if (z % 40 == 0) Step("Walking map of the village", z, n);
            for (int x = 0; x < n; x++)
            {
                Vector3 p = new Vector3(t.origin.x + x * NavCell, 3000f, t.origin.y + z * NavCell);
                RaycastHit h;
                if (!Physics.Raycast(p, Vector3.down, out h, 6000f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (h.collider.gameObject.layer == NamchePlayer.WaterLayer || h.normal.y < 0.8f) continue;
                float land = Land(h.point);
                if (h.point.y - land > 0.8f) continue;                                          // a roof or the top of a wall
                Vector3 f = h.point;
                int c = Physics.OverlapCapsuleNonAlloc(f + Vector3.up * 0.55f, f + Vector3.up * 1.6f, 0.28f, hits, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int i = 0; i < c; i++) if (!(hits[i] is TerrainCollider)) { blocked = true; break; }
                if (blocked) continue;
                int v = Mathf.Clamp(Mathf.RoundToInt((f.y + 100f) * 50f), 1, 65535), k = (x + z * n) * 2;
                grid[k] = (byte)(v & 255);
                grid[k + 1] = (byte)(v >> 8);
                open++;
            }
        }
        t.grid = grid;
        Debug.Log("[Namche] walking map: " + open + " of " + n * n + " cells open");

        // places: the stupa, the monastery, the square, fields, the game's places and the landmarks from landmarks.json
        List<NamcheTown.Spot> spots = new List<NamcheTown.Spot>();
        spots.Add(new NamcheTown.Spot { name = "stupa", kind = "shrine", at = OnLand(new Vector3(-196f, 0f, -190f)), radius = 7f });
        spots.Add(new NamcheTown.Spot { name = "monastery", kind = "shrine", at = OnLand(new Vector3(40f, 0f, -395f)), radius = 24f });
        spots.Add(new NamcheTown.Spot { name = "square", kind = "meet", at = start, radius = 6f });
        if (game != null)
            foreach (NamcheGame.Place p in game.places)
            {
                spots.Add(new NamcheTown.Spot { name = p.name.ToLowerInvariant().Replace("namche village", "village square"), kind = "place", at = p.at, radius = 10f });
                if (p.name.EndsWith("shop")) spots.Add(new NamcheTown.Spot { name = p.name, kind = "meet", at = p.at, radius = 4f });
            }
        System.Random r = new System.Random(17);
        for (int tries = 0, made = 0; tries < 400 && made < 9; tries++)                          // potato fields on the flat terraces around the village
        {
            float a = (float)(r.NextDouble() * Math.PI * 2), d = 70f + (float)r.NextDouble() * 200f;
            Vector3 c = new Vector3(NavCentre.x + Mathf.Cos(a) * d, 0f, NavCentre.z + Mathf.Sin(a) * d);
            Vector3 at;
            if (!t.Snap(c, out at) || spots.Any(s => s.kind == "field" && (s.at - at).sqrMagnitude < 50f * 50f)) continue;
            if (Physics.OverlapSphere(at + Vector3.up * 2f, 7f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore).Any(q => !(q is TerrainCollider))) continue;   // no house or wall in it
            Vector3 dummy;
            int ok = 0;
            for (int i = 0; i < 8; i++) if (t.Snap(at + Quaternion.Euler(0, i * 45f, 0) * Vector3.forward * 6f, out dummy) && Mathf.Abs(dummy.y - at.y) < 1.2f) ok++;
            if (ok < 7) continue;
            spots.Add(new NamcheTown.Spot { name = "field", kind = "field", at = at, radius = 9f });
            made++;
        }
        foreach (Site s in Sites()) spots.Add(new NamcheTown.Spot { name = s.name, kind = s.type, at = new Vector3(s.x, s.y, s.z), radius = Mathf.Max(s.r, 6f) });
        t.spots = spots.ToArray();
        return t;
    }

    static Site[] Sites()
    {
        string f = Data("landmarks.json");
        if (!File.Exists(f)) return new Site[0];
        SiteFile s = JsonUtility.FromJson<SiteFile>(File.ReadAllText(f));
        return s != null && s.sites != null ? s.sites : new Site[0];
    }

    static Vector3 V(float[] a, Vector3 fallback) { return a != null && a.Length == 3 ? new Vector3(a[0], a[1], a[2]) : fallback; }

    // ------------------------------------------------------------------ the people and their days
    static readonly string[] MenNames = { "Pemba", "Dawa", "Mingma", "Lhakpa", "Ang Tsering", "Nima", "Pasang", "Phurba", "Karma", "Sonam", "Dorje", "Ngawang", "Tashi", "Chhiring", "Kami", "Phinjo", "Dendi", "Jangbu", "Nuru", "Temba", "Ram", "Bishnu", "Hari", "Gopal", "Bir" };
    static readonly string[] WomenNames = { "Lhamu", "Yangji", "Dolma", "Diki", "Pema", "Ongmu", "Doma", "Fura", "Chhoki", "Mingmar", "Sita", "Maya", "Kanchi", "Sangmu", "Nimdoma" };
    static readonly string[] ChildNames = { "Tenzi", "Nuri", "Lakpa", "Dawa", "Ongchu", "Pemu", "Kaji", "Mingu" };

    /// 0 topi man, 1 Sherpa chuba, 2 monk, 3 woman, 4 porter, 5 plain clothes.
    static int KindFor(NamcheVillager.Role role, System.Random r)
    {
        switch (role)
        {
            case NamcheVillager.Role.Monk: return 2;
            case NamcheVillager.Role.Porter: return 4;
            case NamcheVillager.Role.Shepherd: return 1;
            case NamcheVillager.Role.Elder: return r.NextDouble() < 0.5 ? 1 : 3;
            case NamcheVillager.Role.Guide: return new[] { 5, 1, 17, 18, 19 }[r.Next(5)];
            case NamcheVillager.Role.Child: return r.NextDouble() < 0.5 ? 0 : 3;
            case NamcheVillager.Role.Youth: return new[] { 6, 7, 8, 9, 20 }[r.Next(5)];
            case NamcheVillager.Role.Pilot: return 15;
            case NamcheVillager.Role.Trekker: return new[] { 16, 17, 18, 19 }[r.Next(4)];
            case NamcheVillager.Role.Trader: return new[] { 10, 11, 12, 14, 21, 22 }[r.Next(6)];
            case NamcheVillager.Role.Farmer: return new[] { 0, 1, 3, 5, 10, 11, 13, 14 }[r.Next(8)];
            default: return new[] { 0, 1, 3, 5, 3, 10, 11, 12, 13, 14, 17, 18, 21, 22 }[r.Next(14)];
        }
    }

    static NamcheVillager.Persona Persona(NamcheVillager.Role role, bool woman, System.Random r, int seed)
    {
        Func<float> f = () => (float)r.NextDouble();
        NamcheVillager.Persona p = new NamcheVillager.Persona();
        string[] names = role == NamcheVillager.Role.Child ? ChildNames : woman ? WomenNames : MenNames;
        p.name = role == NamcheVillager.Role.Monk ? "Lama " + MenNames[r.Next(MenNames.Length)] : names[r.Next(names.Length)];
        p.role = role;
        p.friendly = Mathf.Clamp01(0.25f + f() * 0.75f);
        p.talky = f();
        p.energy = role == NamcheVillager.Role.Elder ? f() * 0.4f : role == NamcheVillager.Role.Child ? 0.7f + f() * 0.3f : 0.3f + f() * 0.6f;
        p.piety = role == NamcheVillager.Role.Monk ? 0.9f : role == NamcheVillager.Role.Elder ? 0.6f + f() * 0.4f : f();
        p.humour = f() * (role == NamcheVillager.Role.Monk ? 0.6f : 1f);
        float pitch = role == NamcheVillager.Role.Child ? 2.1f + f() * 0.4f : woman ? 1.55f + f() * 0.35f : role == NamcheVillager.Role.Monk ? 0.78f + f() * 0.12f : 0.9f + f() * 0.25f;
        if (role == NamcheVillager.Role.Elder) pitch *= 0.93f;
        if (role == NamcheVillager.Role.Youth) pitch *= 1.06f;                     // young voices a little higher and quicker
        if (role == NamcheVillager.Role.Trader) p.talky = 0.7f + f() * 0.3f;       // traders call out to everyone
        if (role == NamcheVillager.Role.Youth) { p.energy = 0.75f + f() * 0.25f; p.humour = 0.5f + f() * 0.5f; p.piety *= 0.5f; }
        if (role == NamcheVillager.Role.Trekker) { p.friendly = 0.6f + f() * 0.4f; p.piety *= 0.3f; }
        p.voice = new NamcheBabble.Voice
        {
            pitch = pitch,
            rate = (role == NamcheVillager.Role.Elder ? 0.8f : role == NamcheVillager.Role.Youth ? 1.12f : role == NamcheVillager.Role.Trader ? 1.08f : 0.95f) + f() * 0.25f + p.talky * 0.1f,
            breath = role == NamcheVillager.Role.Elder ? 0.35f + f() * 0.2f : 0.08f + f() * 0.2f,
            timbre = role == NamcheVillager.Role.Child ? 1.3f : woman ? 1.15f + f() * 0.05f : 0.97f + f() * 0.06f,
            seed = seed,
        };
        return p;
    }

    static Vector3 Porch(Transform h)
    {
        string type = Type(h.parent.name);
        float x = type == "A" ? 3.1f : type == "B" ? 3f : type == "C" ? 4f : 5f;
        return OnLand(h.TransformPoint(new Vector3(x + 1.2f, 0f, 0f)));
    }

    /// The people outside, each with a home, a place of work, a shrine and friends to meet.
    static void Townsfolk(GameObject[] kinds, Vector3 start, Transform all)
    {
        NamcheGame game = UnityEngine.Object.FindAnyObjectByType<NamcheGame>();
        NamcheTown town = Town(game, start);
        System.Random r = new System.Random(23);
        GameObject village = GameObject.Find("Village");
        List<Vector3> porches = new List<Vector3>();
        if (village != null)
            foreach (Transform g in village.transform)
                if (g.name.StartsWith("House_") || g.name == "Lodge")
                    foreach (Transform h in g)
                    {
                        Vector3 at;
                        if (town.Snap(Porch(h), out at) && Mathf.Abs(at.y - Porch(h).y) < 1.5f) porches.Add(at);
                    }
        porches = porches.OrderBy(p => (p - start).sqrMagnitude).ToList();
        if (porches.Count == 0) { Warn("no house fronts on the walking map; villagers stay on the square"); porches.Add(start); }
        NamcheTown.Spot stupa = town.Nearest("shrine", start), monastery = town.spots.First(s => s.name == "monastery");
        NamcheTown.Spot[] fields = town.spots.Where(s => s.kind == "field").ToArray(), meets = town.spots.Where(s => s.kind == "meet").ToArray();
        Vector3 monasteryDoor;
        town.Snap(monastery.at + new Vector3(-30f, 0f, 22f), out monasteryDoor);

        // where porters come from and go to: the far ends of the walking map along the open ground
        List<Vector3> ends = new List<Vector3>();
        foreach (float a in new[] { 20f, 110f, 200f, 290f })
            for (float d = NavHalf - 10f; d > 150f; d -= 10f)
            {
                Vector3 at;
                if (town.Snap(NavCentre + Quaternion.Euler(0, a, 0) * Vector3.forward * d, out at)) { ends.Add(at); break; }
            }
        if (ends.Count == 0) ends.Add(start);

        var cast = new List<KeyValuePair<NamcheVillager.Role, int>>
        {
            new KeyValuePair<NamcheVillager.Role, int>(NamcheVillager.Role.Farmer, 9), new KeyValuePair<NamcheVillager.Role, int>(NamcheVillager.Role.Villager, 8),
            new KeyValuePair<NamcheVillager.Role, int>(NamcheVillager.Role.Porter, 5), new KeyValuePair<NamcheVillager.Role, int>(NamcheVillager.Role.Elder, 5),
            new KeyValuePair<NamcheVillager.Role, int>(NamcheVillager.Role.Child, 6), new KeyValuePair<NamcheVillager.Role, int>(NamcheVillager.Role.Guide, 4),
            new KeyValuePair<NamcheVillager.Role, int>(NamcheVillager.Role.Monk, 5), new KeyValuePair<NamcheVillager.Role, int>(NamcheVillager.Role.Youth, 7),
            new KeyValuePair<NamcheVillager.Role, int>(NamcheVillager.Role.Trekker, 5), new KeyValuePair<NamcheVillager.Role, int>(NamcheVillager.Role.Trader, 4),
        };
        NamcheSetup.XSpot[] stalls = ExtraSpots("stall"), rests = ExtraSpots("rest");
        Vector3[][] roads = ExtraRoutes();
        int house = 0, count = 0;
        foreach (var c in cast)
            for (int i = 0; i < c.Value; i++)
            {
                NamcheVillager.Role role = c.Key;
                int k = KindFor(role, r);
                Vector3 homeAt = role == NamcheVillager.Role.Monk ? monasteryDoor : porches[(house++ * 3) % porches.Count];
                NamcheVillager v = Put(kinds[k], homeAt, (float)r.NextDouble() * 360f, new[] { 0, 2, 13 }, all);
                Routine(v, role, WomanWear(Looks()[k].wear), r, count++);
                v.homeAt = homeAt;
                v.prayAt = role == NamcheVillager.Role.Monk || (role == NamcheVillager.Role.Elder && r.NextDouble() < 0.3) ? monastery.at : stupa.at;
                v.prayRadius = v.prayAt == monastery.at ? monastery.radius : stupa.radius;
                v.meetAt = meets.Length > 0 && r.NextDouble() < 0.35 ? meets[r.Next(meets.Length)].at : start;
                v.workAt = role == NamcheVillager.Role.Farmer && fields.Length > 0 ? fields[r.Next(fields.Length)].at : role == NamcheVillager.Role.Monk ? monastery.at : role == NamcheVillager.Role.Porter ? start : v.meetAt;
                v.workRadius = role == NamcheVillager.Role.Farmer ? 9f : 12f;
                v.farAt = ends[r.Next(ends.Count)];
                if (role == NamcheVillager.Role.Child) { v.transform.localScale *= 0.72f; v.pace = 1.1f; }
                if (role == NamcheVillager.Role.Trader && stalls.Length > 0) { v.workAt = stalls[i % stalls.Length].At; v.workRadius = 3f; }
                if (role == NamcheVillager.Role.Trekker && roads.Length > 0)
                {
                    v.route = roads[i % roads.Length].Select(p => OnLand(p)).ToArray();   // they walk the roads out to the hamlets and back
                    v.farAt = v.route[v.route.Length - 1];
                    v.workAt = rests.Length > 0 ? OnLand(rests[r.Next(rests.Length)].At) : v.meetAt;
                    v.pace = 0.9f;
                }
                if (role == NamcheVillager.Role.Youth) v.meetAt = start;              // the square is where it happens
            }

        // far away: shepherds at the kharkas, monks at the gompas, farmers in the hamlets
        int far = 0;
        foreach (Site s in Sites().OrderBy(s => new Vector2(s.x - start.x, s.z - start.z).sqrMagnitude))
        {
            if (far >= 30) break;
            Vector3 c = OnLand(new Vector3(s.x, s.y, s.z));
            if (c.y < -5000f) continue;
            NamcheVillager.Role[] who = s.type == "kharka" ? new[] { NamcheVillager.Role.Shepherd } : s.type == "gompa" ? new[] { NamcheVillager.Role.Monk, NamcheVillager.Role.Monk } : s.type == "hamlet" ? new[] { NamcheVillager.Role.Farmer, NamcheVillager.Role.Elder } : new NamcheVillager.Role[0];
            foreach (NamcheVillager.Role role in who)
            {
                int k = KindFor(role, r);
                Vector3 door = OnLand(V(s.door, c + new Vector3(3f, 0f, 0f)));
                NamcheVillager v = Put(kinds[k], OpenSpot(door, 0.4f, -9999f, 0.9f, 12f), (float)r.NextDouble() * 360f, new[] { 0, 2, 13 }, all);
                Routine(v, role, WomanWear(Looks()[k].wear), r, count++);
                v.homeAt = door;
                v.workAt = OnLand(V(s.work, c));
                v.farAt = role == NamcheVillager.Role.Shepherd ? v.workAt : c;
                v.prayAt = OnLand(V(s.pray, c));
                v.prayRadius = Mathf.Max(4f, s.r * 0.6f);
                v.meetAt = c;
                v.workRadius = Mathf.Max(8f, s.r);
                far++;
            }
        }
        // the airstrip: pilots and ground crew around the planes and the terminal
        NamcheSetup.XSpot air = ExtraSpots("airstrip").FirstOrDefault();
        if (air != null)
            for (int i = 0; i < 3; i++)
            {
                NamcheVillager.Role role = i == 0 ? NamcheVillager.Role.Pilot : NamcheVillager.Role.Villager;
                int k = i == 0 ? 15 : KindFor(role, r);
                Vector3 at = OnLand(air.At + new Vector3(i * 4f, 0f, 3f));
                NamcheVillager v = Put(kinds[k], at, (float)r.NextDouble() * 360f, new[] { 0, 2, 13 }, all);
                Routine(v, i == 0 ? role : NamcheVillager.Role.Pilot, WomanWear(Looks()[k].wear), r, count++);
                v.homeAt = v.workAt = v.meetAt = v.prayAt = v.farAt = at;
                v.workRadius = 25f;
                far++;
            }
        Debug.Log("[Namche] " + count + " villagers with a day plan (" + far + " at far places).");
    }

    static void Routine(NamcheVillager v, NamcheVillager.Role role, bool woman, System.Random r, int seed)
    {
        v.routine = true;
        v.walks = false;
        v.woman = woman;
        v.me = Persona(role, woman, r, 1000 + seed);
        v.hourShift = ((float)r.NextDouble() - 0.5f) * 1.2f;
        v.range = 75f;
        v.pace = role == NamcheVillager.Role.Porter ? 0.85f : role == NamcheVillager.Role.Monk ? 0.75f : 1f;
        v.name = v.me.name + " (" + role + ")";
    }
}
