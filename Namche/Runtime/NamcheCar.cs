using UnityEngine;

/// A hill vehicle with four sprung wheels, four-wheel drive, body roll, a driver's door, lights, sounds and damage.
public class NamcheCar : NamcheRide
{
    [Header("Parts")]
    public Transform[] hubs;                 // front left, front right, rear left, rear right
    public Transform[] wheels;               // the turning part inside each hub
    public Transform door, steering;
    public ParticleSystem dust;
    public Light[] lamps;
    public Vector3 seat = new Vector3(0.36f, 0.89f, -0.04f);

    [Header("Feel")]
    public float power = 92000f, maxPull = 11500f, brakeForce = 23000f, grip = 1.05f, corner = 6.2f, topSpeed = 38f;
    public float radius = 0.40f, mass = 1850f;

    const float Travel = 0.30f, Sag = 0.12f;
    Rigidbody rb;
    NamchePlayer driver;
    readonly float[] squash = new float[4], spin = new float[4], shown = new float[4];
    readonly bool[] on = new bool[4];
    readonly Vector3[] at = new Vector3[4], normal = new Vector3[4], rest = new Vector3[4];
    Quaternion steerRest, spawnRot;
    Vector3 spawnPos, velBefore;
    float coastUntil, throttle, steer, health = 1f, revs, flip, parkTime, waterCheck, waterY, spring, damper, slide, lastBang, wheelbase, startedAt, doorOpen, still;
    int gear = 1;
    bool parked, hold, pressedBack, reversing, inWater, braking;
    ParticleSystem smoke;
    AudioSource engine, roll, skid;

#if UNITY_6000_0_OR_NEWER
    Vector3 Vel { get { return rb.linearVelocity; } set { rb.linearVelocity = value; } }
#else
    Vector3 Vel { get { return rb.velocity; } set { rb.velocity = value; } }
#endif
    public override float Speed { get { return rb == null || rb.isKinematic ? 0f : Vel.magnitude; } }
    public override bool Fallen { get { return false; } }
    public override float Health { get { return health; } }
    public override float Revs { get { return revs; } }
    public override int Gear { get { return reversing ? -1 : gear; } }
    public override bool Grounded { get { return on[0] || on[1] || on[2] || on[3]; } }
    public override void Hold(bool h) { hold = h; }
    [System.NonSerialized] public bool stopping;                      // the driver wants to get out

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.mass = mass;
        rb.centerOfMass = new Vector3(0, 0.62f, 0.05f);
        rb.inertiaTensor = new Vector3(mass * 1.65f, mass * 1.8f, mass * 0.55f);
        rb.inertiaTensorRotation = Quaternion.identity;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.maxAngularVelocity = 6f;
        spring = mass * 9.81f / 4f / Sag;
        damper = 2f * 0.42f * Mathf.Sqrt(spring * mass / 4f);
        for (int i = 0; i < 4; i++) { rest[i] = hubs[i].localPosition; squash[i] = shown[i] = Sag; normal[i] = Vector3.up; }
        wheelbase = rest[0].z - rest[2].z;
        steerRest = steering.localRotation;
        spawnPos = transform.position;
        spawnRot = transform.rotation;
        foreach (Light l in lamps) l.enabled = false;
        if (dust == null) return;
        smoke = Instantiate(dust, transform);
        smoke.transform.localPosition = new Vector3(0, 1.0f, rest[0].z + 0.2f);
        smoke.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
        ParticleSystem.MainModule m = smoke.main;
        m.startColor = new Color(0.10f, 0.10f, 0.11f, 0.5f);
        m.gravityModifier = -0.08f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
    }

    void Start()
    {
        engine = NamcheSounds.Loop(gameObject, "Engine_Diesel", 6f, 220f);
        roll = NamcheSounds.Loop(gameObject, "Roll", 5f, 80f);
        skid = NamcheSounds.Loop(gameObject, "Skid", 5f, 90f);
    }

    public override void Board(NamchePlayer p)
    {
        driver = p;
        stopping = false;
        parked = false;
        rb.isKinematic = false;
        rb.WakeUp();
        throttle = 0f;
        startedAt = Time.time + mountTime;
        NamcheSounds.Play("Door_Open", transform.TransformPoint(doorAt) + Vector3.up, 0.8f);
        Invoke("Shut", mountTime * 0.72f);
        Invoke("Ignition", mountTime * 0.85f);
    }

    void Shut() { NamcheSounds.Play("Door_Shut", transform.TransformPoint(doorAt) + Vector3.up, 0.9f, 1f, 4f); }
    void Ignition() { if (driver != null) NamcheSounds.Play("Starter", transform.position + Vector3.up, 0.7f, 1f, 4f); }

    public override void Leave()
    {
        driver = null;
        coastUntil = Speed > 3f ? Time.time + 5f : 0f;                               // nobody on the brake
        stopping = false;
        throttle = 0f;
        parkTime = 0f;
        CancelInvoke();
        NamcheSounds.Play("Door_Shut", transform.TransformPoint(doorAt) + Vector3.up, 0.8f, 1f, 4f);
        foreach (Light l in lamps) l.enabled = false;
        if (dust != null) { ParticleSystem.EmissionModule e = dust.emission; e.rateOverTime = 0f; }
    }

    public override void Place(Vector3 p, Quaternion q)
    {
        parked = false;
        rb.isKinematic = false;
        Vel = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(p, q);
        rb.position = p;
        rb.rotation = q;
        flip = parkTime = 0f;
        velBefore = Vector3.zero;
        for (int i = 0; i < 4; i++) squash[i] = 0f;
    }

    public override void PutUpright()
    {
        health = 1f;
        Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up), p = transform.position;
        RaycastHit h;
        if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out h, 30f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)) p = h.point;
        Vector3 n = h.collider != null ? h.normal : Vector3.up;
        Place(p + Vector3.up * 0.25f, Quaternion.LookRotation(Vector3.ProjectOnPlane(f.sqrMagnitude > 0.01f ? f : Vector3.forward, n), n));
    }

    void FixedUpdate()
    {
        if (parked) return;
        float dt = Time.fixedDeltaTime;
        bool free = driver != null && !hold;
        Vector2 input = free ? NamcheInput.Move : Vector2.zero;
        bool hand = free && NamcheInput.JumpHeld;
        Vector3 fwd = transform.forward, up = transform.up, vel = Vel;
        float along = Vector3.Dot(vel, fwd);
        velBefore = vel;

        if (Time.time > waterCheck) { waterCheck = Time.time + 0.1f; inWater = NamchePlayer.Water(transform.position, out waterY); }
        float depth = inWater ? waterY - transform.position.y : 0f;
        if (depth > 0.1f) rb.AddForce(-vel * (Mathf.Clamp01(depth) * 2600f) + Vector3.up * (Mathf.Clamp01(depth - 0.8f) * mass * 5f));
        bool dead = depth > 1.25f || health <= 0.06f;

        float gas = Mathf.Max(0f, input.y), brake = 0f, back = 0f;
        bool pressBack = input.y < -0.05f;
        if (pressBack && !pressedBack) reversing = along < 1f;
        if (!pressBack && along > 0.5f || gas > 0.05f) reversing = false;
        pressedBack = pressBack;
        still = pressBack && along < 0.6f ? still + dt : 0f;                         // keep S held: stop, then go backwards
        if (still > 0.3f) reversing = true;
        if (pressBack && !reversing) brake = -input.y;
        else if (pressBack) back = -input.y;
        if (gas > 0f && along < -0.6f) brake = 1f;
        if (driver == null || dead) { gas = back = 0f; brake = driver != null ? 0.3f : Time.time < coastUntil ? 0.02f : 1f; }
        if (Mathf.Abs(input.y) < 0.05f) brake = Mathf.Max(brake, Mathf.Abs(along) < 1.5f ? 0.6f : 0.16f);   // the engine slows it, and it holds itself on a slope
        if (stopping) { gas = back = 0f; brake = 1f; }
        braking = brake > 0.1f && driver != null;
        throttle = Mathf.MoveTowards(throttle, Mathf.Max(gas, back), dt * 3f);
        float pull = Mathf.Min(maxPull, power / Mathf.Max(3f, Mathf.Abs(along))) * throttle * Mathf.Lerp(0.4f, 1f, health) * Mathf.Clamp01((topSpeed - along) / 5f);
        if (back > 0f) pull = -maxPull * 0.55f * throttle * Mathf.Clamp01((along + 7f) / 3f);
        if (brake > 0.5f) pull = 0f;

        float limit = Mathf.Min(34f, Mathf.Atan(wheelbase * corner / Mathf.Max(along * along, 1f)) * Mathf.Rad2Deg);
        steer = Mathf.MoveTowards(steer, input.x * limit, dt * Mathf.Lerp(95f, 45f, Mathf.Clamp01(Mathf.Abs(along) / 20f)));

        slide = 0f;
        for (int i = 0; i < 4; i++)
        {
            RaycastHit h;
            Vector3 top = transform.TransformPoint(rest[i] + Vector3.up * (Sag + 0.45f));
            float last = squash[i], room = 0.45f + Travel + radius;
            on[i] = Physics.Raycast(top, -up, out h, room, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore);
            squash[i] = on[i] ? Mathf.Clamp(room - h.distance + Sag * 2f - Travel, 0f, 0.6f) : 0f;
            spin[i] = (spin[i] + (hand && i > 1 ? 0f : along + (on[i] ? 0f : throttle * 14f)) / radius * dt * Mathf.Rad2Deg) % 360f;
            if (!on[i] || squash[i] <= 0f) { on[i] = false; continue; }
            at[i] = h.point;
            normal[i] = h.normal;
            float f = spring * squash[i] + damper * Mathf.Clamp((squash[i] - last) / dt, -3f, 5f);
            if (squash[i] > Travel) f += (squash[i] - Travel) * spring * 6f;
            int other = i ^ 1;
            f += (squash[i] - squash[other]) * spring * 0.45f;                       // anti-roll bar
            f = Mathf.Clamp(f, 0f, mass * 26f);
            rb.AddForceAtPosition(Vector3.Lerp(up, h.normal, 0.5f).normalized * f, transform.TransformPoint(rest[i]));

            Vector3 dir = Vector3.ProjectOnPlane(i < 2 ? Quaternion.AngleAxis(steer * (1f + 0.12f * (Mathf.Sign(steer) == (i == 0 ? -1f : 1f) ? 1f : -1f)), up) * fwd : fwd, h.normal).normalized;
            Vector3 side = Vector3.Cross(h.normal, dir), v = rb.GetPointVelocity(h.point);
            if (h.rigidbody != null) v -= h.rigidbody.GetPointVelocity(h.point);
            float along2 = Vector3.Dot(v, dir), cross = Vector3.Dot(v, side), share = mass * 0.25f, mu = grip * (hand && i > 1 ? 0.5f : i > 1 ? 0.97f : 1f), max = Mathf.Max(f, 300f) * mu;
            float stop = brake * brakeForce * (i < 2 ? 0.30f : 0.20f) + (hand && i > 1 ? 4200f : 0f);
            Vector2 t = new Vector2(pull * 0.25f - Mathf.Clamp(along2 * share / dt, -stop, stop), -cross * share / dt * 0.6f);
            if (t.magnitude > max * 1.02f) slide = Mathf.Max(slide, Mathf.Clamp01((Mathf.Abs(cross) + (hand ? Mathf.Abs(along2) * 0.5f : 0f)) / 5f));
            t = Vector2.ClampMagnitude(t, max);
            rb.AddForceAtPosition(dir * t.x + side * t.y, h.point + up * 0.38f);      // a little above the ground: leans in corners without tipping over
        }
        rb.AddForce(-vel * (0.75f * vel.magnitude + 12f));
        if (!Grounded) rb.AddRelativeTorque(new Vector3(0, 0, 0) - transform.InverseTransformDirection(rb.angularVelocity) * mass * 0.5f);

        flip = Vector3.Dot(up, Vector3.up) < 0.35f && vel.magnitude < 2.5f ? flip + dt : 0f;
        if (transform.position.y < -440f) Place(spawnPos + Vector3.up * 0.4f, spawnRot);
        else if (flip > 2.5f) { float h = health; PutUpright(); health = h; }
        if (driver != null && depth > 1.5f) { driver.Dismount(); return; }
        if (driver == null)
        {
            parkTime = Grounded && vel.sqrMagnitude < 0.2f ? parkTime + dt : 0f;
            if (parkTime > 0.8f) { parked = true; rb.isKinematic = true; }
        }
    }

    void OnCollisionEnter(Collision c)
    {
        if (parked || rb.isKinematic || Time.timeSinceLevelLoad < 3f) return;
        ContactPoint p = c.GetContact(0);
        float hit = c.impulse.magnitude / rb.mass;
        if (c.rigidbody == null) hit = Mathf.Max(hit, -Vector3.Dot(velBefore, p.normal));
        if (hit < 1.2f || Time.time < lastBang + 0.15f) return;
        lastBang = Time.time;
        NamcheSounds.Play("Crash", p.point, Mathf.Clamp01(hit / 10f), Random.Range(0.75f, 0.95f), 6f, 160f);
        health = Mathf.Max(0.05f, health - Mathf.Max(0f, hit - 4f) * 0.028f);
        if (driver != null) driver.Jolt(hit);
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;
        float dt = Time.deltaTime, k = 1f - Mathf.Exp(-22f * dt), speed = Speed;
        if (!parked || Mathf.Abs(shown[0] - Sag) > 0.002f)
            for (int i = 0; i < 4; i++)
            {
                shown[i] = Mathf.Lerp(shown[i], Mathf.Clamp(on[i] || parked ? squash[i] : 0f, 0f, Travel - 0.02f), k);
                hubs[i].localPosition = rest[i] + Vector3.up * (shown[i] - Sag);
                hubs[i].localRotation = Quaternion.Euler(0, i < 2 ? steer : 0f, 0);
                wheels[i].localRotation = Quaternion.Euler(spin[i], 0, 0);
            }
        steering.localRotation = steerRest * Quaternion.AngleAxis(steer * 9f, SteerAxis);
        float open = driver != null && driver.body.mode == NamcheBody.Mode.Drive && driver.Moving ? Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01(driver.body.mount * 1.15f) * Mathf.PI) * 1.8f) : 0f;
        doorOpen = Mathf.MoveTowards(doorOpen, open, dt * 4f);
        door.localRotation = Quaternion.Euler(0, 62f * doorOpen * Mathf.Sign(exitSide) * -1f, 0);

        gear = Mathf.Clamp(1 + (int)(speed / 7.2f), 1, 5);
        float inGear = Mathf.Clamp01((speed - (gear - 1) * 7.2f) / 7.2f);
        revs = Mathf.Lerp(revs, driver == null ? 0f : Mathf.Clamp01(0.12f + 0.62f * inGear * Mathf.Clamp01(speed / 2f) + 0.26f * throttle + (Grounded ? 0f : 0.25f * throttle)), 1f - Mathf.Exp(-6f * dt));
        bool running = driver != null && Time.time > startedAt && health > 0.06f;
        NamcheSounds.Fade(engine, running ? Mathf.Lerp(0.32f, 0.8f, throttle) : 0f, 0.62f + revs * 1.35f, running ? 8f : 5f);
        NamcheSounds.Fade(roll, Grounded && !parked ? Mathf.Clamp01(speed / 18f) * 0.75f : 0f, 0.75f + speed * 0.018f);
        NamcheSounds.Fade(skid, Grounded && !parked && speed > 1.5f ? slide * 0.55f : 0f, 0.9f + slide * 0.2f, 12f);
        if (smoke != null) { ParticleSystem.EmissionModule s = smoke.emission; s.rateOverTime = health < 0.5f ? (0.55f - health) * 26f : 0f; }
        if (driver == null) return;
        if (dust != null) { ParticleSystem.EmissionModule e = dust.emission; e.rateOverTime = Grounded && !inWater ? Mathf.Clamp(speed * 2f + slide * 40f, 0f, 65f) : 0f; }
        if (NamcheInput.Lamp) { foreach (Light l in lamps) l.enabled = !l.enabled; NamcheSounds.Play("Knock", transform.position, 0.12f, 2.2f); }
        if (NamcheInput.Horn) NamcheSounds.Play("Horn", transform.position + fwdUp, 0.7f, 1f, 8f, 250f);
        if (NamcheInput.ResetBike) PutUpright();
        NamcheBody b = driver.body;
        b.wheelTurn = -steer * 9f;
        b.surge = Mathf.Lerp(b.surge, braking ? 0.6f : -throttle * 0.3f, 1f - Mathf.Exp(-4f * dt));
        b.pedal = throttle;
    }

    Vector3 fwdUp { get { return transform.forward * 2f + Vector3.up; } }
    static readonly Vector3 SteerAxis = new Vector3(0f, Mathf.Cos(62f * Mathf.Deg2Rad), -Mathf.Sin(62f * Mathf.Deg2Rad));
}
