using System.Collections.Generic;
using UnityEngine;

/// Crossfire-style trail bike: sprung wheels, a five-speed engine, slip-based tyres, a rider who leans it into corners,
/// jumps, landings, dust, sound and light.
///
/// How it steers: the rider's input asks for a lean; the rider's balance (a PD torque on the roll axis) takes the bike
/// there, and the bars turn to the angle that holds that lean at this speed, with a short countersteer as the turn begins.
/// Below about 4 m/s the bars turn directly and a foot comes down.
public class NamcheBike : NamcheRide
{
    [Header("Parts")]
    public Transform steer;
    public Transform frontWheel, rearWheel, forkLow, swingarm;
    public Transform gripL, gripR, pegL, pegR;
    public ParticleSystem dust;
    public Light lamp;

    [Header("Feel")]
    public float power = 15000f;             // watts at the red line, about 20 horsepower
    public float maxPull = 1500f;            // newtons at the back tyre in first gear at the torque peak; sets the gearing
    public float brakeForce = 1900f;         // newtons the front brake can ask of its tyre; the back brake has 45% of it
    public float grip = 1.15f;               // tyre friction on dry rock; other ground and rain take some away
    public float corner = 9.8f;              // sideways acceleration full steering asks for at speed: 9.8 = 45 degrees of lean

    [Header("Handling")]
    [Tooltip("Lean, in degrees, that full steering asks for at 3 m/s. It grows to the Corner lean by 15 m/s.")]
    public float slowLean = 18f;
    [Tooltip("How fast the rider can roll the bike over, degrees a second: x when slow, y at 35 m/s.")]
    public Vector2 rollRate = new Vector2(130f, 60f);
    [Tooltip("Stiffness of the rider's balance, 1/s: x when slow, y at 35 m/s.")]
    public Vector2 balanceFreq = new Vector2(9f, 5.5f);
    [Tooltip("Share of the tyres' tipping moment the rider soaks up while the tyres grip. It drops as they slide, so a slide can drop the bike.")]
    [Range(0f, 1f)] public float balance = 0.8f;
    [Tooltip("Degrees of opposite steering for each degree of lean still to come, at the start of a turn (at most 4).")]
    public float counterSteer = 0.25f;
    [Tooltip("Below this speed, m/s, the bars turn directly and the foot comes down.")]
    public float directBelow = 4f;
    [Tooltip("Seconds the steering keys take to reach full lock: x when stopped, y at 30 m/s.")]
    public Vector2 keySteerTime = new Vector2(0.3f, 0.55f);
    [Tooltip("Seconds the steering takes to come back to the middle when the key is let go.")]
    public float keySteerReturn = 0.12f;
    [Tooltip("Seconds the brake takes to come fully on.")]
    public float brakeRamp = 0.1f;
    [Tooltip("How well the rider feathers throttle and brakes: 1 = keeps each tyre just under its limit, leaving room for the corner; 0 = does exactly what the controls say (wheelspin, locked wheels).")]
    [Range(0f, 1f)] public float riderHelp = 1f;
    [Tooltip("Share of the ground's grip that full lean may use. The rest is left for throttle, brakes and bumps.")]
    [Range(0.3f, 1f)] public float cornerGrip = 0.75f;
    [Tooltip("Degrees of steering into a slide for each degree the bike points away from where it is going, past 3 degrees.")]
    public float catchSlide = 1f;

    [Header("Tyres")]
    [Tooltip("Pacejka B and C for the sideways force against slip angle.")]
    public Vector2 sideCurve = new Vector2(10f, 1.3f);
    [Tooltip("Pacejka B and C for the lengthways force against slip ratio.")]
    public Vector2 lengthCurve = new Vector2(12f, 1.5f);

    [Header("Engine")]
    public float idleRpm = 1500f;
    public float redline = 10500f;           // the rev limiter cuts in here; peak power is here too
    [Tooltip("Speed, m/s, fifth gear reaches near the red line. 0 = work it out from Power and the drag.")]
    public float topSpeed = 0f;

    [Header("Air and landings")]
    [Tooltip("Pitch rate the rider can give the bike in the air, degrees a second.")]
    public float airPitch = 40f;
    [Tooltip("How strongly the nose follows the flight path, 1/s (the rider can overrule it).")]
    public float noseFollow = 0.5f;
    [Tooltip("Bottom-out impulse, m/s, that throws the rider off a square landing. A third of it gives a wobble.")]
    public float hardLanding = 5f;

    static readonly Vector3 HubF = new Vector3(0, 0.345f, 0.735f), HubR = new Vector3(0, 0.325f, -0.715f);
    static readonly Vector3 ForkAxis = new Vector3(0, 0.891f, -0.454f);
    const float RadiusF = 0.345f, RadiusR = 0.325f, Travel = 0.22f, Sag = 0.07f, Wheelbase = 1.45f, BikeMass = 117f, RiderMass = 85f;
    const float G = 9.81f, MaxLock = 36f, AirDrag = 0.42f, RollDrag = 5f;
    const float InertiaF = 0.42f, InertiaR = 0.55f, Crank = 0.012f;      // kg m^2: front wheel, back wheel, engine and clutch
    static readonly int WetId = Shader.PropertyToID("_NamcheWet");

    Rigidbody rb;
    NamchePlayer rider;
    float throttle, steerAngle, spinF, spinR, squashF, squashR, flipTime, rpm, waterCheck, waterY, parkTime;
    bool groundF, groundR, inWater, parked, pressedBack, reversing;
    Vector3 pointF, pointR, normalF = Vector3.up, normalR = Vector3.up;
    Collider hitF, hitR;
    AudioSource engine;
    Vector3 forkRest, wheelRest, spawnPos;
    Quaternion swingRest, frontRest, rearRest, spawnRot;
    bool fallen, hold;
    float health = 1f, lastAlong, gasTilt, bumpV, bump, vy, scrape, boardedAt;
    Vector3 velBefore;
    readonly Vector3[] velPast = new Vector3[16];          // the last tenth of a second or more, to feel how sudden a stop is
    readonly float[] timePast = new float[16];
    int past;
    Collider[] lying;
    ParticleSystem sparks, smoke;
    AudioSource bang;

    // the rider's hands and weight
    float steerIn, brakeIn, weightIn, leanTarget, wobble, wobbleTime;
    float useLong, accelNow, alongBefore, heldF, heldR, bodyTouch = -9f;                          // how much of each tyre's grip is in use (smoothed), and the acceleration
    // engine, clutch and gearbox
    readonly float[] ratio = new float[5];
    float omegaF, omegaR, omegaE, torquePeak, shiftUntil, nextShift;
    int gear = 1;
    bool locked, limiter;
    // tyres and ground
    float muF = 1f, muR = 1f, slide, contactRoll, bottomOut;
    float fxF, fyF, fxR, fyR, loadNowF, loadNowR;                                    // last step's tyre forces and loads
    readonly Terrain[] lastTerrain = new Terrain[2];
    readonly int[] lastCell = { -1, -1 };
    readonly float[] lastGround = { 1f, 1f };
    static readonly Dictionary<TerrainData, float[]> layerGrip = new Dictionary<TerrainData, float[]>();
    // air and landings
    float airTime, landTime, landHit, landAngle, landSlip;
    bool landing;

    public override bool Fallen { get { return fallen; } }
    public override float Health { get { return health; } }
    public override float Revs { get { return rider == null ? 0f : Mathf.Clamp01(rpm); } }
    public override int Gear { get { return reversing ? -1 : gear; } }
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ForgetGround() { layerGrip.Clear(); }

    void Awake()
    {
        Time.fixedDeltaTime = 1f / 60f;                                              // the tyres and the balance are tuned for this step
        rb = GetComponent<Rigidbody>();
        spawnPos = transform.position;
        spawnRot = transform.rotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.maxAngularVelocity = 12f;
        SetMass(false);
        Gearing();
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
            Vector3 was = VelAgo(0.1f);
            float lost = (was - Vel).magnitude;
            bodyTouch = Time.fixedTime;                                              // the frame itself is on something
            if (rider != null && !hold && lost > (at.normal.y > 0.7f ? 10f : 6f)) { velBefore = was; Fall(lost, at.normal); }
            return;
        }
        if (Speed < 2.5f || Time.time < scrape) return;
        scrape = Time.time + 0.05f;
        Burst(sparks, at.point, Vel, 3, 1.5f);
        Burst(dust, at.point, Vel * 0.2f, 1, 0.8f);
    }

    /// Keeps the velocity of every physics step with its time.
    void Remember(Vector3 v)
    {
        past = (past + 1) % velPast.Length;
        velPast[past] = v;
        timePast[past] = Time.fixedTime;
    }

    /// The velocity at least t seconds ago (or the oldest one kept), whatever the physics step is.
    Vector3 VelAgo(float t)
    {
        float at = Time.fixedTime - t;
        for (int i = 0; i < velPast.Length; i++)
        {
            int k = (past - i + velPast.Length) % velPast.Length;
            if (timePast[k] <= at) return velPast[k];
        }
        return velPast[(past + 1) % velPast.Length];
    }

    void ClearHistory()
    {
        System.Array.Clear(velPast, 0, velPast.Length);
        System.Array.Clear(timePast, 0, timePast.Length);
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
        ClearHistory();
        rb.isKinematic = false;
        SetMass(true);
        Gearing();                                                                   // Power or Max Pull may have been changed in the inspector
        rb.WakeUp();
        if (NamcheSounds.Clip("Engine_Bike") != null) engine.clip = NamcheSounds.Clip("Engine_Bike");
        engine.Play();
        gear = 1;
        locked = false;
        omegaE = idleRpm * Mathf.PI / 30f;
        rpm = idleRpm / redline;
        steerIn = brakeIn = weightIn = leanTarget = wobble = 0f;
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
        omegaF = omegaR = 0f;
        leanTarget = wobble = airTime = 0f;
        landing = false;
        ClearHistory();
    }

    bool Wheel(Vector3 hub, float radius, out float squash, out Vector3 point, out Vector3 normal, out Collider hitBy)
    {
        // three rays cover the front, middle and back of the tyre so it rolls over steps and stones
        squash = 0f;
        point = Vector3.zero;
        normal = Vector3.up;
        hitBy = null;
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
            hitBy = h.collider;
        }
        return hit;
    }

    float directness;                                                                // 1 = bars turn directly (slow), 0 = the lean steers

    void FixedUpdate()
    {
        if (parked) return;
        float dt = Time.fixedDeltaTime;
        bool free = rider != null && !hold;
        NamcheInput.BikeControls input = free ? NamcheInput.Bike : new NamcheInput.BikeControls();
        bool hand = free && NamcheInput.JumpHeld;
        Vector3 fwd = transform.forward, up = transform.up, vel = Vel;
        float along = Vector3.Dot(vel, fwd);
        velBefore = vel;
        Remember(vel);
        contactRoll = bottomOut = 0f;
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
        groundF = Wheel(HubF, RadiusF, out squashF, out pointF, out normalF, out hitF);
        groundR = Wheel(HubR, RadiusR, out squashR, out pointR, out normalR, out hitR);
        bool ground = groundF || groundR;

        // water slows the bike and kills the engine when it gets deep
        if (Time.time > waterCheck) { waterCheck = Time.time + 0.1f; inWater = NamchePlayer.Water(transform.position, out waterY); }
        float depth = inWater ? waterY - transform.position.y : 0f;
        bool drowned = depth > 0.85f;
        if (depth > 0.05f) rb.AddForce(-vel * (Mathf.Clamp01(depth) * 260f));
        bool running = rider != null && !drowned;

        float back = Controls(input, dt, along, running);
        if (rider != null)                                                           // the rider's weight moves the centre of mass
        {
            Vector3 com = new Vector3(0f, 0.62f + 0.05f * Mathf.Abs(weightIn), -0.04f - 0.14f * weightIn);
            if ((rb.centerOfMass - com).sqrMagnitude > 1e-6f) rb.centerOfMass = com;
        }
        wobble = Mathf.MoveTowards(wobble, 0f, dt * 1.4f);
        wobbleTime += dt;

        // grip under each tyre: the terrain's layers, rain, and the back brake locked for a slide
        float wet = 1f - 0.25f * Mathf.Clamp01(Shader.GetGlobalFloat(WetId));
        muF = grip * wet * (groundF ? Ground(0, hitF, pointF) : 1f);
        muR = grip * wet * 0.96f * (groundR ? Ground(1, hitR, pointR) : 1f) * (hand ? 0.8f : 1f);

        Lean(dt, along, ground);
        float loadF = Spring(groundF, squashF, HubF, 370f, 7900f, 1250f, normalF, pointF);   // 40% of the static load is preload, so a
        float loadR = Spring(groundR, squashR, HubR, 425f, 9080f, 1400f, normalR, pointR);   // tyre keeps pressing on until the wheel is fully out

        // engine, centrifugal clutch and gearbox drive the back wheel; the tyres then spin both wheels
        Gearbox(ground);
        float ratioNow = ratio[gear - 1], te = EngineTorque(running), slipBefore = omegaE - omegaR * ratioNow;
        float cap = running && !hand && brakeIn < 0.5f ? Mathf.Clamp01((omegaE * 30f / Mathf.PI - 2500f) / 2000f) * 1.4f * torquePeak : 0f;   // pulled for hard braking, and by Space so the back wheel can lock (let go with the revs up to pop it)
        if (cap <= 0f) locked = false;
        float clutch = locked ? 0f : cap * Mathf.Sign(slipBefore);
        float drive = locked ? te * ratioNow : clutch * ratioNow, inertiaR = locked ? InertiaR + Crank * ratioNow * ratioNow : InertiaR;
        // the rider feathers brakes and throttle to keep each tyre under its limit, leaving the room the corner needs
        heldF = Mathf.Lerp(heldF, loadF, 1f - Mathf.Exp(-12f * dt));                 // the rider feels the load, not each bump
        heldR = Mathf.Lerp(heldR, loadR, 1f - Mathf.Exp(-12f * dt));
        // what the corner needs from each tyre (sideways force / load = tan lean), out of a budget of 85% of the grip
        float need = Mathf.Tan(Mathf.Min(Mathf.Abs(LeanAngle), 60f) * Mathf.Deg2Rad);
        float roomF = muF * heldF * Mathf.Sqrt(Mathf.Max(0.02f, 0.72f - Sq(Mathf.Min(need / Mathf.Max(muF, 0.1f), 0.85f))));
        float roomR = muR * heldR * Mathf.Sqrt(Mathf.Max(0.02f, 0.72f - Sq(Mathf.Min(need / Mathf.Max(muR, 0.1f), 0.85f))));
        float brakeF = Feather(brakeIn * brakeForce * RadiusF, roomF * RadiusF);
        float brakeR = Feather(brakeIn * 0.45f * brakeForce * RadiusR, roomR * RadiusR) + (hand ? 2f * brakeForce * RadiusR : 0f);
        if (drive > 0f)
        {
            drive = Feather(drive, roomR * RadiusR + inertiaR * Mathf.Max(0f, accelNow) / RadiusR);   // also what spins the wheel and engine up with the bike
            if (locked) te = drive / ratioNow;                                       // closes the throttle
            else clutch = drive / ratioNow;                                          // or slips the clutch
        }
        float wasF = omegaF, wasR = omegaR, slideF = 0f, slideR = 0f;
        Vector3 steerDir = Quaternion.AngleAxis(steerAngle, normalF) * Vector3.ProjectOnPlane(fwd, normalF);   // the bars turn in the ground's plane
        loadNowF = loadF;
        loadNowR = loadR;
        fxF = fyF = fxR = fyR = 0f;
        if (groundF) slideF = Tyre(pointF, normalF, steerDir, loadF, muF, hitF, 0f, brakeF, InertiaF, ref omegaF, RadiusF, dt, out fxF, out fyF);
        else Spin(ref omegaF, InertiaF, 0f, brakeF, RadiusF, 0f, 0f, 1f, dt);
        if (groundR) slideR = Tyre(pointR, normalR, fwd, loadR, muR, hitR, drive, brakeR, inertiaR, ref omegaR, RadiusR, dt, out fxR, out fyR);
        else Spin(ref omegaR, inertiaR, drive, brakeR, RadiusR, 0f, 0f, 1f, dt);
        if (locked)
        {
            float wantE = omegaR * ratioNow, carried = te - Crank * (wantE - omegaE) / dt;   // what the clutch had to pass
            omegaE = wantE;
            if (Mathf.Abs(carried) > cap) locked = false;
        }
        else
        {
            omegaE += (te - clutch) / Crank * dt;
            if (cap > 0f && (omegaE - omegaR * ratioNow) * slipBefore <= 0f) { locked = true; omegaE = omegaR * ratioNow; }
        }
        omegaE = Mathf.Max(omegaE, 0f);
        // the wheels' spin is the frame's to give back: gas in the air lifts the nose, a brake drops it
        float kick = (InertiaF * (omegaF - wasF) + InertiaR * (omegaR - wasR)) / dt;
        rb.AddTorque(transform.right * -Mathf.Clamp(kick, -800f, 800f));

        rb.AddForce(-vel * (AirDrag * vel.magnitude + (rider == null ? 40f : RollDrag)));   // air and rolling drag
        if (back > 0f && groundR) rb.AddForce(-fwd * (back * 420f * Mathf.Clamp01((along + 2.5f) / 2.5f)));   // paddling backwards, up to 9 km/h
        slide = Mathf.Lerp(slide, Mathf.Max(slideF, slideR), 1f - Mathf.Exp(-10f * dt));
        float most = Mathf.Max(muF * loadF, 1f), mostR = Mathf.Max(muR * loadR, 1f), soon = 1f - Mathf.Exp(-12f * dt);
        useLong = Mathf.Lerp(useLong, Mathf.Clamp01(Mathf.Max(groundF ? Mathf.Abs(fxF) / most : 0f, groundR ? Mathf.Abs(fxR) / mostR : 0f)), soon);
        accelNow = Mathf.Lerp(accelNow, (along - alongBefore) / dt, soon);
        alongBefore = along;

        Vector3 w = transform.InverseTransformDirection(rb.angularVelocity);
        if (ground) Balance(Mathf.Abs(along), w);
        else Air(input, vel, w);
        if (Landing(dt, ground, vel)) return;

        // upside down or on its side: the rider comes off
        if (rider != null && !hold && Time.time > boardedAt + 1.5f && Vector3.Dot(up, normalR) < 0.35f && ground && vel.magnitude > 2f) { Fall(6f, Vector3.up); return; }
        if (rider != null && !hold && Time.time > boardedAt + 1.5f && Vector3.Dot(up, Vector3.up) < 0.3f && (ground || Time.fixedTime - bodyTouch < 0.1f)) { Fall(6f, Vector3.up); return; }   // lying on its side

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
        spinF = (spinF + omegaF * dt * Mathf.Rad2Deg) % 360f;
        spinR = (spinR + omegaR * dt * Mathf.Rad2Deg) % 360f;
    }

    /// Ramps the keys, sorts out brake and reverse, and returns how hard the rider paddles backwards.
    float Controls(NamcheInput.BikeControls c, float dt, float along, bool running)
    {
        float fast = Mathf.Clamp01(Mathf.Abs(along) / 30f);
        if (c.steerKey)
        {
            if (steerIn * c.steer < 0f) steerIn = Mathf.MoveTowards(steerIn, 0f, dt / keySteerReturn);       // the other way: back to the middle first
            else steerIn = Mathf.MoveTowards(steerIn, c.steer, dt / Mathf.Lerp(keySteerTime.x, keySteerTime.y, fast));   // slower at speed
        }
        else if (Mathf.Abs(c.steer) > 0.001f) steerIn = c.steer;                     // the stick is analog already
        else steerIn = Mathf.MoveTowards(steerIn, 0f, dt / keySteerReturn);
        weightIn = Mathf.MoveTowards(weightIn, c.weight, dt * 5f);

        float gas = c.throttle, stop = 0f, back = 0f;
        bool pressBack = c.brake > 0.05f;                                            // brakes to a stop; let go and press again to go backwards
        if (pressBack && !pressedBack) reversing = along < 0.6f && gas < 0.05f;
        if (gas > 0.05f) reversing = false;
        pressedBack = pressBack;
        if (pressBack && !reversing) stop = c.brake;
        else if (pressBack && along > -2.5f) back = c.brake;
        else if ((!pressBack && gas < 0.05f && along < -0.3f) || along < -2.5f) stop = 0.6f;   // never run away backwards down a hill
        if (!running) { gas = back = 0f; stop = Mathf.Max(stop, 0.35f); }
        if (rider != null && gas < 0.05f && c.brake < 0.05f && Mathf.Abs(along) < 1.5f) stop = Mathf.Max(stop, 0.5f);   // hold still on a slope
        brakeIn = Mathf.MoveTowards(brakeIn, stop, dt / (stop > brakeIn ? Mathf.Max(brakeRamp, 0.01f) : 0.05f));
        throttle = Mathf.MoveTowards(throttle, reversing ? 0f : gas, dt * (gas > throttle ? 6f : 10f));
        return back;
    }

    /// The lean the rider asks for, and the steering that goes with it.
    void Lean(float dt, float along, bool ground)
    {
        float v = Mathf.Abs(along), lean = -LeanAngle;                               // right = positive from here on, like the steering
        float most = Mathf.Lerp(slowLean, Mathf.Atan(corner / G) * Mathf.Rad2Deg, Mathf.Clamp01((v - 3f) / 12f));
        float sideways = Mathf.Min(muF, muR) * cornerGrip * Mathf.Sqrt(Mathf.Max(0.1f, 1f - Sq(useLong)));   // grip left for cornering by this surface, throttle and brakes
        most = Mathf.Min(most, Mathf.Atan(sideways) * Mathf.Rad2Deg);
        leanTarget = Mathf.MoveTowards(leanTarget, steerIn * most, Mathf.Lerp(rollRate.x, rollRate.y, Mathf.Clamp01(v / 35f)) * dt);   // rolls slower at speed
        directness = 1f - Mathf.Clamp01((v - directBelow + 1f) / 2f);
        if (!ground) { steerAngle = Mathf.MoveTowards(steerAngle, steerIn * 8f, 200f * dt); return; }
        float vv = Mathf.Max(along * along, 1f);
        float holdLean = Mathf.Atan(Wheelbase * G * Mathf.Tan(Mathf.Clamp(lean, -60f, 60f) * Mathf.Deg2Rad) / vv) * Mathf.Rad2Deg;   // the steer that holds this lean at this speed
        float counter = Mathf.Clamp((lean - leanTarget) * counterSteer, -4f, 4f) * Mathf.Clamp01((v - 3f) / 4f);                  // the other way while the lean is still coming
        Vector3 flatV = Vector3.ProjectOnPlane(Vel, Vector3.up), flatF = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        float drift = flatV.magnitude > 3f && along > 0f ? Vector3.SignedAngle(flatV, flatF, Vector3.up) : 0f;   // + = nose right of where it is going
        float caught = -Mathf.Sign(drift) * Mathf.Max(0f, Mathf.Abs(drift) - 3f) * catchSlide;                   // steer into a slide
        float want = Mathf.Lerp(holdLean + counter + caught, steerIn * MaxLock, directness);
        if (wobble > 0.01f) want += wobble * 7f * Mathf.Sin(wobbleTime * 44f);        // a shaking front after a heavy landing, 7 times a second
        steerAngle = Mathf.MoveTowards(steerAngle, Mathf.Clamp(want, -MaxLock, MaxLock), 260f * dt);
    }

    /// The rider's balance: a PD on the roll axis toward the wanted lean, stiffer when slow. It rolls the bike about the
    /// line where the tyres touch the ground, not about its middle: a torque for the body's own roll inertia and a force
    /// at the centre of mass for the arc it swings through, so the wheels stay loaded as it leans in.
    /// The rider also soaks up most of the tyres' tipping moment while they grip; as they slide that help fades and the
    /// bike can go down.
    void Balance(float v, Vector3 w)
    {
        float lean = -LeanAngle, foot = rider != null ? rider.body.footL : 0f;
        float along = Vector3.Dot(Vel, transform.forward);
        float slowLeanNow = Mathf.Atan(along * along * Mathf.Tan(steerAngle * Mathf.Deg2Rad) / (Wheelbase * G)) * Mathf.Rad2Deg - 5f * foot;   // rests on the left foot when stopped
        float want = Mathf.Lerp(leanTarget, slowLeanNow, directness);
        float share = balance * (1f - 0.6f * slide);
        float h = rb.centerOfMass.y, pivot = rb.inertiaTensor.z + rb.mass * h * h;     // roll inertia about the tyres' line
        float wn = Mathf.Lerp(balanceFreq.x, balanceFreq.y, Mathf.Clamp01(v / 35f));
        float err = Mathf.DeltaAngle(lean, want) * Mathf.Deg2Rad, most = 1800f / pivot;   // the rider's strength
        float alpha = Mathf.Clamp(wn * wn * err + 2f * wn * w.z, -most, most);     // roll acceleration to the right; w.z is the roll rate to the left
        Vector3 axis = transform.forward, r = transform.up * h, roll = axis * w.z;
        rb.AddTorque(-axis * (rb.inertiaTensor.z * alpha + share * contactRoll));
        rb.AddForce(rb.mass * (Vector3.Cross(-axis * alpha, r) + Vector3.Cross(roll, Vector3.Cross(roll, r))));
        rb.AddRelativeTorque(new Vector3(-weightIn * 3f - w.x * 3f, 0f, 0f), ForceMode.Acceleration);   // weight back lifts the nose; arms and legs soak up pitching
    }

    /// In the air: the rider pitches the bike (W/S, Shift/Ctrl or the stick) and can yaw and roll it a little;
    /// the nose drifts gently along the flight path, and the bike levels itself for the landing.
    void Air(NamcheInput.BikeControls c, Vector3 vel, Vector3 w)
    {
        Vector3 fwd = transform.forward;
        float pitchIn = Mathf.Clamp(-weightIn + (c.throttleKey ? 1f : 0f) - (c.brakeKey ? 1f : 0f), -1f, 1f);   // + = nose down
        float nose = Vector3.SignedAngle(Vector3.ProjectOnPlane(fwd, Vector3.up), fwd, transform.right) * Mathf.Deg2Rad;
        float path = Mathf.Clamp(Mathf.Atan2(-vel.y, Mathf.Max(6f, new Vector2(vel.x, vel.z).magnitude)), -0.5f, 0.6f);
        float pitchRate = pitchIn * airPitch * Mathf.Deg2Rad + (path - nose) * noseFollow;
        float lean = -LeanAngle * Mathf.Deg2Rad, rollWant = steerIn * 0.5f - lean * 1.5f * (1f - Mathf.Abs(steerIn));   // right = positive
        Vector3 acc = new Vector3((pitchRate - w.x) * 5f, (steerIn * 0.26f - w.y) * 3f, (-rollWant - w.z) * 4f);
        rb.AddRelativeTorque(acc, ForceMode.Acceleration);
    }

    /// A landing through the wheels: how hard the suspension bottomed out, and how square the bike met the ground.
    /// Mild: the front shakes for a moment. Hard: the rider comes off. Returns true when he did.
    bool Landing(float dt, bool ground, Vector3 vel)
    {
        if (!ground) { airTime += dt; return false; }
        if (airTime > 0.3f && !landing)
        {
            Vector3 n = groundR ? normalR : normalF;
            Vector3 flatV = Vector3.ProjectOnPlane(vel, n), flatF = Vector3.ProjectOnPlane(transform.forward, n);
            landing = true;
            landTime = landHit = 0f;
            landAngle = Vector3.Angle(transform.up, n);
            landSlip = flatV.magnitude > 3f ? Vector3.Angle(flatV, flatF) : 0f;
        }
        airTime = 0f;
        if (!landing) return false;
        landTime += dt;
        landHit += bottomOut / rb.mass;
        if (landTime < 0.25f && landHit < hardLanding) return false;
        landing = false;
        float hard = landHit / Mathf.Max(hardLanding, 0.5f) + Mathf.Max(0f, landAngle - 20f) / 30f + Mathf.Max(0f, landSlip - 25f) / 45f;
        if (hard >= 1f && rider != null && !hold) { Fall(4f + landHit * 2f, groundR ? normalR : normalF); return true; }
        if (hard > 0.33f)
        {
            wobble = Mathf.Max(wobble, Mathf.Clamp01(hard));
            wobbleTime = 0f;
            if (rider != null) rider.Shake(hard * 0.25f);
        }
        return false;
    }

    /// One preloaded spring and its damper (about 1.5 Hz in heave with the rider on). The force goes along the ground's
    /// normal at the contact, nowhere else, so it gives no free sideways grip. The damper reads how fast the hub closes on
    /// the ground (smooth, unlike the change in ray length when the contact hops between rays). On rebound it never takes
    /// away more than 60% of the spring's force: a real wheel's own weight keeps the tyre pressed down while the frame
    /// lifts, and without this the tyre would lose its grip on every bump. Bump-stop force is added up for the landing check.
    float Spring(bool on, float squash, Vector3 hub, float preload, float k, float c, Vector3 n, Vector3 at)
    {
        if (!on) return 0f;
        float closing = -Vector3.Dot(rb.GetPointVelocity(transform.TransformPoint(hub)), n) / Mathf.Max(Vector3.Dot(transform.up, n), 0.5f);
        float spring = preload + k * squash;
        float f = spring + Mathf.Max(c * Mathf.Clamp(closing, -3f, 3f), -0.6f * spring);
        float stop = squash > Travel ? (squash - Travel) * 60000f : 0f;              // bump stop
        f = Mathf.Clamp(f + stop, 0f, 14000f);
        bottomOut += Mathf.Min(stop, f) * Time.fixedDeltaTime;
        Push(n * f, at);
        return f;
    }

    /// A force at a contact, adding up its tipping moment about the bike's long axis for the rider's balance.
    void Push(Vector3 force, Vector3 at)
    {
        rb.AddForceAtPosition(force, at);
        contactRoll += Vector3.Dot(Vector3.Cross(at - rb.worldCenterOfMass, force), transform.forward);
    }

    static float Sq(float x) { return x * x; }

    /// What the rider really asks of a brake or the throttle: up to the limit, or past it by as much as riderHelp allows.
    float Feather(float asked, float limit) { return asked <= limit ? asked : Mathf.Lerp(asked, Mathf.Max(limit, 0f), riderHelp); }

    /// One tyre at its contact. Lengthways force from slip ratio, solved together with the wheel's spin; sideways force
    /// from slip angle (mu Fz sin(C atan(B alpha))). The lengthways force takes its share of the grip first and the
    /// sideways force gets what is left of the friction ellipse (never under a fifth). Both are solved implicitly against
    /// the mass the tyre really feels, so a stiff tyre cannot overshoot and flip the slip every step.
    /// Returns how much it slides, 0 to 1.
    float Tyre(Vector3 p, Vector3 n, Vector3 dir, float load, float mu, Collider on, float drive, float brake, float inertia, ref float omega, float radius, float dt, out float fx, out float fy)
    {
        dir = Vector3.ProjectOnPlane(dir, n).normalized;
        Vector3 side = Vector3.Cross(n, dir), v = rb.GetPointVelocity(p);
        if (on != null && on.attachedRigidbody != null) v -= on.attachedRigidbody.GetPointVelocity(p);   // riding on something that moves
        float vx = Vector3.Dot(v, dir), vy = Vector3.Dot(v, side), most = mu * load;
        fx = Spin(ref omega, inertia, drive, brake, radius, vx, most, EffectiveMass(p, dir, 1f) * (groundF && groundR ? 0.5f : 1f), dt);   // both tyres push the same body along: each gets half of it
        float left = most * Mathf.Sqrt(Mathf.Max(0.04f, 1f - Sq(fx / Mathf.Max(most, 1f))));
        fy = Side(vx, vy, most, EffectiveMass(p, side, 1f - balance * (1f - 0.6f * slide)), dt, left);
        Push(dir * fx + side * fy, p);
        return Mathf.Clamp01(Mathf.Max(Mathf.Abs(vy) - 0.8f, Mathf.Abs(omega * radius - vx) - 1.5f) / 3f);
    }

    /// Sideways tyre force from the slip angle, taken implicitly: the force is the one the slip will have once that
    /// force has acted on the mass at the tyre for this step.
    float Side(float vx, float vy, float most, float mass, float dt, float cap)
    {
        float vref = Mathf.Max(Mathf.Abs(vx), 0.6f), x = vy / vref, alpha = Mathf.Atan(x);
        float b = sideCurve.x, c = sideCurve.y, s = Mathf.Atan(b * alpha);
        float f0 = -most * Mathf.Sin(c * s);
        float slope = Mathf.Max(0f, most * c * Mathf.Cos(c * s) * b / (1f + b * b * alpha * alpha) / (vref * (1f + x * x)));   // newtons per m/s of sideways slip
        return Mathf.Clamp(f0 / (1f + slope * dt / mass), -cap, cap);
    }

    /// Spins a wheel through one physics step in four small steps and returns the mean lengthways tyre force.
    /// Each small step is implicit in both the wheel's spin and the bike's speed at the tyre (linearised slip curve),
    /// so spinning up, locking and rolling are all stable at 60 Hz. A brake that can hold the wheel holds it still.
    /// With no load (in the air) it just spins the wheel with the drive and the brake.
    float Spin(ref float w, float inertia, float drive, float brake, float r, float vx, float most, float mass, float dt)
    {
        const int Steps = 4;
        float h = dt / Steps, sum = 0f, b = lengthCurve.x, c = lengthCurve.y;
        for (int i = 0; i < Steps; i++)
        {
            float vref = Mathf.Max(Mathf.Abs(vx), 1.5f), k = (w * r - vx) / vref, s = Mathf.Atan(b * k);
            float f0 = most * Mathf.Sin(c * s);
            float df = Mathf.Max(0f, most * c * Mathf.Cos(c * s) * b / (1f + b * b * k * k)) / vref;   // newtons per m/s of slip speed
            float a = df * r, damp = 1f + a * h * r / inertia + df * h / mass;
            float t = drive - Mathf.Sign(w) * brake;
            float f = (f0 + a * h * t / inertia) / damp;
            float next = w + h / inertia * (t - r * f);
            if (brake > 0f && (next * w < 0f || Mathf.Abs(w) < 0.01f))              // the brake grabs: can it hold the wheel still?
            {
                float held = (f0 - a * w) / (1f + df * h / mass);
                float need = drive - r * held + inertia * w / h;
                if (Mathf.Abs(need) <= brake) { f = held; next = 0f; }
                else
                {
                    t = drive - Mathf.Sign(need) * brake;
                    f = (f0 + a * h * t / inertia) / damp;
                    next = w + h / inertia * (t - r * f);
                }
            }
            if (most > 0f && Mathf.Abs(f) > most)                                    // the slip curve never gives more than mu Fz
            {
                f = Mathf.Sign(f) * most;
                if (next != 0f) next = w + h / inertia * (t - r * f);
            }
            w = next;
            vx += h / mass * f;
            sum += f;
        }
        return sum / Steps;
    }

    /// The mass a push along dir at p really meets: the bike's mass plus the pitch, yaw and roll the push causes.
    /// rollPart is the share of the roll that is not taken up by the rider.
    float EffectiveMass(Vector3 p, Vector3 dir, float rollPart)
    {
        Vector3 c = transform.InverseTransformDirection(Vector3.Cross(p - rb.worldCenterOfMass, dir)), i = rb.inertiaTensor;   // the tensor is not rotated
        return 1f / (1f / rb.mass + c.x * c.x / i.x + c.y * c.y / i.y + rollPart * c.z * c.z / i.z);
    }

    /// Torque against rpm / red line: 60% at idle, full from 62%, 78% at the red line.
    static float Shape(float r)
    {
        return r < 0.62f ? Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, (r - 0.12f) / 0.5f)) : Mathf.Lerp(1f, 0.78f, (r - 0.62f) / 0.38f);
    }

    /// Torque peak and the five ratios (gearbox and chain together) from Power and Max Pull: first gear gives Max Pull
    /// at the torque peak; fifth reaches the red line just past the speed where Power meets the drag.
    void Gearing()
    {
        float red = redline * Mathf.PI / 30f, best = 0f;
        for (int i = 1; i <= 20; i++) best = Mathf.Max(best, Shape(i / 20f) * i / 20f);
        torquePeak = power / Mathf.Max(best * red, 1f);
        float top = topSpeed > 1f ? topSpeed : TopSpeed(power * 0.9f);
        float last = red * RadiusR / (top * 1.04f), first = Mathf.Max(maxPull * RadiusR / Mathf.Max(torquePeak, 0.1f), last * 1.6f);
        for (int i = 0; i < 5; i++) ratio[i] = first * Mathf.Pow(last / first, i / 4f);
    }

    /// The speed at which p watts just balance the air and rolling drag.
    static float TopSpeed(float p)
    {
        float v = 30f;
        for (int i = 0; i < 12; i++) v = Mathf.Max(5f, v - (AirDrag * v * v * v + RollDrag * v * v - p) / (3f * AirDrag * v * v + 2f * RollDrag * v));
        return v;
    }

    /// Net torque at the crank: combustion for the throttle less friction (that is the engine braking), with the
    /// idle screw, the rev limiter and the short cut while a gear changes.
    float EngineTorque(bool running)
    {
        float rpmE = omegaE * 30f / Mathf.PI, r = rpmE / redline;
        float friction = torquePeak * (0.06f + 0.3f * r * r);
        if (!running) return -friction;
        if (rpmE > redline) limiter = true;
        else if (rpmE < redline - 350f) limiter = false;
        float open = limiter || Time.fixedTime < shiftUntil ? 0f : throttle;
        float fire = open * (torquePeak * Shape(r) * Mathf.Lerp(0.45f, 1f, health) + friction);
        float idle = torquePeak * 0.7f * Mathf.Clamp01((idleRpm * 1.1f - rpmE) / 400f);
        return Mathf.Max(fire, idle) - friction;
    }

    /// Automatic five-speed: up near the red line (earlier on part throttle, never while braking), down when the revs
    /// fall (earlier under braking, for engine braking). Shifts match the engine to the wheel and cut the power briefly.
    void Gearbox(bool ground)
    {
        if (!ground || reversing || Time.fixedTime < nextShift) return;
        float wheel = omegaR * 30f / Mathf.PI;                                       // back wheel rpm
        float up = Mathf.Lerp(0.6f, 0.95f, throttle) * redline, down = Mathf.Lerp(0.3f, 0.5f, brakeIn) * redline;
        int was = gear;
        if (gear < 5 && brakeIn < 0.1f && wheel * ratio[gear - 1] > up) gear++;
        else if (gear > 1 && wheel * ratio[gear - 1] < down && wheel * ratio[gear - 2] < 0.9f * redline) gear--;
        if (gear == was) return;
        shiftUntil = Time.fixedTime + 0.1f;
        nextShift = Time.fixedTime + 0.45f;
        if (locked) omegaE = omegaR * ratio[gear - 1];
    }

    /// Grip of the ground under a wheel, from the terrain's layer weights at the contact (cached per terrain and per
    /// alphamap cell). Meshes such as rocks, bridges and floors count as rock.
    float Ground(int wheel, Collider on, Vector3 p)
    {
        if (!(on is TerrainCollider)) return 1f;
        Terrain t = lastTerrain[wheel];
        if (t == null || !Inside(t, p))
        {
            t = null;
            foreach (Terrain a in Terrain.activeTerrains) if (a != null && Inside(a, p)) { t = a; break; }
            lastTerrain[wheel] = t;
            lastCell[wheel] = -1;
            if (t == null) return 1f;
        }
        TerrainData d = t.terrainData;
        Vector3 q = p - t.GetPosition();
        int x = Mathf.Clamp((int)(q.x / d.size.x * d.alphamapWidth), 0, d.alphamapWidth - 1), z = Mathf.Clamp((int)(q.z / d.size.z * d.alphamapHeight), 0, d.alphamapHeight - 1);
        int cell = z * d.alphamapWidth + x;
        if (cell == lastCell[wheel]) return lastGround[wheel];
        float[] g = LayerGrip(d);
        float[,,] a3 = d.GetAlphamaps(x, z, 1, 1);
        float sum = 0f, weight = 0f;
        for (int i = 0; i < g.Length && i < a3.GetLength(2); i++) { sum += a3[0, 0, i] * g[i]; weight += a3[0, 0, i]; }
        lastCell[wheel] = cell;
        return lastGround[wheel] = weight > 0.01f ? sum / weight : 0.8f;
    }

    static bool Inside(Terrain t, Vector3 p)
    {
        Vector3 o = t.GetPosition(), s = t.terrainData.size;
        return p.x >= o.x && p.z >= o.z && p.x <= o.x + s.x && p.z <= o.z + s.z;
    }

    static float[] LayerGrip(TerrainData d)
    {
        float[] g;
        if (layerGrip.TryGetValue(d, out g)) return g;
        TerrainLayer[] l = d.terrainLayers;
        g = new float[l.Length];
        for (int i = 0; i < l.Length; i++) g[i] = LayerGrip(l[i] != null ? l[i].name : "");
        layerGrip[d] = g;
        return g;
    }

    /// Grip of each kind of ground the map is painted with, against dry rock.
    static float LayerGrip(string layer)
    {
        switch (layer.ToLowerInvariant())
        {
            case "rock": return 1f;
            case "path": return 0.9f;
            case "grass": case "drygrass": return 0.75f;
            case "forest": case "autumn": return 0.7f;
            case "scree": case "riverbed": return 0.55f;
            case "snow": return 0.4f;
            default: return 0.8f;
        }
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

        float speed = Speed, dt = Time.deltaTime;
        rpm = Mathf.Lerp(rpm, omegaE * 30f / Mathf.PI / redline, 1f - Mathf.Exp(-20f * dt));   // the engine's real revs, for the sound and the dial
        engine.pitch = (0.85f + rpm * 3.1f) * (health < 0.4f ? 0.93f + 0.07f * Mathf.Sin(Time.time * 31f) : 1f);
        engine.volume = Mathf.Lerp(0.28f, 0.75f, throttle);
        Feet(dt, speed);
        rider.body.rideLean = Mathf.Lerp(rider.body.rideLean, Mathf.Clamp(-LeanAngle / 40f, -1f, 1f), 1f - Mathf.Exp(-6f * dt));
        float stand = !Grounded ? 1f : Mathf.Clamp01((speed - 9f) / 10f) * 0.55f;     // stands on the pegs for jumps and speed
        rider.body.rideCrouch = Mathf.Lerp(rider.body.rideCrouch, stand, 1f - Mathf.Exp(-5f * dt));
        if (dust != null)
        {
            ParticleSystem.EmissionModule e = dust.emission;
            e.rateOverTime = groundR && !inWater ? Mathf.Clamp(speed * 1.6f + slide * 40f + throttle * 8f * Mathf.Clamp01(speed), 0f, 55f) : 0f;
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
        b.surge = Mathf.Clamp(gasTilt - weightIn * 0.6f, -1f, 1f);                                         // thrown by the brakes, or leaning on purpose
        float up = (Vel.y - vy) / Mathf.Max(dt, 0.004f);                                                    // legs and arms soak up bumps
        vy = Vel.y;
        bumpV += (-bump * 220f - bumpV * 17f - Mathf.Clamp(up, -30f, 30f) * 0.35f) * Mathf.Min(dt, 0.033f);
        bump = Mathf.Clamp(bump + bumpV * Mathf.Min(dt, 0.033f), -0.09f, 0.07f);
        b.bump = bump;
    }
}
