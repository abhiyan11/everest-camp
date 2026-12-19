using UnityEngine;

/// A rescue and supply helicopter: rests on the Namche helipad, lifts off, flies to the airstrip and up the valley, and comes back.
/// It keeps a safe height over the ground below and fades its rotor sound with distance.
public class NamcheHeli : MonoBehaviour
{
    enum Phase { Parked, Spool, Lift, Cruise, Land }
    [SerializeField] private Transform rotor, tail;
    [SerializeField] private Vector3 pad, strip, far;
    Phase phase = Phase.Parked;
    float until, spin;
    int leg;
    Vector3 target, vel;
    AudioSource engine;

    public void Setup(Transform mainRotor, Transform tailRotor, Vector3 helipad, Vector3 airstrip, Vector3 upValley)
    { rotor = mainRotor; tail = tailRotor; pad = helipad; strip = airstrip; far = upValley; }

    void Start()
    {
        transform.position = pad;
        until = Time.time + 60f + Random.value * 120f;
        engine = NamcheSounds.Loop(gameObject, "Heli", 20f, 2500f);
    }

    static float Ground(Vector3 p)
    {
        RaycastHit h;
        return Physics.Raycast(new Vector3(p.x, 8000f, p.z), Vector3.down, out h, 12000f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : p.y;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float want = phase == Phase.Parked ? 0f : phase == Phase.Spool ? Mathf.Clamp01(1f - (until - Time.time) / 12f) : 1f;
        spin = Mathf.MoveTowards(spin, want, dt * 0.15f);
        if (rotor != null) rotor.Rotate(0f, spin * 1400f * dt, 0f, Space.Self);
        if (tail != null) tail.Rotate(spin * 2600f * dt, 0f, 0f, Space.Self);
        if (engine != null) NamcheSounds.Fade(engine, spin * 0.9f, 0.6f + spin * 0.4f, 2f);
        switch (phase)
        {
            case Phase.Parked:
                if (Time.time > until) { phase = Phase.Spool; until = Time.time + 12f; }
                break;
            case Phase.Spool:
                if (Time.time > until) { phase = Phase.Lift; target = transform.position + Vector3.up * 40f; }
                break;
            case Phase.Lift:
                transform.position = Vector3.MoveTowards(transform.position, target, 4f * dt);
                if ((transform.position - target).sqrMagnitude < 1f) { phase = Phase.Cruise; target = leg % 2 == 0 ? strip : far; }
                break;
            case Phase.Cruise:
            {
                Vector3 p = transform.position, to = target - p;
                to.y = 0f;
                float dist = to.magnitude;
                Vector3 goal = p + to.normalized * Mathf.Min(dist, 45f);
                goal.y = Mathf.Max(Ground(goal), Ground(p)) + (dist < 120f ? Mathf.Lerp(30f, 140f, dist / 120f) : 140f);
                vel = Vector3.MoveTowards(vel, (goal - p).normalized * Mathf.Min(45f, dist * 0.4f + 6f), 6f * dt);
                transform.position = p + vel * dt;
                if (vel.sqrMagnitude > 1f)
                {
                    Vector3 flat = new Vector3(vel.x, 0f, vel.z);
                    if (flat.sqrMagnitude > 0.5f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat) * Quaternion.Euler(Mathf.Min(12f, flat.magnitude * 0.3f), 0f, 0f), 1f - Mathf.Exp(-1.5f * dt));
                }
                if (dist < 8f)
                {
                    leg++;
                    if (leg % 2 == 1) target = far;
                    else if (leg % 4 == 0) { phase = Phase.Land; target = pad; }
                    else target = strip;
                }
                break;
            }
            case Phase.Land:
                vel = Vector3.zero;
                transform.position = Vector3.MoveTowards(transform.position, pad, 3f * dt);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, transform.eulerAngles.y, 0f), dt);
                if ((transform.position - pad).sqrMagnitude < 0.01f) { phase = Phase.Parked; until = Time.time + 240f + Random.value * 300f; }
                break;
        }
    }
}
