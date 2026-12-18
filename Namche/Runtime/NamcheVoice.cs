using UnityEngine;

/// What you hear around the climber: his steps on every kind of ground, his breath, the wind, water, birds and temple bells.
public class NamcheVoice : MonoBehaviour
{
    public NamchePlayer player;
    public Vector3[] bells = new Vector3[0];

    AudioSource breath, calm, wind, river;
    float nextBird, nextBell, nextLook, water, height, forest;
    Transform ear;

    void Start()
    {
        breath = NamcheSounds.Loop(gameObject, "Breath_Hard", 3f, 25f, 0.6f);
        calm = NamcheSounds.Loop(gameObject, "Breath_Calm", 3f, 25f, 0.6f);
        wind = NamcheSounds.Loop(gameObject, "Wind", 1f, 10f, 0f);
        river = NamcheSounds.Loop(gameObject, "River", 1f, 10f, 0f);
        player.body.step = Step;
        nextBird = Time.time + 4f;
        nextBell = Time.time + 12f;
    }

    static string Ground(Vector3 p, out float trees)
    {
        trees = 0f;
        RaycastHit h;
        if (!Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out h, 2.5f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)) return "Grass";
        Terrain t = h.collider.GetComponent<Terrain>();
        if (t == null)
        {
            Renderer r = h.collider.GetComponentInParent<Renderer>();
            string n = (h.collider.name + (r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
            return n.Contains("wood") || n.Contains("deck") || n.Contains("crate") || n.Contains("bridge") || n.Contains("plank") ? "Wood" : "Stone";
        }
        TerrainData d = t.terrainData;
        Vector3 q = h.point - t.transform.position;
        int x = Mathf.Clamp((int)(q.x / d.size.x * d.alphamapWidth), 0, d.alphamapWidth - 1), z = Mathf.Clamp((int)(q.z / d.size.z * d.alphamapHeight), 0, d.alphamapHeight - 1);
        float[,,] a = d.GetAlphamaps(x, z, 1, 1);
        int best = 0;
        for (int i = 0; i < a.GetLength(2); i++)
        {
            if (a[0, 0, i] > a[0, 0, best]) best = i;
            string l = d.terrainLayers[i] != null ? d.terrainLayers[i].name : "";
            if (l == "forest" || l == "autumn") trees += a[0, 0, i];
        }
        switch (d.terrainLayers[best] != null ? d.terrainLayers[best].name : "")
        {
            case "snow": return "Snow";
            case "rock": return "Stone";
            case "scree": case "riverbed": case "path": return "Gravel";
            default: return "Grass";
        }
    }

    void Step(float speed)
    {
        Vector3 p = player.transform.position;
        if (speed < 0f) { NamcheSounds.Any("Water", 3, p + Vector3.up * 1.3f, 0.5f); return; }
        float y, loud = Mathf.Lerp(0.28f, 0.75f, speed / 6f);
        if (NamchePlayer.Water(p, out y) && y > p.y + 0.06f) { NamcheSounds.Any("Water", 3, p, loud); return; }
        NamcheSounds.Any("Step_" + Ground(p, out forest), 4, p, loud);
        if (speed > 3f && Random.value < 0.35f) NamcheSounds.Any("Cloth", 2, p + Vector3.up, 0.22f);
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;
        if (ear == null) { if (player.cam == null) return; ear = player.cam.transform; }
        float tired = 1f - player.Stamina;
        bool dry = !player.Down && !NamcheLoading.Active;
        NamcheSounds.Fade(breath, dry ? Mathf.Clamp01((tired - 0.35f) * 1.4f) * 0.75f : 0f, 0.86f + tired * 0.28f, 3f);
        NamcheSounds.Fade(calm, dry && tired < 0.4f && player.riding == null ? 0.13f : 0f, 1f, 1.5f);

        if (Time.time > nextLook)                                    // how close is the water, and how high are we
        {
            nextLook = Time.time + 0.4f;
            Vector3 e = ear.position;
            float y, near = 999f;
            for (int i = 0; i < 17; i++)
            {
                float r = i == 0 ? 0f : i < 9 ? 14f : 38f;
                Vector3 q = e + Quaternion.Euler(0, i * 45f, 0) * Vector3.forward * r;
                if (NamchePlayer.Water(q, out y)) near = Mathf.Min(near, r + Mathf.Abs(e.y - y));
            }
            water = Mathf.Clamp01(1f - near / 55f);
            RaycastHit h;
            height = Physics.Raycast(e, Vector3.down, out h, 400f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore) ? h.distance : 400f;
            if (player.riding != null || NamcheLoading.Active) { float t; Ground(e - Vector3.up * Mathf.Max(0f, height - 1f), out t); forest = t; }
        }
        float ride = player.riding != null ? player.riding.Speed : 0f, high = Mathf.Clamp01((ear.position.y - 400f) / 900f);
        NamcheSounds.Fade(wind, Mathf.Clamp01(0.16f + 0.30f * high + ride * 0.020f + Mathf.Clamp01(height / 200f) * 0.3f), 0.9f + ride * 0.012f + high * 0.1f, 1.5f);
        NamcheSounds.Fade(river, water * water * 0.6f, 1f, 1.5f);
        if (Time.time > nextBird)
        {
            nextBird = Time.time + Random.Range(3f, 11f) * (forest > 0.4f ? 0.6f : 1.4f);
            Vector3 at = ear.position + Quaternion.Euler(0, Random.Range(0, 360), 0) * new Vector3(0, Random.Range(3f, 9f), Random.Range(12f, 34f));
            if (ear.position.y < 1100f && height < 60f) NamcheSounds.Play("Bird_" + Random.Range(0, 4), at, 0.35f, Random.Range(0.9f, 1.12f), 14f, 90f);
        }
        if (Time.time > nextBell)
        {
            nextBell = Time.time + Random.Range(16f, 34f);
            foreach (Vector3 b in bells) if ((b - ear.position).sqrMagnitude < 160f * 160f) NamcheSounds.Play("Bell", b, 0.5f, 1f, 25f, 200f);
        }
    }
}
