using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Draws hundreds of thousands of rocks, cliffs, flowers and grass clumps with GPU instancing,
/// and gives rocks near the main camera real colliders while the game runs.
[ExecuteAlways]
public class NamcheInstances : MonoBehaviour
{
    [Serializable]
    public class Lod
    {
        public Mesh mesh;
        public Material[] materials;
        public Matrix4x4 local = Matrix4x4.identity;
        public float untilDistance;      // metres; the last level is used up to cullDistance
    }

    [Serializable]
    public class Kind
    {
        public string name;
        public TextAsset data;           // 8 floats each: position, rotation quaternion, scale
        public Lod[] lods;
        public float cullDistance;
        public float cellSize;
        public bool castShadows;
        public bool solid;
        public Mesh collision;
    }

    [Serializable]
    public class Tree { public Lod[] lods; public float cullDistance; }

    class Forest
    {
        public Bounds bounds;
        public Vector3 min, max;
        public Matrix4x4[][] trees;          // one list for every kind of tree
    }

    class Cell
    {
        public Bounds bounds;
        public Vector3 min, max;
        public Matrix4x4[] all;              // in random order, so drawing fewer thins them evenly
    }

    [Range(0f, 1f)] public float density = 1f;
    [Tooltip("Raise to see plants further away, lower for speed.")]
    [Range(0.25f, 3f)] public float distanceScale = 1f;
    [Tooltip("Rocks closer than this to the main camera get colliders in play mode.")]
    public float colliderRadius = 45f;
    [Tooltip("Rocks further away than this do not cast shadows.")]
    public float shadowRange = 120f;
    public List<Kind> kinds = new List<Kind>();

    public float treeFar = 5000f;
    public List<Tree> trees = new List<Tree>();

    [Tooltip("Circles (x, z, radius) that stay free of rocks and plants, such as the stairs of houses.")]
    public List<Vector3> free = new List<Vector3>();
    HashSet<long> freeCells;

    static long Spot(float x, float z) { return (Mathf.FloorToInt(x / 8f) + 100000) * 1000000L + Mathf.FloorToInt(z / 8f) + 100000; }

    bool Keep(Vector3 p, float radius)
    {
        if (!freeCells.Contains(Spot(p.x, p.z))) return true;
        foreach (Vector3 f in free) { float x = p.x - f.x, z = p.z - f.y, r = f.z + radius; if (x * x + z * z < r * r) return false; }
        return true;
    }

    const int BatchSize = 1023;          // limit of one instanced draw call
    const int Floats = 8;
    List<Cell>[] cells;
    List<Forest> forest;
    readonly Plane[] planes = new Plane[6];
    readonly List<MeshCollider> pool = new List<MeshCollider>();
    float nextColliderUpdate;

    void OnEnable()
    {
        Rebuild();
        RenderPipelineManager.beginCameraRendering += DrawFor;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= DrawFor;
        cells = null;
        forest = null;
    }

    public int Rebuild()
    {
        int total = 0;
        freeCells = new HashSet<long>();
        foreach (Vector3 f in free) for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) freeCells.Add(Spot(f.x + i * 8f, f.y + j * 8f));
        cells = new List<Cell>[kinds.Count];
        for (int k = 0; k < kinds.Count; k++)
        {
            cells[k] = new List<Cell>();
            Kind kind = kinds[k];
            if (kind.data == null || kind.lods == null || kind.lods.Length == 0 || kind.lods[0].mesh == null) continue;
            byte[] raw = kind.data.bytes;
            int all = raw.Length / (Floats * 4);
            int n = Mathf.RoundToInt(all * density);
            float[] v = new float[n * Floats];
            Buffer.BlockCopy(raw, 0, v, 0, v.Length * 4);
            Vector3 half = kind.lods[0].mesh.bounds.extents;
            float wide = kind.solid ? Mathf.Max(half.x, half.z) : 0f;
            float radius = kind.lods[0].mesh.bounds.extents.magnitude + kind.lods[0].mesh.bounds.center.magnitude;
            Dictionary<long, List<Matrix4x4>> grid = new Dictionary<long, List<Matrix4x4>>();
            for (int i = 0; i < n; i++)
            {
                int o = i * Floats;
                Vector3 p = new Vector3(v[o], v[o + 1], v[o + 2]);
                if (!Keep(p, wide * v[o + 7])) continue;
                long cx = Mathf.FloorToInt(p.x / kind.cellSize) + 100000, cz = Mathf.FloorToInt(p.z / kind.cellSize) + 100000;
                long key = cx * 1000000L + cz;
                List<Matrix4x4> list;
                if (!grid.TryGetValue(key, out list)) grid[key] = list = new List<Matrix4x4>();
                list.Add(Matrix4x4.TRS(p, new Quaternion(v[o + 3], v[o + 4], v[o + 5], v[o + 6]), Vector3.one * v[o + 7]));
            }
            foreach (List<Matrix4x4> list in grid.Values)
            {
                Cell c = new Cell();
                bool first = true;
                foreach (Matrix4x4 m in list)
                {
                    float s = m.GetColumn(0).magnitude;
                    Bounds b = new Bounds(new Vector3(m.m03, m.m13, m.m23), Vector3.one * (2f * radius * s));
                    if (first) c.bounds = b; else c.bounds.Encapsulate(b);
                    first = false;
                }
                c.all = list.ToArray();
                c.min = c.bounds.min;
                c.max = c.bounds.max;
                cells[k].Add(c);
            }
            total += n;
        }
        return total;
    }

    void PlantForest()
    {
        const float size = 320f;
        Terrain[] land = Terrain.activeTerrains;
        if (land.Length == 0) return;
        forest = new List<Forest>();
        Dictionary<long, List<Matrix4x4>[]> grid = new Dictionary<long, List<Matrix4x4>[]>();
        foreach (Terrain t in land)
        {
            Vector3 at = t.transform.position, scale = t.terrainData.size;
            foreach (TreeInstance i in t.terrainData.treeInstances)
            {
                if (i.prototypeIndex >= trees.Count || trees[i.prototypeIndex].lods.Length == 0) continue;
                Vector3 p = at + Vector3.Scale(i.position, scale);
                long key = (Mathf.FloorToInt(p.x / size) + 100000) * 1000000L + Mathf.FloorToInt(p.z / size) + 100000;
                List<Matrix4x4>[] c;
                if (!grid.TryGetValue(key, out c)) grid[key] = c = new List<Matrix4x4>[trees.Count];
                if (c[i.prototypeIndex] == null) c[i.prototypeIndex] = new List<Matrix4x4>();
                c[i.prototypeIndex].Add(Matrix4x4.TRS(p, Quaternion.AngleAxis(i.rotation * Mathf.Rad2Deg, Vector3.up), new Vector3(i.widthScale, i.heightScale, i.widthScale)));
            }
        }
        System.Random r = new System.Random(3);
        foreach (List<Matrix4x4>[] c in grid.Values)
        {
            Forest f = new Forest();
            f.trees = new Matrix4x4[trees.Count][];
            bool first = true;
            for (int k = 0; k < c.Length; k++)
            {
                if (c[k] == null) continue;
                Matrix4x4[] a = f.trees[k] = c[k].ToArray();
                for (int i = a.Length - 1; i > 0; i--) { int j = r.Next(i + 1); Matrix4x4 m = a[i]; a[i] = a[j]; a[j] = m; }      // random order, so drawing fewer thins them evenly
                foreach (Matrix4x4 m in a)
                {
                    Vector3 p = new Vector3(m.m03, m.m13, m.m23);
                    if (first) f.bounds = new Bounds(p, Vector3.zero); else f.bounds.Encapsulate(p);
                    first = false;
                }
            }
            f.bounds.Expand(new Vector3(16f, 70f, 16f));
            f.min = f.bounds.min;
            f.max = f.bounds.max;
            forest.Add(f);
        }
    }

    readonly Matrix4x4[][] wood = new Matrix4x4[128][];              // kind of tree * 8 + detail level * 2 + shadow
    readonly int[] woodFill = new int[128];

    bool Visible(Vector3 p, float radius)
    {
        for (int i = 0; i < 6; i++) if (planes[i].GetDistanceToPoint(p) < -radius) return false;
        return true;
    }

    // Unity's own terrain trees cost a draw call each; this draws the same trees in batches of up to 1023
    void DrawForest(Camera cam, Vector3 eye)
    {
        if (trees.Count == 0 || trees.Count > 16) return;
        if (forest == null) PlantForest();
        if (forest == null) return;
        float close = 0f;                                          // up to here trees are sorted one by one
        for (int k = 0; k < trees.Count; k++)
        {
            Lod[] l = trees[k].lods;
            for (int i = 0; i < l.Length; i++) if (l[i].untilDistance < 2000f) close = Mathf.Max(close, l[i].untilDistance * distanceScale);
        }
        close = Mathf.Max(close, shadowRange);
        for (int c = 0; c < forest.Count; c++)
        {
            Forest f = forest[c];
            float dx = Outside(eye.x, f.min.x, f.max.x), dz = Outside(eye.z, f.min.z, f.max.z);
            if (dx > treeFar || dz > treeFar) continue;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            bool sort = d < close;
            if (d > treeFar || (!(d < shadowRange) && !GeometryUtility.TestPlanesAABB(planes, f.bounds))) continue;
            float part = Mathf.Lerp(1f, 0.4f, (d / treeFar - 0.3f) / 0.7f);
            for (int k = 0; k < f.trees.Length; k++)
            {
                Matrix4x4[] a = f.trees[k];
                if (a == null) continue;
                Tree kind = trees[k];
                int last = kind.lods.Length - 1;
                float cull = Mathf.Min(treeFar, kind.cullDistance < 2000f ? kind.cullDistance * distanceScale : treeFar);
                if (d > cull) continue;
                if (!sort)
                {
                    AddTrees(k, last * 2, a, Mathf.CeilToInt(a.Length * part), cam);
                    continue;
                }
                for (int i = 0; i < a.Length; i++)
                {
                    float x = a[i].m03 - eye.x, y = a[i].m13 - eye.y, z = a[i].m23 - eye.z, away = Mathf.Sqrt(x * x + y * y + z * z);
                    if (away > cull) continue;
                    bool shadow = away < shadowRange;
                    if (!Visible(new Vector3(a[i].m03, a[i].m13 + 9f * a[i].m11, a[i].m23), 13f * a[i].m11 + (shadow ? 14f : 0f))) continue;
                    int l = 0;
                    while (l < last && away > kind.lods[l].untilDistance * distanceScale) l++;
                    int slot = k * 8 + l * 2 + (shadow ? 1 : 0);
                    if (wood[slot] == null) wood[slot] = new Matrix4x4[BatchSize];
                    wood[slot][woodFill[slot]++] = away < 45f && kind.cullDistance < 2000f ? Lean(a[i], ((long)c << 32) | ((long)k << 26) | (uint)i) : a[i];
                    if (woodFill[slot] == BatchSize) FlushForest(slot, cam);
                }
            }
        }
        for (int i = 0; i < trees.Count * 8; i++) FlushForest(i, cam);
    }

    class Bent { public float angle, speed; public Vector3 axis; public int frame; }
    readonly Dictionary<long, Bent> bent = new Dictionary<long, Bent>();

    /// Young trees are pushed over by whoever goes through them and swing back.
    Matrix4x4 Lean(Matrix4x4 m, long id)
    {
        Vector3 root = new Vector3(m.m03, m.m13, m.m23);
        float want = 0f;
        Vector3 away = Vector3.zero;
        for (int i = 0; i < NamcheGrass.Pushing; i++)
        {
            Vector4 p = NamcheGrass.Pushers[i];
            Vector3 d = new Vector3(root.x - p.x, 0, root.z - p.z);
            float f = Mathf.Clamp01(1.5f - d.magnitude / p.w);
            if (f <= want || Mathf.Abs(root.y - p.y) > 2f) continue;
            want = f;
            away = d;
        }
        Bent b;
        bool known = bent.TryGetValue(id, out b);
        if (!known && want <= 0f) return m;
        if (!known) bent[id] = b = new Bent();
        if (want > 0f && away.sqrMagnitude > 0.0001f) b.axis = Vector3.Cross(Vector3.up, away.normalized);
        if (b.frame != Time.frameCount && Time.deltaTime > 0f)
        {
            b.frame = Time.frameCount;
            float left = Mathf.Min(Time.deltaTime, 0.1f);
            while (left > 0f)                                                        // small steps: the same swing at 30 and at 120 frames a second
            {
                float dt = Mathf.Min(left, 0.008f);
                left -= dt;
                b.speed += ((want * 78f - b.angle) * (want > 0f ? 160f : 42f) - b.speed * (want > 0f ? 18f : 2.6f)) * dt;
                b.angle += b.speed * dt;
            }
            if (want <= 0f && Mathf.Abs(b.angle) < 0.2f && Mathf.Abs(b.speed) < 1f) { bent.Remove(id); return m; }
        }
        return Matrix4x4.Translate(root) * Matrix4x4.Rotate(Quaternion.AngleAxis(b.angle, b.axis)) * Matrix4x4.Translate(-root) * m;
    }

    void AddTrees(int k, int level, Matrix4x4[] a, int n, Camera cam)
    {
        int slot = k * 8 + level, at = 0;
        if (wood[slot] == null) wood[slot] = new Matrix4x4[BatchSize];
        while (at < n)
        {
            int take = Mathf.Min(n - at, BatchSize - woodFill[slot]);
            Array.Copy(a, at, wood[slot], woodFill[slot], take);
            woodFill[slot] += take;
            at += take;
            if (woodFill[slot] == BatchSize) FlushForest(slot, cam);
        }
    }

    void FlushForest(int slot, Camera cam)
    {
        int n = woodFill[slot];
        if (n == 0) return;
        woodFill[slot] = 0;
        Lod lod = trees[slot / 8].lods[slot % 8 / 2];
        int subs = Mathf.Min(lod.mesh.subMeshCount, lod.materials.Length);
        for (int s = 0; s < subs; s++)
            Graphics.DrawMeshInstanced(lod.mesh, s, lod.materials[s], wood[slot], n, null, slot % 2 == 1 ? ShadowCastingMode.On : ShadowCastingMode.Off, true, gameObject.layer, cam);
    }

    static float Outside(float p, float lo, float hi) { return p < lo ? lo - p : p > hi ? p - hi : 0f; }

    void DrawFor(ScriptableRenderContext context, Camera cam)
    {
        if (cells == null || cells.Length != kinds.Count) return;
        if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        Vector3 eye = cam.transform.position;
        Shader.SetGlobalFloat("_NamcheFar", 65f * distanceScale);
        DrawForest(cam, eye);
        for (int k = 0; k < kinds.Count; k++)
        {
            Kind kind = kinds[k];
            float cull = kind.cullDistance * distanceScale;
            List<Cell> list = cells[k];
            if (list.Count == 0) continue;
            for (int c = 0; c < list.Count; c++)
            {
                Cell cell = list[c];
                float dx = Outside(eye.x, cell.min.x, cell.max.x);
                if (dx > cull) continue;
                float dz = Outside(eye.z, cell.min.z, cell.max.z);
                if (dz > cull) continue;
                float dy = Outside(eye.y, cell.min.y, cell.max.y), d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                if (d > cull) continue;
                bool shadow = kind.castShadows && d < shadowRange;
                if (!(shadow && d < 30f) && !GeometryUtility.TestPlanesAABB(planes, cell.bounds)) continue;
                int l = 0;
                while (l < kind.lods.Length - 1 && d > kind.lods[l].untilDistance * distanceScale) l++;
                int n = cell.all.Length;
                if (!kind.solid) n = Mathf.CeilToInt(n * Mathf.Lerp(1f, 0.3f, (d / cull - 0.35f) / 0.65f));   // thin out plants towards the edge
                Pack(kind, l * 2 + (shadow ? 1 : 0), cell.all, n, cam);
            }
            for (int s = 0; s < kind.lods.Length * 2; s++) Flush(kind, s, cam);   // every detail level, with and without a shadow
        }
    }

    readonly Matrix4x4[][] buffer = new Matrix4x4[12][];
    readonly int[] fill = new int[12];

    // neighbouring cells share draw calls: far fewer calls than one per cell
    void Pack(Kind kind, int slot, Matrix4x4[] from, int n, Camera cam)
    {
        if (buffer[slot] == null) buffer[slot] = new Matrix4x4[BatchSize];
        int at = 0;
        while (at < n)
        {
            int take = Mathf.Min(n - at, BatchSize - fill[slot]);
            Array.Copy(from, at, buffer[slot], fill[slot], take);
            fill[slot] += take;
            at += take;
            if (fill[slot] == BatchSize) Flush(kind, slot, cam);
        }
    }

    void Flush(Kind kind, int slot, Camera cam)
    {
        int n = fill[slot];
        if (n == 0) return;
        fill[slot] = 0;
        Lod lod = kind.lods[slot / 2];
        int subs = Mathf.Min(lod.mesh.subMeshCount, lod.materials.Length);
        for (int s = 0; s < subs; s++)
            Graphics.DrawMeshInstanced(lod.mesh, s, lod.materials[s], buffer[slot], n, null, slot % 2 == 1 ? ShadowCastingMode.On : ShadowCastingMode.Off, true, gameObject.layer, cam);
    }

    void Update()
    {
        if (!Application.isPlaying || cells == null || Time.time < nextColliderUpdate || Camera.main == null) return;
        nextColliderUpdate = Time.time + 0.4f;
        Vector3 eye = Camera.main.transform.position;
        int used = 0;
        for (int k = 0; k < kinds.Count && k < cells.Length; k++)
        {
            if (!kinds[k].solid) continue;
            Mesh mesh = kinds[k].collision;
            if (mesh == null) continue;
            float reach = colliderRadius + mesh.bounds.extents.magnitude;
            foreach (Cell cell in cells[k])
            {
                if (cell.bounds.SqrDistance(eye) > colliderRadius * colliderRadius) continue;
                    foreach (Matrix4x4 m in cell.all)
                    {
                        Vector3 p = new Vector3(m.m03, m.m13, m.m23);
                        if ((p - eye).sqrMagnitude > reach * reach || mesh.bounds.size.y * m.GetColumn(0).magnitude < 0.5f) continue;      // little stones never stop a wheel
                        if (used == pool.Count)
                        {
                            GameObject g = new GameObject("RockCollider");
                            g.transform.SetParent(transform, false);
                            pool.Add(g.AddComponent<MeshCollider>());
                        }
                        MeshCollider mc = pool[used++];
                        Transform t = mc.transform;
                        if (mc.enabled && mc.sharedMesh == mesh && t.position == p) continue;
                        t.position = p;
                        t.rotation = m.rotation;
                        t.localScale = Vector3.one * m.GetColumn(0).magnitude;
                        if (mc.sharedMesh != mesh) mc.sharedMesh = mesh;
                        mc.enabled = true;
                    }
            }
        }
        for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
    }
}
