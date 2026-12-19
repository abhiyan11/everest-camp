using UnityEngine;

/// A crate, barrel or rock with real physics. Crates break into planks when they are hit hard.
[RequireComponent(typeof(Rigidbody))]
public class NamcheBreakable : MonoBehaviour
{
    public bool breaks = true;
    public float strength = 3.2f;            // how sudden a knock it can take, in metres per second
    public Material planks;
    public Vector3 size = new Vector3(0.8f, 0.8f, 0.8f);

    static float lastSound;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Forget() { lastSound = 0f; }   // Time.time starts again at 0 in every Play run
    Vector3 before;
    Rigidbody rb;
    bool broken;

    void Awake() { rb = GetComponent<Rigidbody>(); }
    void FixedUpdate() { if (!rb.IsSleeping()) before = rb.GetPointVelocity(rb.worldCenterOfMass); }

    /// A dull thud with a little crackle, made from numbers so that no sound file is needed.
    public static AudioClip Thud(string name, float length, float pitch, float crackle, int seed)
    {
        const int rate = 22050;
        float[] d = new float[(int)(rate * length)];
        System.Random r = new System.Random(seed);
        float low = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / rate, n = (float)r.NextDouble() * 2f - 1f;
            low = Mathf.Lerp(low, n, 0.18f);
            float body = Mathf.Sin(t * pitch * 6.283f * (1f + Mathf.Exp(-t * 30f))) * Mathf.Exp(-t * 13f);
            float bits = r.NextDouble() < 0.02 * crackle ? n : 0f;
            d[i] = Mathf.Clamp(body * 0.8f + low * 1.6f * Mathf.Exp(-t * 11f) + n * crackle * 0.35f * Mathf.Exp(-t * 16f) + bits * Mathf.Exp(-t * 5f), -1f, 1f) * 0.85f;
        }
        AudioClip c = AudioClip.Create(name, d.Length, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }

    void OnCollisionEnter(Collision c)
    {
        if (broken) return;
        float hit = Mathf.Max(c.impulse.magnitude / rb.mass, c.rigidbody != null && c.rigidbody.mass > rb.mass ? Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(0).normal)) * 0.7f : 0f);
        if (hit < 1f || Time.timeSinceLevelLoad < 3f) return;                         // let the stacks settle first
        if (Time.time > lastSound + 0.06f)
        {
            lastSound = Time.time;
            NamcheSounds.Play("Knock", transform.position, Mathf.Clamp01(hit / 8f), Random.Range(0.85f, 1.15f), 4f);
        }
        if (breaks && hit > strength) Break(c.relativeVelocity);
    }

    public void Break(Vector3 push)
    {
        if (broken) return;
        broken = true;
        NamcheSounds.Play("Wood_Break", transform.position, 0.9f, Random.Range(0.85f, 1.15f), 5f, 90f);
        Vector3 s = size;
        for (int i = 0; i < 9; i++)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Plank";
            g.layer = NamchePlayer.ActorLayer;
            bool flat = i % 2 == 0;
            g.transform.localScale = new Vector3(s.x * Random.Range(0.6f, 0.95f), 0.03f, s.z * Random.Range(0.14f, 0.2f));
            Vector3 at = new Vector3(Random.Range(-0.3f, 0.3f) * s.x, ((i / 3) - 1) * 0.33f * s.y, Random.Range(-0.35f, 0.35f) * s.z);
            g.transform.SetPositionAndRotation(transform.TransformPoint(Vector3.Scale(at, new Vector3(1f / transform.lossyScale.x, 1f / transform.lossyScale.y, 1f / transform.lossyScale.z))), transform.rotation * Quaternion.Euler(Random.Range(-40f, 40f), flat ? 0f : 90f, Random.Range(-40f, 40f)));
            if (planks != null) g.GetComponent<MeshRenderer>().sharedMaterial = planks;
            Rigidbody b = g.AddComponent<Rigidbody>();
            b.mass = 1.2f;
            b.AddForce(before + Vector3.ClampMagnitude(push, 14f) * Random.Range(0.1f, 0.4f) + Random.insideUnitSphere * 2f + Vector3.up * 1.5f, ForceMode.VelocityChange);
            b.AddTorque(Random.insideUnitSphere * 9f, ForceMode.VelocityChange);
            Destroy(g, Random.Range(9f, 14f));
        }
        Destroy(gameObject);
    }
}
