using UnityEngine;

/// Crossfire-style trail bike: sprung wheels, engine, brakes, tyre grip, leaning, jumps, dust, sound and light.
public class NamcheBike : NamcheRide
{
    [Header("Parts")]
    public Transform steer;
    public Transform frontWheel, rearWheel, forkLow, swingarm;
    public Transform gripL, gripR, pegL, pegR;
    public ParticleSystem dust;
    public Light lamp;

    [Header("Feel")]
    public float power = 15000f;             // watts, about 20 horsepower
    public float maxPull = 1500f;            // newtons at the back tyre
    public float brakeForce = 1900f;
    public float grip = 1.15f;
    public float corner = 7.5f;              // sideways acceleration the steering asks for

    static readonly Vector3 HubF = new Vector3(0, 0.345f, 0.735f), HubR = new Vector3(0, 0.325f, -0.715f);
    static readonly Vector3 ForkAxis = new Vector3(0, 0.891f, -0.454f);
    const float RadiusF = 0.345f, RadiusR = 0.325f, Travel = 0.22f, Sag = 0.07f, Wheelbase = 1.45f, BikeMass = 117f, RiderMass = 85f;

    Rigidbody rb;
    NamchePlayer rider;
    float throttle, steerAngle, spinF, spinR, squashF, squashR, flipTime, rpm, waterCheck, waterY, parkTime;
    bool groundF, groundR, inWater, parked, pressedBack, reversing;
    Vector3 pointF, pointR, normalF = Vector3.up, normalR = Vector3.up;
    AudioSource engine;
    Vector3 forkRest, wheelRest, spawnPos;
    Quaternion swingRest, frontRest, rearRest, spawnRot;
    bool fallen, hold;
    float health = 1f, lastAlong, gasTilt, bumpV, bump, vy, scrape, boardedAt;
    Vector3 velBefore;
    readonly Vector3[] velPast = new Vector3[6];           // the last tenth of a second, to feel how sudden a stop is
    int past;
    Collider[] lying;
    ParticleSystem sparks, smoke;
    AudioSource bang;
    public override bool Fallen { get { return fallen; } }
    public override float Health { get { return health; } }
    public override float Revs { get { return rider == null ? 0f : Mathf.Clamp01(rpm); } }
    public override int Gear { get { return reversing ? -1 : 1 + (int)Mathf.Min(Speed / 33f * 5f, 4.99f); } }
    public override void Hold(bool on) { hold = on; }

#if UNITY_6000_0_OR_NEWER
    Vector3 Vel { get { return rb.linearVelocity; } set { rb.linearVelocity = value; } }
#else
    Vector3 Vel { get { return rb.velocity; } set { rb.velocity = value; } }
#endif
    public override float Speed { get { return rb == null ? 0f : Vel.magnitude; } }
    public override bool Grounded { get { return groundF || groundR; } }
    public bool Parked { get { return parked; } }
    /// Positive = leaning left.
    public float LeanAngle { get { return Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, transform.forward), transform.up, transform.forward); } }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        spawnPos = transform.position;
        spawnRot = transform.rotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.maxAngularVelocity = 12f;
        SetMass(false);
        forkRest = forkLow.localPosition;
        wheelRest = frontWheel.localPosition;
        swingRest = swingarm.localRotation;
        frontRest = frontWheel.localRotation;
        rearRest = rearWheel.localRotation;
        engine = gameObject.AddComponent<AudioSource>();
        engine.clip = EngineSound();
        engine.loop = true;
        engine.playOnAwake = false;
        engine.spatialBlend = 1f;
        engine.minDistance = 4f;
        engine.maxDistance = 180f;
        if (lamp != null) lamp.enabled = false;
        bang = gameObject.AddComponent<AudioSource>();
        bang.playOnAwake = false;
        bang.spatialBlend = 1f;
        bang.minDistance = 5f;
        bang.clip = NamcheBreakable.Thud("Crash", 0.9f, 62f, 2.2f, 9);
        lying = new Collider[] { Box(HubF, new Vector3(0.11f, 0.62f, 0.62f)), Box(HubR, new Vector3(0.12f, 0.60f, 0.60f)), Box(new Vector3(0, 1.06f, 0.27f), new Vector3(0.74f, 0.10f, 0.12f)), Box(new Vector3(0, 0.42f, -0.02f), new Vector3(0.34f, 0.30f, 0.40f)) };
        if (dust == null) return;
        sparks = Effect("Sparks", new Color(1f, 0.72f, 0.25f, 1f), 0.025f, 0.06f, 0.2f, 0.6f, 1.2f, 250);
        smoke = Effect("Smoke", new Color(0.10f, 0.10f, 0.11f, 0.45f), 0.25f, 0.6f, 1.2f, 2.4f, -0.06f, 80);
        smoke.transform.localPosition = new Vector3(0, 0.55f, 0.1f);
        smoke.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
    }

    /// A shape that is only solid while the bike lies on the ground.
    Collider Box(Vector3 at, Vector3 size)
    {
        BoxCollider b = gameObject.AddComponent<BoxCollider>();
        b.center = at;
        b.size = size;
        b.enabled = false;
        return b;
    }

    ParticleSystem Effect(string name, Color c, float small, float big, float shortest, float longest, float gravity, int max)
    {
        ParticleSystem p = Instantiate(dust, transform);
        p.name = name;
        ParticleSystem.MainModule m = p.main;
        m.startColor = c;
        m.startSize = new ParticleSystem.MinMaxCurve(small, big);
        m.startLifetime = new ParticleSystem.MinMaxCurve(shortest, longest);
        m.gravityModifier = gravity;
        m.maxParticles = max;
        ParticleSystem.EmissionModule e = p.emission;
        e.rateOverTime = 0f;
        return p;
    }

    void Burst(ParticleSystem p, Vector3 at, Vector3 way, int n, float speed)
    {
        if (p == null) return;
        ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
        for (int i = 0; i < n; i++)
        {
            e.position = at + Random.insideUnitSphere * 0.1f;
            e.velocity = way * Random.Range(0.1f, 0.5f) + (Random.insideUnitSphere + Vector3.up * 0.6f) * (speed * Random.Range(0.3f, 1f));
            p.Emit(e, 1);
        }
    }

    void OnCollisionEnter(Collision c)
    {
        if (parked || rb.isKinematic) return;
        ContactPoint at = c.GetContact(0);
        float hit = c.impulse.magnitude / rb.mass;
        if (c.rigidbody == null) hit = Mathf.Max(hit, -Vector3.Dot(velBefore, at.normal));   // straight into something that does not move
        if (hit > 1.5f)
        {
            bang.pitch = Random.Range(0.85f, 1.15f);
            if (NamcheSounds.Clip("Crash") != null) NamcheSounds.Play("Crash", at.point, Mathf.Clamp01(hit / 12f), Random.Range(0.9f, 1.15f), 5f, 120f);
            else bang.PlayOneShot(bang.clip, Mathf.Clamp01(hit / 12f));
            Burst(sparks, at.point, velBefore, Mathf.Min(40, (int)(hit * 4f)), 2.5f);
            Burst(dust, at.point, velBefore * 0.3f, Mathf.Min(14, (int)(hit * 1.5f)), 1.2f);
            health = Mathf.Max(0.05f, health - Mathf.Max(0f, hit - 3f) * 0.035f);
            if (rider != null) rider.Shake(hit * 0.035f);
        }
        bool floor = at.normal.y > 0.7f;                                             // landing flat hurts less than hitting a wall
        if (rider != null && !hold && hit > (floor ? 9f : 5.5f)) Fall(hit, at.normal);
    }

    void OnCollisionStay(Collision c)                                                // metal scraping along the ground
    {
        if (parked || rb.isKinematic) return;
        ContactPoint at = c.GetContact(0);
        if (!fallen)
        {
            Vector3 was = velPast[(past + 1) % velPast.Length];
            float lost = (was - Vel).magnitude;
            if (rider != null && !hold && lost > (at.normal.y > 0.7f ? 10f : 6f)) { velBefore = was; Fall(lost, at.normal); }
            return;
        }
        if (Speed < 2.5f || Time.time < scrape) return;
        scrape = Time.time + 0.05f;
        Burst(sparks, at.point, Vel, 3, 1.5f);
        Burst(dust, at.point, Vel * 0.2f, 1, 0.8f);
    }

    /// The rider comes off and the bike falls over.
    public void Fall(float hit, Vector3 normal)
    {
        NamchePlayer r = rider;
        if (r == null) return;
        Vector3 v = velBefore, spin = Vector3.Cross(Vector3.up, v).normalized * Mathf.Clamp(v.magnitude * 0.55f, 1.5f, 8f);
        Leave();
        fallen = true;
        rb.centerOfMass = new Vector3(0, 0.5f, -0.04f);
        foreach (Collider c in lying) c.enabled = true;
        rb.AddRelativeTorque(new Vector3(Random.Range(0.5f, 2f), Random.Range(-1.5f, 1.5f), (Random.value < 0.5f ? -1f : 1f) * Random.Range(2.5f, 4.5f)), ForceMode.VelocityChange);
        r.Crash(v * 0.85f + normal * 1.2f + Vector3.up * Mathf.Clamp(v.magnitude * 0.27f, 1f, 5.5f), spin, hit);
    }

    void StandUp()
    {
        fallen = false;
        foreach (Collider c in lying) c.enabled = false;
    }

    void SetMass(bool withRider)
    {
        rb.mass = BikeMass + (withRider ? RiderMass : 0f);
        rb.centerOfMass = new Vector3(0, withRider ? 0.62f : 0.48f, -0.04f);
        rb.inertiaTensor = withRider ? new Vector3(40f, 34f, 16f) : new Vector3(26f, 24f, 9f);
        rb.inertiaTensorRotation = Quaternion.identity;
    }

    static AudioClip EngineSound()
    {
        const int rate = 22050, beats = 22;                       // a single-cylinder thump, 22 times a second at pitch 1
        float[] d = new float[rate];
        System.Random r = new System.Random(4);
        float low = 0f;
        for (int i = 0; i < rate; i++)
        {
            float t = (float)i / rate * beats, f = t - Mathf.Floor(t);
            float thump = Mathf.Exp(-f * 7f) * Mathf.Sin(f * 26f) + 0.35f * Mathf.Exp(-f * 16f) * Mathf.Sin(f * 74f);
            low = Mathf.Lerp(low, (float)r.NextDouble() * 2f - 1f, 0.35f);
            d[i] = Mathf.Clamp(thump * 0.8f + low * 0.28f * Mathf.Exp(-f * 4f), -1f, 1f) * 0.8f;
        }
        AudioClip c = AudioClip.Create("Engine", rate, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }

    public override void Board(NamchePlayer p)
    {
        rider = p;
        parked = false;
        boardedAt = Time.time;
        velBefore = Vector3.zero;
        System.Array.Clear(velPast, 0, velPast.Length);
        rb.isKinematic = false;
        SetMass(true);
        rb.WakeUp();
        if (NamcheSounds.Clip("Engine_Bike") != null) engine.clip = NamcheSounds.Clip("Engine_Bike");
        engine.Play();
        rpm = 0.2f;
    }

    public override void Leave()
    {
        rider = null;
        throttle = 0f;
        parkTime = 0f;
        SetMass(false);
        engine.Stop();
        if (dust != null) { ParticleSystem.EmissionModule e = dust.emission; e.rateOverTime = 0f; }
        if (lamp != null) lamp.enabled = false;
    }

    public override void PutUpright()
    {
        StandUp();
        health = 1f;                                                                 // a quick repair
        Vector3 p = transform.position, f = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
        RaycastHit h;
        if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out h, 60f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)) { p = h.point; f = Vector3.ProjectOnPlane(f, h.normal); }
        Place(p + Vector3.up * 0.1f, Quaternion.LookRotation(f.normalized));
    }

    public override void Place(Vector3 p, Quaternion q)
    {
        StandUp();
        parked = false;
        rb.isKinematic = false;
        Vel = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(p, q);
        rb.position = p;
        rb.rotation = q;
        flipTime = parkTime = 0f;
        System.Array.Clear(velPast, 0, velPast.Length);
    }

    bool Wheel(Vector3 hub, float radius, out float squash, out Vector3 point, out Vector3 normal)
    {
        // three rays cover the front, middle and back of the tyre so it rolls over steps and stones
        squash = 0f;
        point = Vector3.zero;
        normal = Vector3.up;
        bool hit = false;
        Vector3 up = transform.up, top = transform.TransformPoint(hub) + up * (Travel - Sag + 0.3f);
        for (int i = -1; i <= 1; i++)
        {
            float a = i * 0.6f, reach = 0.3f + Travel + Mathf.Cos(a) * radius;
            RaycastHit h;
            if (!Physics.Raycast(top + transform.forward * (Mathf.Sin(a) * radius), -up, out h, reach, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)) continue;
            float s = reach - h.distance;
            if (hit && s <= squash) continue;
            hit = true;
            squash = s;
            point = h.point;
            normal = h.normal;
        }
        return hit;
    }

    void FixedUpdate()
    {
        if (parked) return;
        float dt = Time.fixedDeltaTime;
        Vector2 input = rider != null && !hold ? NamcheInput.Move : Vector2.zero;
        bool hand = rider != null && !hold && NamcheInput.JumpHeld;
        Vector3 fwd = transform.forward, up = transform.up, vel = Vel;
        float along = Vector3.Dot(vel, fwd), lastF = squashF, lastR = squashR;
        velBefore = vel;
        velPast[past = (past + 1) % velPast.Length] = vel;
        if (fallen)                                                                  // just a heavy object until somebody picks it up
        {
            groundF = groundR = false;
            squashF = squashR = Sag;
            throttle = 0f;
            rb.AddForce(-vel * 18f);
            spinF += along / RadiusF * dt * Mathf.Rad2Deg * 0.5f;
            spinR += along / RadiusR * dt * Mathf.Rad2Deg * 0.5f;
            parkTime = vel.sqrMagnitude < 0.04f && rb.angularVelocity.sqrMagnitude < 0.04f ? parkTime + dt : 0f;
            if (parkTime > 1f) { parked = true; rb.isKinematic = true; }
            if (transform.position.y < -440f) Place(spawnPos + Vector3.up * 0.3f, spawnRot);
            return;
        }
        groundF = Wheel(HubF, RadiusF, out squashF, out pointF, out normalF);
        groundR = Wheel(HubR, RadiusR, out squashR, out pointR, out normalR);

        // water slows the bike and kills the engine when it gets deep
        if (Time.time > waterCheck) { waterCheck = Time.time + 0.1f; inWater = NamchePlayer.Water(transform.position, out waterY); }
        float depth = inWater ? waterY - transform.position.y : 0f;
        bool drowned = depth > 0.85f;
        if (depth > 0.05f) rb.AddForce(-vel * (Mathf.Clamp01(depth) * 260f));

        float gas = Mathf.Max(0f, input.y), brake = 0f, back = 0f;
        bool pressBack = input.y < -0.05f;                                           // brakes to a stop; let go and press again to go backwards
        if (pressBack && !pressedBack) reversing = along < 0.6f;
        pressedBack = pressBack;
        if (pressBack && !reversing) brake = -input.y;
        else if (pressBack && along > -2.5f) back = -input.y;
        else if (!pressBack && along < -0.3f || along < -2.5f) brake = 0.6f;         // never run away backwards down a hill
        if (rider == null || drowned) { gas = back = 0f; brake = 0.35f; }
        if (rider != null && Mathf.Abs(input.y) < 0.05f && Mathf.Abs(along) < 1.5f) brake = Mathf.Max(brake, 0.5f);   // hold still on a slope
        throttle = Mathf.MoveTowards(throttle, gas, dt * 4f);
        float pull = Mathf.Lerp(0.45f, 1f, health) * throttle * Mathf.Min(maxPull, power / Mathf.Max(3f, Mathf.Abs(along)));
        pull -= back * 420f * Mathf.Clamp01((along + 2.5f) / 2.5f);                  // paddling backwards, up to 9 km/h

        // steering: tight when slow, gentle when fast
        float limit = Mathf.Min(36f, Mathf.Atan(Wheelbase * corner / Mathf.Max(along * along, 1f)) * Mathf.Rad2Deg);
        steerAngle = Mathf.Lerp(steerAngle, input.x * limit, 1f - Mathf.Exp(-(along > 8f ? 5f : 8f) * dt));

        float loadF = Spring(groundF, squashF, lastF, 13500f, 1250f, HubF, normalF, dt);
        float loadR = Spring(groundR, squashR, lastR, 15500f, 1400f, HubR, normalR, dt);
        if (groundF) Tyre(pointF, normalF, Quaternion.AngleAxis(steerAngle, up) * fwd, loadF, 0f, brake * brakeForce * 0.62f, grip, dt);
        if (groundR) Tyre(pointR, normalR, fwd, loadR, pull, brake * brakeForce * 0.38f + (hand ? 900f : 0f), grip * (hand ? 0.45f : 0.94f), dt);
        rb.AddForce(-vel * (0.42f * vel.magnitude + (rider == null ? 40f : 5f)));    // air and rolling drag

        // balance: lean into the corner, stay level on slopes, and let the rider tilt the bike in the air
        bool ground = groundF || groundR;
        Vector3 w = transform.InverseTransformDirection(rb.angularVelocity);
        float lean = 0f;
        if (ground) lean = Mathf.Clamp(Mathf.Atan(along * along * Mathf.Tan(steerAngle * Mathf.Deg2Rad) / (Wheelbase * 9.81f)) * Mathf.Rad2Deg, -42f, 42f);
        if (ground && rider != null && Mathf.Abs(along) < 1.2f) lean = -5f * rider.body.footL;   // rests on the left foot
        float roll = Mathf.DeltaAngle(LeanAngle, -lean) * Mathf.Deg2Rad;
        Vector3 acc = new Vector3(0, 0, Mathf.Clamp(roll * 110f - w.z * 17f, -60f, 60f));
        if (ground) acc.x = -w.x * 1.6f;
        else
        {
            float nose = Vector3.SignedAngle(Vector3.ProjectOnPlane(fwd, Vector3.up), fwd, transform.right) * Mathf.Deg2Rad;
            float wantNose = Mathf.Clamp(Mathf.Atan2(-vel.y, Mathf.Max(6f, new Vector2(vel.x, vel.z).magnitude)), -0.5f, 0.6f);
            acc.x = (wantNose - nose) * 9f - w.x * 4f + input.y * 2.5f;
            acc.y = -w.y * 2f;
        }
        rb.AddRelativeTorque(acc, ForceMode.Acceleration);

        // upside down or on its side: the rider comes off
        if (rider != null && !hold && Time.time > boardedAt + 1.5f && Vector3.Dot(up, normalR) < 0.35f && ground && vel.magnitude > 2f) { Fall(6f, Vector3.up); return; }

        // rescue
        bool stuck = Vector3.Dot(up, Vector3.up) < 0.45f || (rider != null && !ground && vel.sqrMagnitude < 0.16f);
        flipTime = stuck ? flipTime + dt : 0f;
        if (transform.position.y < -440f) Place(spawnPos + Vector3.up * 0.3f, spawnRot);      // fell out of the world
        else if (flipTime > 2.2f) PutUpright();
        if (rider != null && depth > 1.15f) { rider.Dismount(); return; }

        if (rider == null)                                                           // rest on the stand once it has stopped
        {
            parkTime = ground && vel.sqrMagnitude < 0.25f ? parkTime + dt : 0f;
            if (parkTime > 0.6f) { parked = true; rb.isKinematic = true; }
        }
        spinF = (spinF + along / RadiusF * dt * Mathf.Rad2Deg) % 360f;
        spinR = (spinR + (hand && groundR ? 0f : along / RadiusR + (groundR ? 0f : throttle * 18f)) * dt * Mathf.Rad2Deg) % 360f;
    }

    float Spring(bool on, float squash, float last, float k, float c, Vector3 hub, Vector3 n, float dt)
    {
        if (!on) return 0f;
        float f = k * squash + c * Mathf.Clamp((squash - last) / dt, -4f, 6f);
        if (squash > Travel) f += (squash - Travel) * 60000f;                        // bump stop
        f = Mathf.Clamp(f, 0f, 14000f);
        rb.AddForceAtPosition(Vector3.Lerp(transform.up, n, 0.5f).normalized * f, transform.TransformPoint(hub));
        return f;
    }

    void Tyre(Vector3 p, Vector3 n, Vector3 dir, float load, float pull, float brake, float mu, float dt)
    {
        dir = Vector3.ProjectOnPlane(dir, n).normalized;
        Vector3 side = Vector3.Cross(n, dir), v = rb.GetPointVelocity(p);
        float share = rb.mass * 0.5f, roll = Vector3.Dot(v, dir), slide = Vector3.Dot(v, side), max = Mathf.Max(load, 200f) * mu;
        float fx = pull - Mathf.Clamp(roll * share / dt, -brake, brake), fy = -slide * share / dt * 0.55f;
        Vector2 f = Vector2.ClampMagnitude(new Vector2(fx, fy), max);
        rb.AddForceAtPosition(dir * f.x, p + transform.up * 0.12f);
        rb.AddForceAtPosition(side * f.y, p + transform.up * rb.centerOfMass.y);     // at the height of the mass, so grip never tips the bike over
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;
        // move the visible parts
        float f = parked ? 0f : Mathf.Clamp(squashF - Sag, -0.10f, 0.13f), r = parked ? 0f : Mathf.Clamp(squashR - Sag, -0.10f, 0.14f);
        float k = 1f - Mathf.Exp(-30f * Time.deltaTime);
        forkLow.localPosition = Vector3.Lerp(forkLow.localPosition, forkRest + ForkAxis * f, k);
        frontWheel.localPosition = Vector3.Lerp(frontWheel.localPosition, wheelRest + ForkAxis * f, k);
        swingarm.localRotation = Quaternion.Slerp(swingarm.localRotation, Quaternion.AngleAxis(Mathf.Asin(r / 0.58f) * Mathf.Rad2Deg, Vector3.right) * swingRest, k);
        steer.localRotation = Quaternion.AngleAxis(parked ? -18f : steerAngle, ForkAxis);
        frontWheel.localRotation = Quaternion.AngleAxis(spinF, Vector3.right) * frontRest;
        rearWheel.localRotation = Quaternion.AngleAxis(spinR, Vector3.right) * rearRest;
        if (smoke != null)
        {
            ParticleSystem.EmissionModule s = smoke.emission;
            s.rateOverTime = health < 0.55f ? (0.6f - health) * 22f : 0f;
        }
        if (rider == null) return;

        float speed = Speed, gear = Mathf.Min(speed / 33f * 5f, 4.99f), inGear = 0.25f + 0.75f * (gear - Mathf.Floor(gear)), dt = Time.deltaTime;
        rpm = Mathf.Lerp(rpm, Mathf.Max(0.12f, inGear * (0.55f + 0.45f * throttle) * Mathf.Clamp01(speed / 3f + throttle)), 1f - Mathf.Exp(-7f * dt));
        engine.pitch = (0.85f + rpm * 3.1f) * (health < 0.4f ? 0.93f + 0.07f * Mathf.Sin(Time.time * 31f) : 1f);
        engine.volume = Mathf.Lerp(0.28f, 0.75f, throttle);
        Feet(dt, speed);
        rider.body.rideLean = Mathf.Lerp(rider.body.rideLean, Mathf.Clamp(-LeanAngle / 40f, -1f, 1f), 1f - Mathf.Exp(-6f * dt));
        float stand = !Grounded ? 1f : Mathf.Clamp01((speed - 9f) / 10f) * 0.55f;     // stands on the pegs for jumps and speed
        rider.body.rideCrouch = Mathf.Lerp(rider.body.rideCrouch, stand, 1f - Mathf.Exp(-5f * dt));
        if (dust != null)
        {
            ParticleSystem.EmissionModule e = dust.emission;
            e.rateOverTime = groundR && !inWater ? Mathf.Clamp(speed * 1.6f + (NamcheInput.JumpHeld ? speed * 3f : 0f) + throttle * 8f * Mathf.Clamp01(speed), 0f, 55f) : 0f;
        }
        if (NamcheInput.Lamp && lamp != null) lamp.enabled = !lamp.enabled;
        if (NamcheInput.ResetBike) PutUpright();
    }

    /// What a real rider does with legs and weight.
    void Feet(float dt, float speed)
    {
        NamcheBody b = rider.body;
        float along = Vector3.Dot(Vel, transform.forward), lean = LeanAngle;
        bool slow = Grounded && speed < 1.6f && throttle < 0.35f, walkBack = Grounded && along < -0.2f;
        b.footL = Mathf.MoveTowards(b.footL, slow || walkBack ? 1f : 0f, dt * (slow ? 3.2f : 2.4f));      // down when stopped, up when pulling away
        b.footR = Mathf.MoveTowards(b.footR, walkBack ? 1f : 0f, dt * 2.6f);                               // both feet to paddle backwards
        if (walkBack) { float w = Mathf.Sin(Time.time * 5f) * 0.5f + 0.5f; b.footL = Mathf.Min(b.footL, 0.55f + 0.45f * w); b.footR = Mathf.Min(b.footR, 1f - 0.45f * w); }
        bool sharp = Grounded && speed > 2.5f && speed < 13f && Mathf.Abs(lean) > 21f;
        b.kickL = Mathf.MoveTowards(b.kickL, sharp && lean > 0f ? 1f : 0f, dt * 3.5f);                     // inside leg out, like a motocross rider
        b.kickR = Mathf.MoveTowards(b.kickR, sharp && lean < 0f ? 1f : 0f, dt * 3.5f);
        float pushed = Mathf.Clamp((lastAlong - along) / Mathf.Max(dt, 0.004f) / 9f, -1f, 1f);
        lastAlong = along;
        gasTilt = Mathf.Lerp(gasTilt, pushed, 1f - Mathf.Exp(-5f * dt));
        b.surge = gasTilt;
        float up = (Vel.y - vy) / Mathf.Max(dt, 0.004f);                                                    // legs and arms soak up bumps
        vy = Vel.y;
        bumpV += (-bump * 220f - bumpV * 17f - Mathf.Clamp(up, -30f, 30f) * 0.35f) * Mathf.Min(dt, 0.033f);
        bump = Mathf.Clamp(bump + bumpV * Mathf.Min(dt, 0.033f), -0.09f, 0.07f);
        b.bump = bump;
    }
}
