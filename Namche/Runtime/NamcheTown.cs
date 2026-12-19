using System.Collections.Generic;
using UnityEngine;

/// What the villagers share: a walking map of the village baked when the map is built, the places they go to
/// (shrines, the square, fields, landmarks far away), everything they can say, and short overheard talk above their heads.
[DefaultExecutionOrder(-40)]
public class NamcheTown : MonoBehaviour
{
    public static NamcheTown Main;

    [System.Serializable] public class Spot { public string name, kind; public Vector3 at; public float radius = 6f; }
    [System.Serializable] class Line { public string ctx, roles, trait, text; }
    [System.Serializable] class LineFile { public Line[] lines; }

    public TextAsset linesFile;
    [Header("Walking map, baked by Namche > Build the map")]
    public Vector2 origin;                                   // world X and Z of cell (0, 0)
    public float cell = 2f;
    public int width, height;
    [HideInInspector] public byte[] grid;                    // two bytes a cell: 0 = cannot stand there, else (height + 100) * 50
    public Spot[] spots = new Spot[0];                       // stupas, gompas, the square, fields, pastures and far landmarks
    public float ambientGap = 5f;                            // seconds between lines said without being asked

    [HideInInspector] public float lastAmbient;
    readonly Dictionary<string, List<Line>> byCtx = new Dictionary<string, List<Line>>();
    readonly Queue<System.Action> jobs = new Queue<System.Action>();
    static readonly Dictionary<string, int> talks = new Dictionary<string, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { talks.Clear(); Float.Reset(); }

    void Awake()
    {
        Main = this;
        if (linesFile != null)
        {
            LineFile f = JsonUtility.FromJson<LineFile>(linesFile.text);
            if (f != null && f.lines != null)
                foreach (Line l in f.lines)
                {
                    List<Line> list;
                    if (!byCtx.TryGetValue(l.ctx, out list)) byCtx[l.ctx] = list = new List<Line>();
                    list.Add(l);
                }
        }
    }

    void OnDestroy() { if (Main == this) Main = null; }

    void Update()
    {
        // one path a frame at most, so a crowd changing plans at the same hour does not stall the game
        float start = Time.realtimeSinceStartup;
        while (jobs.Count > 0 && Time.realtimeSinceStartup - start < 0.003f) jobs.Dequeue()();
        Float.Tick();
    }

    // ------------------------------------------------------------------ remembering the climber
    public static int Talked(string who) { int n; talks.TryGetValue(who, out n); return n; }
    public static void TalkedTo(string who) { talks[who] = Talked(who) + 1; }

    // ------------------------------------------------------------------ what people say
    /// A line for this context that fits the speaker's role and character, or null.
    public string Pick(string ctx, string role, string trait, System.Random r)
    {
        List<Line> list;
        if (!byCtx.TryGetValue(ctx, out list)) return null;
        List<Line> fit = new List<Line>();
        foreach (Line l in list)
        {
            bool roleOk = string.IsNullOrEmpty(l.roles) || ("," + l.roles + ",").Contains("," + role + ",");
            bool traitOk = string.IsNullOrEmpty(l.trait) || l.trait == trait;
            if (roleOk && traitOk) fit.Add(l);
        }
        if (fit.Count == 0) return null;
        // lines made for this role or character come first when there are some
        List<Line> own = fit.FindAll(l => !string.IsNullOrEmpty(l.roles) || !string.IsNullOrEmpty(l.trait));
        List<Line> from = own.Count > 0 && r.NextDouble() < 0.6 ? own : fit;
        return from[r.Next(from.Count)].text;
    }

    /// A pair of lines that answer each other, for two people talking.
    public bool Chat(string role, System.Random r, out string a, out string b)
    {
        a = b = null;
        List<Line> list;
        if (!byCtx.TryGetValue("chat", out list) || list.Count < 2) return false;
        for (int tries = 0; tries < 8; tries++)
        {
            int i = r.Next(list.Count / 2) * 2;
            Line q = list[i];
            if (!string.IsNullOrEmpty(q.roles) && !("," + q.roles + ",").Contains("," + role + ",")) continue;
            a = q.text;
            b = list[i + 1].text;
            return true;
        }
        return false;
    }

    /// The nearest landmark worth walking to, with its distance and direction in words.
    public bool Direction(Vector3 from, System.Random r, out string place, out string dist, out string dir)
    {
        place = dist = dir = null;
        List<Spot> far = new List<Spot>();
        foreach (Spot s in spots) if (s.kind != "meet" && s.kind != "field" && (s.at - from).sqrMagnitude > 200f * 200f && (s.at - from).sqrMagnitude < 6000f * 6000f) far.Add(s);
        if (far.Count == 0) return false;
        far.Sort((x, y) => (x.at - from).sqrMagnitude.CompareTo((y.at - from).sqrMagnitude));
        Spot pick = far[r.Next(Mathf.Min(4, far.Count))];
        Vector3 d = pick.at - from;
        float m = new Vector2(d.x, d.z).magnitude;
        place = pick.name;
        dist = m < 1000f ? Mathf.RoundToInt(m / 100f) * 100 + " metres" : (m / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " kilometres";
        string[] eight = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
        dir = eight[Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f) / 45f) % 8];
        if (d.y > 150f) dir += ", up the hill";
        return true;
    }

    public Spot Nearest(string kind, Vector3 p, float within = 1e9f)
    {
        Spot best = null;
        float bd = within * within;
        foreach (Spot s in spots)
            if (s.kind == kind && (s.at - p).sqrMagnitude < bd) { bd = (s.at - p).sqrMagnitude; best = s; }
        return best;
    }

    // ------------------------------------------------------------------ the walking map
    public bool Has { get { return grid != null && grid.Length == width * height * 2 && width > 0; } }

    int Index(int x, int z) { return x + z * width; }
    float H(int i) { int v = grid[i * 2] | (grid[i * 2 + 1] << 8); return v == 0 ? float.NaN : v / 50f - 100f; }
    bool Open(int x, int z) { return x >= 0 && z >= 0 && x < width && z < height && (grid[Index(x, z) * 2] | grid[Index(x, z) * 2 + 1]) != 0; }

    public bool Inside(Vector3 p)
    {
        if (!Has) return false;
        int x = Mathf.FloorToInt((p.x - origin.x) / cell), z = Mathf.FloorToInt((p.z - origin.y) / cell);
        return x >= 1 && z >= 1 && x < width - 1 && z < height - 1;
    }

    /// The ground height under a point from the baked map, or the fallback where it has none.
    public float Ground(Vector3 p, float fallback)
    {
        if (!Has) return fallback;
        float fx = (p.x - origin.x) / cell, fz = (p.z - origin.y) / cell;
        int x = Mathf.FloorToInt(fx), z = Mathf.FloorToInt(fz);
        if (x < 0 || z < 0 || x >= width - 1 || z >= height - 1) return fallback;
        float a = H(Index(x, z)), b = H(Index(x + 1, z)), c = H(Index(x, z + 1)), d = H(Index(x + 1, z + 1));
        if (float.IsNaN(a) || float.IsNaN(b) || float.IsNaN(c) || float.IsNaN(d)) { float o = H(Index(Mathf.RoundToInt(fx), Mathf.RoundToInt(fz))); return float.IsNaN(o) ? fallback : o; }
        float tx = fx - x, tz = fz - z;
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
    }

    Vector2Int Cell(Vector3 p) { return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt((p.x - origin.x) / cell), 0, width - 1), Mathf.Clamp(Mathf.RoundToInt((p.z - origin.y) / cell), 0, height - 1)); }
    Vector3 World(int x, int z) { return new Vector3(origin.x + x * cell, H(Index(x, z)), origin.y + z * cell); }

    /// The nearest place one can stand on, searching outwards a little.
    public bool Snap(Vector3 p, out Vector3 at)
    {
        at = p;
        if (!Has) return false;
        Vector2Int c = Cell(p);
        for (int r = 0; r < 6; r++)
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    if (Open(c.x + dx, c.y + dz)) { at = World(c.x + dx, c.y + dz); return true; }
                }
        return false;
    }

    /// A random place one can stand on, within a radius.
    public bool Somewhere(Vector3 around, float radius, System.Random r, out Vector3 at)
    {
        for (int i = 0; i < 12; i++)
        {
            float a = (float)r.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)r.NextDouble()) * radius;
            if (Snap(around + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), out at)) return true;
        }
        at = around;
        return false;
    }

    /// Finds a way over the walking map and calls back with it (null when there is none). Done a few at a time.
    public void Ask(Vector3 from, Vector3 to, System.Action<List<Vector3>> done) { jobs.Enqueue(() => done(Find(from, to))); }

    float[] cost;
    int[] came, stamp;
    int run;

    bool Step(int a, int b, bool diagonal)
    {
        float ha = H(a), hb = H(b);
        return !float.IsNaN(ha) && !float.IsNaN(hb) && Mathf.Abs(ha - hb) < (diagonal ? 1.05f : 0.8f);
    }

    List<Vector3> Find(Vector3 from, Vector3 to)
    {
        if (!Has) return null;
        Vector3 a0, b0;
        if (!Snap(from, out a0) || !Snap(to, out b0)) return null;
        Vector2Int s = Cell(a0), g = Cell(b0);
        int n = width * height;
        if (cost == null || cost.Length != n) { cost = new float[n]; came = new int[n]; stamp = new int[n]; }
        run++;
        int start = Index(s.x, s.y), goal = Index(g.x, g.y);
        Heap open = new Heap();
        cost[start] = 0f; came[start] = -1; stamp[start] = run;
        open.Push(start, 0f);
        int expanded = 0;
        int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
        while (open.Count > 0 && expanded < 60000)
        {
            int cur = open.Pop();
            if (cur == goal) break;
            expanded++;
            int cx = cur % width, cz = cur / width;
            for (int k = 0; k < 8; k++)
            {
                int nx = cx + dx[k], nz = cz + dz[k];
                if (!Open(nx, nz)) continue;
                bool diag = k >= 4;
                if (diag && (!Open(cx + dx[k], cz) || !Open(cx, cz + dz[k]))) continue;      // no cutting past corners
                int ni = Index(nx, nz);
                if (!Step(cur, ni, diag)) continue;
                float climb = Mathf.Abs(H(ni) - H(cur));
                float c = cost[cur] + (diag ? 1.4142f : 1f) * cell + climb * 2.5f;
                if (stamp[ni] == run && c >= cost[ni]) continue;
                stamp[ni] = run; cost[ni] = c; came[ni] = cur;
                float hx = Mathf.Abs(nx - g.x), hz = Mathf.Abs(nz - g.y);
                open.Push(ni, c + (Mathf.Max(hx, hz) + 0.4142f * Mathf.Min(hx, hz)) * cell);
            }
        }
        if (stamp[goal] != run) return null;
        List<int> cells = new List<int>();
        for (int i = goal; i >= 0; i = came[i]) cells.Add(i);
        cells.Reverse();
        // pull the string tight: skip corners where a straight line also stays on open ground
        List<Vector3> way = new List<Vector3>();
        int at = 0;
        way.Add(World(cells[0] % width, cells[0] / width));
        while (at < cells.Count - 1)
        {
            int best = at + 1;
            for (int j = Mathf.Min(cells.Count - 1, at + 24); j > at + 1; j--)
                if (Straight(cells[at], cells[j])) { best = j; break; }
            at = best;
            way.Add(World(cells[at] % width, cells[at] / width));
        }
        return way;
    }

    bool Straight(int a, int b)
    {
        int ax = a % width, az = a / width, bx = b % width, bz = b / width;
        int steps = Mathf.Max(Mathf.Abs(bx - ax), Mathf.Abs(bz - az)) * 2;
        int last = a;
        for (int i = 1; i <= steps; i++)
        {
            float t = (float)i / steps;
            int x = Mathf.RoundToInt(Mathf.Lerp(ax, bx, t)), z = Mathf.RoundToInt(Mathf.Lerp(az, bz, t));
            if (!Open(x, z)) return false;
            int c = Index(x, z);
            if (c != last && !Step(last, c, true)) return false;
            last = c;
        }
        return true;
    }

    class Heap
    {
        readonly List<int> item = new List<int>();
        readonly List<float> key = new List<float>();
        public int Count { get { return item.Count; } }
        public void Push(int i, float k)
        {
            item.Add(i); key.Add(k);
            int c = item.Count - 1;
            while (c > 0) { int p = (c - 1) / 2; if (key[p] <= key[c]) break; Swap(c, p); c = p; }
        }
        public int Pop()
        {
            int top = item[0], last = item.Count - 1;
            Swap(0, last);
            item.RemoveAt(last); key.RemoveAt(last);
            int c = 0;
            while (true)
            {
                int l = c * 2 + 1, r = l + 1, m = c;
                if (l < item.Count && key[l] < key[m]) m = l;
                if (r < item.Count && key[r] < key[m]) m = r;
                if (m == c) break;
                Swap(c, m); c = m;
            }
            return top;
        }
        void Swap(int a, int b) { int t = item[a]; item[a] = item[b]; item[b] = t; float k = key[a]; key[a] = key[b]; key[b] = k; }
    }

    // ------------------------------------------------------------------ overheard talk, floating above the speaker
    public static void Overheard(Transform head, string text, float seconds) { Float.Show(head, text, seconds); }

    static class Float
    {
        class Bubble { public TextMesh text; public Transform follow; public float until; }
        static readonly List<Bubble> all = new List<Bubble>();
        static Font font;

        public static void Reset() { all.Clear(); font = null; }

        public static void Show(Transform head, string text, float seconds)
        {
            if (head == null) return;
            Bubble b = all.Find(x => x.follow == head) ?? all.Find(x => x.text == null || Time.time > x.until);
            if (b == null) { if (all.Count >= 6) return; b = new Bubble(); all.Add(b); }
            if (b.text == null)
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                GameObject g = new GameObject("Overheard");
                b.text = g.AddComponent<TextMesh>();
                b.text.font = font;
                b.text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                b.text.fontSize = 48;
                b.text.characterSize = 0.035f;
                b.text.anchor = TextAnchor.LowerCenter;
                b.text.alignment = TextAlignment.Center;
                b.text.color = new Color(1f, 0.96f, 0.85f, 0.95f);
            }
            b.text.text = Wrap(text, 34);
            b.follow = head;
            b.until = Time.time + seconds;
            b.text.gameObject.SetActive(true);
        }

        static string Wrap(string s, int width)
        {
            System.Text.StringBuilder o = new System.Text.StringBuilder();
            int line = 0;
            foreach (string w in s.Split(' '))
            {
                if (line > 0 && line + w.Length > width) { o.Append('\n'); line = 0; }
                else if (line > 0) { o.Append(' '); line++; }
                o.Append(w);
                line += w.Length;
            }
            return o.ToString();
        }

        public static void Tick()
        {
            Camera cam = Camera.main;
            foreach (Bubble b in all)
            {
                if (b.text == null) continue;
                bool on = b.follow != null && b.follow.gameObject.activeInHierarchy && Time.time < b.until && cam != null;
                if (b.text.gameObject.activeSelf != on) b.text.gameObject.SetActive(on);
                if (!on) continue;
                Vector3 p = b.follow.position + Vector3.up * 0.35f;
                float d = Vector3.Distance(cam.transform.position, p);
                b.text.transform.position = p;
                b.text.transform.rotation = Quaternion.LookRotation(p - cam.transform.position);
                b.text.transform.localScale = Vector3.one * Mathf.Clamp(d / 8f, 0.6f, 2.2f);
                Color c = b.text.color;
                c.a = Mathf.Clamp01((b.until - Time.time) * 2f) * Mathf.Clamp01((16f - d) / 4f);
                b.text.color = c;
            }
        }
    }
}
