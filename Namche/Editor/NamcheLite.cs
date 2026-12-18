using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Makes light versions of heavy models for the distance, so the game stays fast.
public static partial class NamcheSetup
{
    class Soup
    {
        public List<Vector3> pos = new List<Vector3>(), nor = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>();
        public List<int> tri = new List<int>();
    }

    static bool IsLeaf(Material m) { return m != null && m.shader != null && m.shader.name == "Namche/Foliage"; }

    /// target: about how many triangles the result may have. tree: leaves grow in all directions, otherwise only sideways.
    static Part Lite(Part from, int target, string name, bool tree)
    {
        Mesh src = from.mesh;
        int subs = src.subMeshCount, total = 0;
        for (int s = 0; s < subs; s++) total += (int)src.GetIndexCount(s) / 3;
        if (total <= target * 1.3f) return from;
        Vector3[] pos, nor;
        Vector2[] uv;
        List<int[]> tris = new List<int[]>();
        using (Mesh.MeshDataArray all = MeshUtility.AcquireReadOnlyMeshData(src))
        {
            Mesh.MeshData d = all[0];
            using (NativeArray<Vector3> p = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp))
            using (NativeArray<Vector3> n = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp))
            using (NativeArray<Vector2> t = new NativeArray<Vector2>(d.vertexCount, Allocator.Temp))
            {
                d.GetVertices(p);
                if (d.HasVertexAttribute(VertexAttribute.Normal)) d.GetNormals(n);
                if (d.HasVertexAttribute(VertexAttribute.TexCoord0)) d.GetUVs(0, t);
                pos = p.ToArray(); nor = n.ToArray(); uv = t.ToArray();
            }
            for (int s = 0; s < subs; s++)
                using (NativeArray<int> i = new NativeArray<int>(d.GetSubMesh(s).indexCount, Allocator.Temp)) { d.GetIndices(i, s); tris.Add(i.ToArray()); }
        }
        List<Vector3> op = new List<Vector3>(), on = new List<Vector3>();
        List<Vector2> ou = new List<Vector2>();
        List<int[]> ot = new List<int[]>();
        for (int s = 0; s < subs; s++)
        {
            int count = tris[s].Length / 3, want = Mathf.Max(12, Mathf.RoundToInt((float)target * count / total));
            bool leaf = IsLeaf(from.mats[Mathf.Min(s, from.mats.Length - 1)]);
            Soup o = (leaf ? Fewer(pos, nor, uv, tris[s], want, tree) : null) ?? Cluster(pos, nor, uv, tris[s], want);
            int[] t = o.tri.ToArray();
            for (int i = 0; i < t.Length; i++) t[i] += op.Count;
            op.AddRange(o.pos); on.AddRange(o.nor); ou.AddRange(o.uv);
            ot.Add(t);
        }
        Mesh m = new Mesh();
        m.name = name;
        if (op.Count > 65000) m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(op);
        m.SetNormals(on);
        m.SetUVs(0, ou);
        m.subMeshCount = subs;
        for (int s = 0; s < subs; s++) m.SetTriangles(ot[s], s);
        m.RecalculateTangents();
        m.RecalculateBounds();
        MeshUtility.Optimize(m);
        Part r = new Part();
        r.mesh = Save(m, Gen + "/Lite/" + name + ".asset");
        r.mats = from.mats;
        r.local = from.local;
        return r;
    }

    static int Top(int[] up, int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }

    /// Keeps some of the leaves or blades and makes them a little bigger. Null when the leaves are not separate pieces.
    static Soup Fewer(Vector3[] pos, Vector3[] nor, Vector2[] uv, int[] tri, int want, bool tree)
    {
        int[] up = new int[pos.Length];
        for (int i = 0; i < up.Length; i++) up[i] = i;
        Dictionary<Vector3Int, int> weld = new Dictionary<Vector3Int, int>();
        foreach (int i in tri)
        {
            Vector3Int k = Vector3Int.RoundToInt(pos[i] * 20000f);
            int j;
            if (weld.TryGetValue(k, out j)) up[Top(up, i)] = Top(up, j); else weld[k] = i;
        }
        for (int i = 0; i < tri.Length; i += 3) { up[Top(up, tri[i])] = Top(up, tri[i + 1]); up[Top(up, tri[i + 1])] = Top(up, tri[i + 2]); }
        Dictionary<int, List<int>> pieces = new Dictionary<int, List<int>>();
        for (int i = 0; i < tri.Length; i += 3)
        {
            int r = Top(up, tri[i]);
            List<int> l;
            if (!pieces.TryGetValue(r, out l)) pieces[r] = l = new List<int>();
            l.Add(tri[i]); l.Add(tri[i + 1]); l.Add(tri[i + 2]);
        }
        if (pieces.Count * want < 8 * tri.Length / 3) return null;      // fewer than eight pieces would be left
        List<List<int>> order = new List<List<int>>(pieces.Values);
        System.Random rnd = new System.Random(7);
        for (int i = order.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); List<int> t = order[i]; order[i] = order[j]; order[j] = t; }
        int kept = 0, n = 0;
        while (n < order.Count && kept < want) kept += order[n++].Count / 3;
        float grow = Mathf.Min(Mathf.Sqrt(tri.Length / 3f / kept), tree ? 2.0f : 2.4f);
        Vector3 scale = tree ? Vector3.one * grow : new Vector3(grow, 1f, grow);
        Soup o = new Soup();
        for (int k = 0; k < n; k++)
        {
            Vector3 mid = Vector3.zero;
            foreach (int i in order[k]) mid += pos[i];
            mid /= order[k].Count;
            Dictionary<int, int> map = new Dictionary<int, int>();
            foreach (int i in order[k])
            {
                int j;
                if (!map.TryGetValue(i, out j))
                {
                    map[i] = j = o.pos.Count;
                    o.pos.Add(mid + Vector3.Scale(pos[i] - mid, scale));
                    o.nor.Add(nor[i]);
                    o.uv.Add(uv[i]);
                }
                o.tri.Add(j);
            }
        }
        return o;
    }

    /// Merges nearby points until the surface is simple enough. Good for rocks and bark.
    static Soup Cluster(Vector3[] pos, Vector3[] nor, Vector2[] uv, int[] tri, int want)
    {
        Bounds b = new Bounds(pos[tri[0]], Vector3.zero);
        foreach (int i in tri) b.Encapsulate(pos[i]);
        float lo = b.size.magnitude / 400f, hi = b.size.magnitude / 2f;
        Soup best = null;
        for (int step = 0; step < 9; step++)
        {
            float size = Mathf.Sqrt(lo * hi);
            Soup o = new Soup();
            Dictionary<Vector3Int, int> cell = new Dictionary<Vector3Int, int>();
            List<int> n = new List<int>();
            int[] to = new int[pos.Length];
            for (int i = 0; i < to.Length; i++) to[i] = -1;
            foreach (int i in tri)
            {
                if (to[i] >= 0) continue;
                Vector3Int k = Vector3Int.FloorToInt((pos[i] - b.min) / size);
                int j;
                if (!cell.TryGetValue(k, out j)) { cell[k] = j = o.pos.Count; o.pos.Add(Vector3.zero); o.nor.Add(Vector3.zero); o.uv.Add(uv[i]); n.Add(0); }
                o.pos[j] += pos[i]; o.nor[j] += nor[i]; n[j]++;
                to[i] = j;
            }
            for (int j = 0; j < n.Count; j++) { o.pos[j] /= n[j]; o.nor[j] = o.nor[j].sqrMagnitude > 1e-6f ? o.nor[j].normalized : Vector3.up; }
            HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
            for (int i = 0; i < tri.Length; i += 3)
            {
                int x = to[tri[i]], y = to[tri[i + 1]], z = to[tri[i + 2]];
                if (x == y || y == z || x == z) continue;
                while (x > y || x > z) { int t = x; x = y; y = z; z = t; }           // same triangle, same order
                if (!seen.Add(new Vector3Int(x, y, z))) continue;
                o.tri.Add(x); o.tri.Add(y); o.tri.Add(z);
            }
            if (o.tri.Count / 3 > want) lo = size; else { hi = size; if (o.tri.Count > 0) best = o; }
            if (best == null && step == 8) best = o;
        }
        return best;
    }

    /// Replaces the detail levels of one model with ones that suit a game: full detail close by, light versions further away.
    static void LightLevels(Model d, List<Part> parts)
    {
        if (parts.Count == 0) return;
        if (d.kind == "tree")
        {
            bool sapling = d.name.Contains("Sapling");
            Part card = sapling ? null : parts[parts.Count - 1], mid = parts[1], low = parts[2];
            parts.Clear();
            parts.Add(mid);
            parts.Add(Lite(low, sapling ? 9000 : 22000, d.name + "_Mid", true));
            parts.Add(Lite(low, sapling ? 2200 : 6000, d.name + "_Far", true));
            if (card != null) parts.Add(card);
        }
        else if (d.kind == "nature")
        {
            Part last = parts[parts.Count - 1];
            if (Has(d.name, "Grass", "Daisy", "Flower", "Dandelion", "Fern")) { parts.Add(Lite(last, 600, d.name + "_Mid", false)); parts.Add(Lite(last, 170, d.name + "_Far", false)); }
            else if (Has(d.name, "Shrub")) parts.Add(Lite(last, 450, d.name + "_Far", true));
            else if (Has(d.name, "SmallRock")) parts.Add(Lite(last, 160, d.name + "_Far", false));
            else if (Has(d.name, "Cliff", "Slab")) parts.Add(Lite(last, 1800, d.name + "_Far", false));
            else parts.Add(Lite(last, 500, d.name + "_Far", false));
        }
    }
}
