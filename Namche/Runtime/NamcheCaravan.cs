using UnityEngine;

/// A train of yaks, dzo or mules led along one of the generated roads, there and back, with bells and hooves.
/// Far from the climber it ticks a few times a second and stays silent.
public class NamcheCaravan : MonoBehaviour
{
    [SerializeField] private Vector3[] route = new Vector3[0];
    [SerializeField] private Transform[] animals = new Transform[0];
    [SerializeField] private float speed = 1.1f, gap = 3.4f;
    float[] along;
    float at, wait, tick, total, phase;
    int dir = 1;
    AudioSource bell;
    Transform player;

    public void Setup(Vector3[] path, Transform[] herd, float pace) { route = path; animals = herd; speed = pace; }

    void Start()
    {
        if (route.Length < 2 || animals.Length == 0) { enabled = false; return; }
        along = new float[route.Length];
        for (int i = 1; i < route.Length; i++) along[i] = along[i - 1] + Vector3.Distance(route[i - 1], route[i]);
        total = along[along.Length - 1];
        at = Random.value * total;
        phase = Random.value * 10f;
        bell = NamcheSounds.Loop(animals[0].gameObject, "YakBell_" + Random.Range(0, 3), 4f, 70f);
        NamchePlayer p = FindAnyObjectByType<NamchePlayer>();
        if (p != null) player = p.transform;
    }

    Vector3 Point(float s, out Vector3 fwd)
    {
        s = Mathf.Clamp(s, 0f, total);
        int i = 1;
        while (i < along.Length - 1 && along[i] < s) i++;
        float t = Mathf.InverseLerp(along[i - 1], along[i], s);
        fwd = (route[i] - route[i - 1]).normalized;
        return Vector3.Lerp(route[i - 1], route[i], t);
    }

    void Update()
    {
        float d2 = player != null ? (player.position - animals[0].position).sqrMagnitude : 0f;
        bool near = d2 < 250f * 250f;
        tick += Time.deltaTime;
        if (!near && tick < 0.5f) return;
        float dt = tick;
        tick = 0f;
        if (bell != null) NamcheSounds.Fade(bell, near && wait <= 0f ? 0.5f : 0f, 1f);
        if (wait > 0f) { wait -= dt; return; }
        at += dir * speed * dt;
        if (at > total || at < 0f) { dir = -dir; at = Mathf.Clamp(at, 0f, total); wait = 40f + Random.value * 80f; }
        phase += dt * speed * 1.8f;
        for (int k = 0; k < animals.Length; k++)
        {
            Vector3 f;
            Vector3 p = Point(at - dir * k * gap, out f);
            f *= dir;
            f.y = 0f;
            float bob = near ? Mathf.Abs(Mathf.Sin(phase * Mathf.PI + k)) * 0.05f : 0f;
            animals[k].position = p + Vector3.up * bob;
            if (f.sqrMagnitude > 1e-4f) animals[k].rotation = Quaternion.Slerp(animals[k].rotation, Quaternion.LookRotation(f) * Quaternion.Euler(0f, Mathf.Sin(phase + k) * 3f, 0f), near ? 1f - Mathf.Exp(-4f * dt) : 1f);
        }
        if (near && d2 < 40f * 40f && Mathf.Repeat(phase, 1f) < dt * speed * 1.8f) NamcheSounds.Any("Hoof", 3, animals[0].position, 0.5f);
    }
}
