using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Small living things that cost almost nothing: cloud shadows sliding over the mountains, birds circling, and dust in the light.
public class NamcheNature : MonoBehaviour
{
    public Light sun;
    public Material birdMaterial, dustMaterial;
    public Vector2 wind = new Vector2(11f, 4f);
    public int birds = 16;

    UniversalAdditionalLightData cookie;
    Transform[] bird;
    float[] seed;
    Transform dust;
    Vector3 home;
    Vector2 slide;

    void Start()
    {
        if (sun != null && sun.cookie != null) cookie = sun.GetUniversalAdditionalLightData();
        if (birdMaterial != null)
        {
            Mesh m = new Mesh();
            m.name = "Bird";
            m.vertices = new[] { new Vector3(0, 0, 0.42f), new Vector3(0, 0, -0.38f), new Vector3(-0.62f, 0.22f, 0.04f), new Vector3(-1.25f, 0.30f, -0.22f), new Vector3(0.62f, 0.22f, 0.04f), new Vector3(1.25f, 0.30f, -0.22f), new Vector3(0, -0.05f, -0.10f) };
            m.triangles = new[] { 0, 6, 2, 2, 6, 3, 0, 4, 6, 4, 5, 6, 0, 1, 6, 0, 6, 1, 2, 3, 6, 4, 6, 5 };
            m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 3f);
            bird = new Transform[birds];
            seed = new float[birds];
            for (int i = 0; i < birds; i++)
            {
                GameObject g = new GameObject("Bird");
                g.transform.SetParent(transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = m;
                MeshRenderer r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = birdMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                bird[i] = g.transform;
                seed[i] = Random.value * 100f;
            }
        }
        if (dustMaterial != null) dust = Dust();
    }

    Transform Dust()
    {
        GameObject g = new GameObject("Dust in the air");
        g.transform.SetParent(transform, false);
        ParticleSystem p = g.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule m = p.main;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
        m.startSpeed = 0.12f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
        m.startColor = new Color(1f, 0.96f, 0.84f, 0.75f);
        m.maxParticles = 110;
        ParticleSystem.EmissionModule e = p.emission;
        e.rateOverTime = 15f;
        ParticleSystem.ShapeModule s = p.shape;
        s.shapeType = ParticleSystemShapeType.Box;
        s.scale = new Vector3(16f, 5f, 16f);
        ParticleSystem.NoiseModule n = p.noise;
        n.enabled = true;
        n.strength = 0.35f;
        n.frequency = 0.35f;
        ParticleSystem.ColorOverLifetimeModule c = p.colorOverLifetime;
        c.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        c.color = gr;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = dustMaterial;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return g.transform;
    }

    void LateUpdate()
    {
        if (cookie != null)                                                   // the weather turns the wind, so move by it instead of jumping
        {
            slide += wind * Time.deltaTime;
            slide = new Vector2(Mathf.Repeat(slide.x, cookie.lightCookieSize.x), Mathf.Repeat(slide.y, cookie.lightCookieSize.y));
            cookie.lightCookieOffset = slide;
        }
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 eye = cam.transform.position;
        if (dust != null) dust.position = eye + cam.transform.forward * 6f;
        if (bird == null) return;
        if ((eye - home).sqrMagnitude > 260f * 260f) home = eye;             // the flock follows when you travel far
        for (int i = 0; i < bird.Length; i++)
        {
            float s = seed[i], flock = i < bird.Length / 2 ? 0f : 1f, r = 70f + flock * 75f + 14f * Mathf.Sin(s * 7f), w = Time.time * (9.5f + flock) / r * (flock > 0f ? -1f : 1f) + i * 0.13f + flock * 2f;
            Vector3 c = home + new Vector3(flock * 60f - 30f, 34f + flock * 26f, flock * 50f);
            Vector3 p = c + new Vector3(Mathf.Cos(w) * r, 5f * Mathf.Sin(w * 2f + s) + Mathf.Sin(s) * 5f, Mathf.Sin(w) * r * 0.8f);
            Vector3 d = new Vector3(-Mathf.Sin(w) * r, 0f, Mathf.Cos(w) * r * 0.8f) * (flock > 0f ? -1f : 1f);
            bool glide = Mathf.Sin(Time.time * 0.45f + s) > 0.1f;
            bird[i].SetPositionAndRotation(p, Quaternion.LookRotation(d) * Quaternion.Euler(0, 0, flock > 0f ? -18f : 18f));
            bird[i].localScale = new Vector3(1f, glide ? 0.5f : 1.5f * Mathf.Sin(Time.time * 8f + s * 5f), 1f);
        }
    }
}
