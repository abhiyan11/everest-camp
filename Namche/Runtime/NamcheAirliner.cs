using UnityEngine;

/// Brings the mountain plane to life: the propellers spin up when the engines run, a soft disc takes over from the blades at speed,
/// and the red beacon and the white wingtip strobes flash while it is on the move.
public class NamcheAirliner : MonoBehaviour
{
    public Transform[] props = new Transform[0];
    public Renderer[] blades = new Renderer[0], discs = new Renderer[0];
    public Renderer beacon;
    public Renderer[] strobes = new Renderer[0];
    [Tooltip("Turns a second at full power.")] public float fullRps = 26f;

    public Transform body;                                               // everything you see: it rides on the springs of the wheels
    float rps, idle, dip, dipV, heave, heaveV, bank, was;
    float lastYaw;
    Vector3 last;
    MaterialPropertyBlock block;
    static readonly int Base = Shader.PropertyToID("_BaseColor"), Glow = Shader.PropertyToID("_EmissionColor");

    void Start() { last = transform.position; block = new MaterialPropertyBlock(); }

    bool EnginesOn()
    {
        KhumbuFlight f = KhumbuFlight.Main;
        if (f == null) return false;
        KhumbuFlight.Phase p = f.State;
        return p != KhumbuFlight.Phase.Parked && p != KhumbuFlight.Phase.Delayed && p != KhumbuFlight.Phase.Unload;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float speed = (transform.position - last).magnitude / dt;
        last = transform.position;
        bool on = EnginesOn() || speed > 0.6f;
        if (body != null)                                                    // nose down under the brakes, a shiver from the props, bumps on the strip, a lean in the turns
        {
            float push = Mathf.Clamp((speed - was) / dt, -9f, 9f), yaw = transform.eulerAngles.y, turn = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            lastYaw = yaw;
            RaycastHit g;
            bool rolling = Physics.Raycast(transform.position + Vector3.up * 1.5f, Vector3.down, out g, 2.6f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore) || speed < 1f;
            float rough = rolling ? Mathf.Clamp01(speed / 22f) : 0f, n = Time.time * (6f + speed * 0.35f);
            dipV += ((-push * 0.35f + (Mathf.PerlinNoise(n, 3.1f) - 0.5f) * 1.6f * rough - dip) * 60f - dipV * 7f) * dt;
            dip = Mathf.Clamp(dip + dipV * dt, -4f, 4f);
            heaveV += (((Mathf.PerlinNoise(7.7f, n) - 0.5f) * 0.05f * rough - heave) * 120f - heaveV * 9f) * dt;
            heave = Mathf.Clamp(heave + heaveV * dt, -0.05f, 0.06f);
            bank = Mathf.Lerp(bank, Mathf.Clamp(turn * (rolling ? 0.05f : -0.9f), -24f, 24f), 1f - Mathf.Exp(-2f * dt));
            float shiver = idle * 0.05f;
            body.localPosition = new Vector3(0f, heave + Mathf.Sin(Time.time * 71f) * 0.0012f * idle, 0f);
            body.localRotation = Quaternion.Euler(dip + Mathf.Sin(Time.time * 47f) * shiver, 0f, bank + Mathf.Sin(Time.time * 53f) * shiver);
        }
        was = Mathf.Lerp(was, speed, 1f - Mathf.Exp(-8f * dt));
        idle = Mathf.MoveTowards(idle, on ? 1f : 0f, dt * (on ? 0.35f : 0.18f));               // slow to spool up, slower to wind down
        float want = idle * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(speed / 30f)) * fullRps;
        rps = Mathf.Lerp(rps, want, 1f - Mathf.Exp(-dt * 1.5f));
        foreach (Transform p in props) if (p != null) p.Rotate(0f, 0f, rps * 360f * dt, Space.Self);
        float blur = Mathf.Clamp01((rps - 6f) / 10f);
        foreach (Renderer r in blades) if (r != null) r.enabled = blur < 0.98f;
        foreach (Renderer r in discs)
        {
            if (r == null) continue;
            r.enabled = blur > 0.02f;
            r.GetPropertyBlock(block);
            block.SetColor(Base, new Color(0.05f, 0.05f, 0.06f, 0.22f * blur));
            r.SetPropertyBlock(block);
        }
        float t = Time.time;
        bool live = idle > 0.3f;
        Flash(beacon, live && Mathf.Repeat(t, 1.2f) < 0.12f, new Color(1f, 0.08f, 0.05f) * 6f);
        bool strobe = live && speed > 3f && (Mathf.Repeat(t, 1.5f) < 0.05f || Mathf.Repeat(t - 0.15f, 1.5f) < 0.05f);
        foreach (Renderer r in strobes) Flash(r, strobe, Color.white * 9f);
    }

    void Flash(Renderer r, bool lit, Color c)
    {
        if (r == null) return;
        r.GetPropertyBlock(block);
        block.SetColor(Glow, lit ? c : Color.black);
        r.SetPropertyBlock(block);
    }
}
