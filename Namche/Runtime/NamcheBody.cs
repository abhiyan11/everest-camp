using System.Collections.Generic;
using UnityEngine;

/// Moves the climber's skeleton from code: idle, walk, run, jump, swim and riding, with feet that follow the ground.
public class NamcheBody : MonoBehaviour
{
    public enum Mode { Ground, Air, Swim, Ride, Drive }

    [HideInInspector] public Mode mode;
    [HideInInspector] public float speed;                // metres per second along the ground
    [HideInInspector] public float turn;                 // -1 to 1
    [HideInInspector] public Transform gripL, gripR, pegL, pegR;
    [HideInInspector] public float rideLean, rideCrouch;
    [HideInInspector] public float mount = 1f;           // 0 = standing to the left of the bike, 1 = in the saddle
    [HideInInspector] public float footL, footR;         // 1 = foot off the peg and on the ground
    [HideInInspector] public float kickL, kickR;         // 1 = leg stretched out in a slow, sharp turn
    [HideInInspector] public float surge, bump;          // weight thrown forward by the brakes, and up and down by the ground
    [HideInInspector] public float wheelTurn, pedal;     // driving: degrees at the steering wheel, and the right foot
    [HideInInspector] public Vector3 seat, wheelAt;      // in the vehicle's own space
    public System.Action<float> step;                    // a foot touches the ground; the value is the speed
    public Material hidden;                              // worn by the backpack while he sits in a car
    public NamcheRagdoll ragdoll;
    public GameObject[] iceAxe = new GameObject[0];
    public bool extra;                                   // a villager: no ragdoll
    [HideInInspector] public float sit, greet, talk, look;   // villagers: on a bench, hands together, a hand that talks, and the head turned by this many degrees
    [HideInInspector] public float work, pray, shelter, carry, wave, startle;   // villagers: digging, praying hands, a hand over the head in rain, holding the basket straps, waving, a jump of fright
    [HideInInspector] public float guard, salute, stagger;                  // fists up, a namaste before the fight, and rocked back by a blow (0 to 1)
    [HideInInspector] public NamcheFight.Move strike;                       // the blow being thrown
    [HideInInspector] public float strikeAt;                                // and how far it is, 0 to 1
    [HideInInspector] public float vault;                                   // climbing over a wall: 0 to 1, 0 = not
    [HideInInspector] public Vector3 vaultEdge;                             // the top of that wall, in the world
    [HideInInspector] public float aim, aimPitch, kick, slash, reload;   // weapon: 1 = at the shoulder, degrees down, recoil, the swing of the knife and the reloading from 0 to 1
    Transform gun;
    Vector3 fore;
    bool knife, small;

    static readonly string[] Names = { "Hips", "Spine", "Chest", "Neck", "Head", "UpperArmL", "LowerArmL", "HandL", "FingersL", "UpperArmR", "LowerArmR", "HandR", "ThighL", "ShinL", "FootL", "ToeL", "ThighR", "ShinR", "FootR", "ToeR" };
    const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, ArmL = 5, HandL = 7, FingersL = 8, ArmR = 9, LegL = 12, LegR = 16;
    readonly Transform[] bone = new Transform[20];
    readonly Quaternion[] restRot = new Quaternion[20];
    readonly Vector3[] restPos = new Vector3[20];
    private float strideFactor = 1f, idleOffset;
    public void SetGait(float length, float offset)
    {
        strideFactor = Mathf.Clamp(length, .88f, 1.12f);
        idleOffset = offset;
        breathAt = Mathf.Repeat(offset, 2f * Mathf.PI);
    }

    float phase, smooth, air, swim, lift0, lift1, drop;
    bool ready;
    readonly Quaternion[] wasRot = new Quaternion[20];
    Vector3 wasHips, fromAt;
    Quaternion fromRot = Quaternion.identity;
    float blend;
    int lastHalf;
    readonly Quaternion[] nowRot = new Quaternion[20];
    bool blendWorld, sensed;
    float blendTime = 0.9f, steady, falling, squat, squatV, rest, restFor, breathAt, bend;
    float climbFast, climbSlow, corner, cornerV, lastYaw, sway, swayV, nod, nodV;
    Vector3 lastAt, slope0, slope1;                      // slope: which way the ground under each foot leans
    Mode wasMode, shownMode;
    NamchePlayer climber;
    readonly Dictionary<Renderer, Material[]> worn = new Dictionary<Renderer, Material[]>();

    void Awake()
    {
        Dictionary<string, Transform> all = new Dictionary<string, Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (!all.ContainsKey(t.name)) all[t.name] = t;
        Quaternion inv = Quaternion.Inverse(transform.rotation);
        for (int i = 0; i < Names.Length; i++)
        {
            if (!all.TryGetValue(Names[i], out bone[i])) { Debug.LogWarning("[Namche] the climber has no bone " + Names[i]); return; }
            restRot[i] = inv * bone[i].rotation;
            restPos[i] = transform.InverseTransformPoint(bone[i].position);
        }
        ready = true;
        climber = GetComponentInParent<NamchePlayer>();
        if (extra) return;
        ragdoll = gameObject.AddComponent<NamcheRagdoll>();
        ragdoll.Build(n => all[n]);
    }

    /// Turns a bone by q from its rest pose, in the climber's own space.
    void Turn(int b, Quaternion q) { bone[b].rotation = transform.rotation * q * restRot[b]; }

    void Aim(int b, Vector3 restDir, Vector3 restPole, Vector3 dir, Vector3 pole)
    {
        Turn(b, Quaternion.LookRotation(dir, pole) * Quaternion.Inverse(Quaternion.LookRotation(restDir, restPole)));
    }

    /// Two-bone reach. target and pole are in the climber's own space.
    void Reach(int b, Vector3 target, Vector3 pole, Vector3 restPole)
    {
        Vector3 a = transform.InverseTransformPoint(bone[b].position), d = target - a;
        float l1 = (restPos[b + 1] - restPos[b]).magnitude, l2 = (restPos[b + 2] - restPos[b + 1]).magnitude;
        float len = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + 0.02f, (l1 + l2) * 0.998f);
        d.Normalize();
        Vector3 side = Vector3.ProjectOnPlane(pole, d).normalized;
        float cos = Mathf.Clamp((l1 * l1 + len * len - l2 * l2) / (2f * l1 * len), -1f, 1f);
        Vector3 joint = a + d * (l1 * cos) + side * (l1 * Mathf.Sqrt(1f - cos * cos)), end = a + d * len;
        Aim(b, restPos[b + 1] - restPos[b], restPole, joint - a, side);
        Aim(b + 1, restPos[b + 2] - restPos[b + 1], restPole, end - joint, side);
    }

    void Foot(int leg, float pitch, float toe, float yaw)
    {
        Turn(leg + 2, Quaternion.Euler(pitch, yaw, 0));
        Turn(leg + 3, Quaternion.Euler(pitch + toe, yaw, 0));
    }

    /// dir: where the fingers point. back: where the back of the hand faces.
    void Hand(int hand, Vector3 dir, Vector3 back)
    {
        bool left = hand == HandL;
        Aim(hand, left ? Vector3.left : Vector3.right, left ? Vector3.up : Vector3.back, dir, back);
    }

    void Fingers(float curl)
    {
        Quaternion q = Quaternion.Inverse(transform.rotation) * bone[HandL].rotation * Quaternion.Inverse(restRot[HandL]);
        Vector3 d = q * Vector3.left, palm = q * Vector3.down;
        Vector3 dir = (d * (1f - curl) + palm * curl).normalized;
        Aim(FingersL, Vector3.left, Vector3.up, dir, (d * curl - palm * (1f - curl)).normalized);
    }

    static float Smooth(float a) { a = Mathf.Clamp01(a); return a * a * (3f - 2f * a); }

    /// Remembers the pose of this moment, so that the next one is reached smoothly.
    public void BlendFromHere()
    {
        if (!ready) return;
        Remember(0.9f);
        blendWorld = true;                                // he is about to be moved to where he lies
    }

    void Remember(float seconds)
    {
        Quaternion inv = Quaternion.Inverse(transform.rotation);
        for (int i = 0; i < bone.Length; i++) wasRot[i] = inv * bone[i].rotation;
        wasHips = transform.InverseTransformPoint(bone[Hips].position);
        fromRot = transform.rotation;
        fromAt = transform.position;
        blend = 1f;
        blendTime = seconds;
    }

    void LateUpdate()
    {
        if (!ready || Time.timeScale == 0f || (ragdoll != null && ragdoll.Active)) return;
        bool sat = shownMode == Mode.Ride || shownMode == Mode.Drive, sits = mode == Mode.Ride || mode == Mode.Drive;
        if (sat != sits && blend <= 0f) { Remember(0.3f); blendWorld = false; }         // no jump in the pose when he gets on or off
        shownMode = mode;
        if (blendWorld)                                   // from where he lay, seen from where he stands now
        {
            blendWorld = false;
            Quaternion move = Quaternion.Inverse(transform.rotation) * fromRot;
            for (int i = 0; i < bone.Length; i++) wasRot[i] = move * wasRot[i];
            wasHips = transform.InverseTransformPoint(fromAt + fromRot * wasHips);
        }
        Pose();
        if (blend <= 0f) return;
        blend -= Time.deltaTime / blendTime;
        float k = Smooth(blend);
        for (int i = 0; i < bone.Length; i++) nowRot[i] = bone[i].rotation;
        bone[Hips].position = Vector3.Lerp(bone[Hips].position, transform.TransformPoint(wasHips), k);
        for (int i = 0; i < bone.Length; i++) bone[i].rotation = Quaternion.Slerp(nowRot[i], transform.rotation * wasRot[i], k);
    }

    // ------------------------------------------------------------------ small helpers for natural motion

    static float Ease(float rate, float dt) { return 1f - Mathf.Exp(-rate * dt); }

    /// A weight on a spring. Looks the same at any frame rate. damp: 1 = no overshoot, less = it swings.
    static void Spring(ref float x, ref float v, float target, float stiff, float damp, float dt)
    {
        int n = Mathf.Clamp(Mathf.CeilToInt(dt * 240f), 1, 24);
        float h = dt / n, f = 1f + 2f * h * damp * stiff, hh = h * stiff * stiff;
        for (int i = 0; i < n; i++)
        {
            float k = 1f / (f + h * hh);
            x = (f * x + h * v + h * hh * target) * k;
            v = (v + hh * (target - x)) * k;
        }
    }

    /// A smooth closed path through four points; s goes from 0 to 1.
    static Vector3 Loop(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float s)
    {
        s = (s - Mathf.Floor(s)) * 4f;
        int i = Mathf.Min((int)s, 3);
        float t = s - i;
        Vector3 p0 = i == 0 ? d : i == 1 ? a : i == 2 ? b : c, p1 = i == 0 ? a : i == 1 ? b : i == 2 ? c : d;
        Vector3 p2 = i == 0 ? b : i == 1 ? c : i == 2 ? d : a, p3 = i == 0 ? c : i == 1 ? d : i == 2 ? a : b;
        Vector3 m1 = (p2 - p0) * 0.5f, m2 = (p3 - p1) * 0.5f;
        float t2 = t * t, t3 = t2 * t;
        return p1 * (2f * t3 - 3f * t2 + 1f) + m1 * (t3 - 2f * t2 + t) + p2 * (3f * t2 - 2f * t3) + m2 * (t3 - t2);
    }

    /// Slow wandering between -1 and 1 that rests in the middle most of the time.
    static float Wander(float t, float calm)
    {
        float n = (Mathf.PerlinNoise(t, 7.3f) - 0.5f) * 2.4f;
        return Mathf.Sign(n) * Smooth((Mathf.Abs(n) - calm) / (1f - calm));
    }

    /// How he is really moving through the world: up and down, and how hard he is pushed sideways in a corner.
    void Sense(float dt)
    {
        Vector3 at = transform.position, d = at - lastAt;
        float yaw = transform.eulerAngles.y, spin = Mathf.DeltaAngle(lastYaw, yaw) * Mathf.Deg2Rad;
        lastAt = at;
        lastYaw = yaw;
        if (!sensed || dt <= 0f || d.sqrMagnitude > 40f) { sensed = true; climbFast = climbSlow = corner = cornerV = 0f; return; }       // the first frame, or he travelled
        float v = Mathf.Clamp(d.y / dt, -40f, 40f), ahead = Vector3.Dot(d, transform.forward) / dt;
        climbFast = Mathf.Lerp(climbFast, v, Ease(25f, dt));
        climbSlow = Mathf.Lerp(climbSlow, v, Ease(5f, dt));
        Spring(ref corner, ref cornerV, Mathf.Clamp(spin / dt * ahead / 7f, -1f, 1f), 7f, 0.7f, dt);
    }

    void Pose()
    {
        float dt = Time.deltaTime;
        Sense(dt);
        smooth = Mathf.Lerp(smooth, speed, Ease(11f, dt));
        steady = Mathf.Lerp(steady, smooth, Ease(4f, dt));
        air = Mathf.MoveTowards(air, mode == Mode.Air ? 1f : 0f, dt * (mode == Mode.Air ? 6f : 8f));
        swim = Mathf.MoveTowards(swim, mode == Mode.Swim ? 1f : 0f, dt * 2.5f);
        if (mode == Mode.Air) falling = climbFast;
        else if (wasMode == Mode.Air && mode == Mode.Ground) squatV = Mathf.Max(squatV, Mathf.Clamp(-falling * 0.95f, 0f, 9f));          // the knees take the landing
        Spring(ref squat, ref squatV, 0f, 12f, 0.95f, dt);
        wasMode = mode;
        if (mode == Mode.Ride) { Ride(); return; }
        if (mode == Mode.Drive) { Drive(); return; }

        // the stride grows with the speed, so the feet do not slide
        float go = Mathf.Clamp01(smooth / 1.2f), run = Smooth((smooth - 2.4f) / 2.2f), amp = Smooth(smooth / 0.45f);
        float cycle = Mathf.Lerp(Mathf.Lerp(0.62f, 1.46f, Mathf.Clamp01(smooth / 1.9f)), Mathf.Lerp(2.1f, 3.05f, Mathf.Clamp01((smooth - 2.6f) / 3f)), run), stance = Mathf.Lerp(0.61f, 0.31f, run);
        cycle *= strideFactor;
        float paddle = Mathf.Clamp01(smooth / 0.7f) * swim;
        if (mode == Mode.Swim) phase += dt * Mathf.Lerp(0.5f, 0.72f, paddle);
        else if (mode == Mode.Air) phase += dt * smooth / cycle * 0.15f;                // the legs stop running in the air
        else phase += dt * smooth / cycle;
        int half = Mathf.FloorToInt(phase * 2f + 0.5f);       // the left foot lands at 0, the right one at a half
        if (half != lastHalf) { lastHalf = half; if (go > 0.25f && mode != Mode.Air && step != null) step(mode == Mode.Swim ? -1f : smooth); }
        if (phase >= 1f) lastHalf -= 2;
        phase -= Mathf.Floor(phase);
        float w = phase * Mathf.PI * 2f, time = Time.time + idleOffset;

        // standing: breath, weight from leg to leg, a look around
        float puff = climber != null ? 1f - climber.Stamina : 0f;
        breathAt += dt * Mathf.Lerp(1.5f, 5.2f, puff);
        if (breathAt > Mathf.PI * 2f) breathAt -= Mathf.PI * 2f;
        float breath = Mathf.Sin(breathAt) * Mathf.Lerp(1f, 2.6f, puff);
        bool still = mode == Mode.Ground && smooth < 0.15f;
        rest = Mathf.MoveTowards(rest, still ? 1f : 0f, dt * (still ? 0.6f : 4f));
        float idle = Smooth(rest), shift = idle * Mathf.Clamp(Wander(time * 0.16f, 0.08f) * 1.2f, -1f, 1f);      // 1 = on the right leg
        restFor = still ? restFor + dt : 0f;
        float curious = idle * Smooth((restFor - 2.5f) / 2f), glance = Wander(time * 0.21f + 40f, 0.34f) * curious, nodding = Wander(time * 0.17f + 90f, 0.4f) * curious;

        // starting, stopping, turning, and the slope under the feet
        float push = Mathf.Clamp(smooth - steady, -2.2f, 2.2f) * (1f - air) * (1f - swim);
        bend = Mathf.Lerp(bend, turn, Ease(7f, dt));
        float bank = bend * go * (1f - air) * (1f - swim), hill = Mathf.Clamp((slope0.z + slope1.z) * -0.5f, -0.5f, 0.5f) * go;
        float fly = Smooth(air) * (1f - swim), land = squat * (1f - swim), ground = (1f - fly) * (1f - swim), stride = go * ground;
        float rise = fly * Mathf.Clamp01(falling / 4.5f), sink = fly * Mathf.Clamp01(-falling / 6f);

        // body: the hips go over the standing foot, turn with the front leg, and drop on the swinging side
        float bob = -Mathf.Cos(w * 2f - Mathf.Lerp(0.65f, 2.1f, run)) * Mathf.Lerp(0.017f, 0.040f, run) * stride;
        float lean = (Mathf.Lerp(0f, 4f, go) + 9f * run + push * 4.5f + hill * 24f + puff * 4f * (1f - run)) * ground + land * 95f + rise * 4f + sink * 13f;
        float twist = Mathf.Cos(w) * Mathf.Lerp(7f, 11f, run) * stride, tip = -Mathf.Sin(w) * Mathf.Lerp(3.2f, 2.2f, run) * stride;
        float wave = Mathf.Sin(w), prone = swim * Mathf.Lerp(0.22f, 1f, paddle), surf = Mathf.Sin(w - 0.6f) * swim;
        Vector3 hip = restPos[Hips];
        hip.x += -Mathf.Sin(w) * Mathf.Lerp(0.030f, 0.014f, run) * stride + shift * 0.042f + bank * run * 0.05f;
        hip.y += bob - 0.007f - 0.026f * stride - 0.050f * run * ground - Mathf.Abs(shift) * 0.008f + drop * (1f - swim) - land - Mathf.Abs(push) * 0.012f;
        hip.y += swim * Mathf.Lerp(-0.20f, -0.11f, paddle) + surf * Mathf.Lerp(0.02f, 0.035f, paddle);
        hip.z += -0.45f * prone - land * 0.42f + push * 0.012f;
        bone[Hips].position = transform.TransformPoint(hip);
        Turn(Hips, Quaternion.Euler(lean * 0.55f + prone * 58f, twist * 0.7f, tip + shift * 3.2f - bank * (1.5f + 5f * run)));
        Turn(Spine, Quaternion.Euler(lean * 0.85f + prone * 60f, twist * 0.1f, -tip * 0.3f - shift * 0.8f - bank * (2.5f + 5f * run)));
        Turn(Chest, Quaternion.Euler(lean + breath * 0.8f + prone * (54f - 9f * wave), -twist * 0.95f + glance * 9f + bank * 5f, -tip * 0.7f - shift * 2.2f - bank * (3.5f + 5f * run)));
        Turn(Neck, Quaternion.Euler(lean * 0.45f + breath * 0.3f + prone * (18f - 6f * wave), -twist * 0.25f + glance * 26f + bank * 10f, -shift * 1f - bank * 2f));
        Turn(Head, Quaternion.Euler(lean * 0.12f + puff * 5f * idle + nodding * 9f - sink * 6f + prone * (2f - 8f * wave) + sink * 14f, glance * 46f + bank * 17f, shift * 1.2f - bank * 1.5f));

        // legs
        float want = 0f;
        Leg(LegL, -1f, phase, cycle, stance, run, go, amp, fly, paddle, ref lift0, ref slope0, ref want);
        Leg(LegR, 1f, phase + 0.5f, cycle, stance, run, go, amp, fly, paddle, ref lift1, ref slope1, ref want);
        drop = Mathf.Lerp(drop, mode == Mode.Ground ? Mathf.Max(want, -0.35f) : 0f, Ease(9f, dt));

        // arms swing against the legs, a little behind them
        Arm(ArmL, -1f, -Mathf.Cos(w - 0.22f), run, stride, fly, rise, sink, land, paddle, breath);
        Arm(ArmR, 1f, Mathf.Cos(w - 0.22f), run, stride, fly, rise, sink, land, paddle, breath);
        Fingers(Mathf.Lerp(Mathf.Lerp(0.35f, 0.62f, run * ground), 0.06f, Mathf.Max(swim, sink)));
        if (gun != null) Hold(w, run, stride);
        if (extra) Villager();
        if (gun == null) Fight(w, stride);
        if (vault > 0f) Climb();
    }

    // ------------------------------------------------------------------ fists

    static readonly Vector3 GuardL = new Vector3(-0.115f, 0.15f, 0.37f), GuardR = new Vector3(0.13f, 0.11f, 0.27f);
    float guarded, saluted;

    /// Eases from a to b to c: a = guard, b = drawn back, c = landed, and home again. land: when it lands.
    static Vector3 Path(Vector3 home, Vector3 back, Vector3 hit, float t, float land)
    {
        float draw = land * 0.45f;
        if (t < draw) return Vector3.Lerp(home, back, Smooth(t / draw));
        if (t < land) { float k = (t - draw) / (land - draw); return Vector3.Lerp(back, hit, k * k * (2f - k)); }      // speeds up into the blow
        if (t < land + 0.10f) return hit;
        return Vector3.Lerp(hit, home, Smooth((t - land - 0.10f) / (0.90f - land)));
    }

    /// How much of the blow the body is in: 0, slightly below 0 while drawing back, 1 when it lands, 0 again.
    static float Drive(float t, float land) { return Path(Vector3.zero, Vector3.left * 0.3f, Vector3.right, t, land).x; }

    /// Fists up, blows, a namaste before the fight and being rocked back. Laid over whatever the legs are doing.
    void Fight(float w, float stride)
    {
        float dt = Time.deltaTime;
        stagger = Mathf.MoveTowards(stagger, 0f, dt * 2.1f);
        guarded = Mathf.Lerp(guarded, strike != NamcheFight.Move.None ? 1f : guard, Ease(strike != NamcheFight.Move.None ? 22f : 9f, dt));
        saluted = Mathf.Lerp(saluted, salute, Ease(9f, dt));
        if (guarded < 0.01f && saluted < 0.01f && stagger <= 0f) return;
        Vector3 up = transform.up, right = transform.right;
        float t = Mathf.Clamp01(strikeAt);
        NamcheFight.Move m = strike;
        float land = m != NamcheFight.Move.None ? NamcheFight.Of(m).land : 0.4f, drive = m != NamcheFight.Move.None ? Drive(t, land) : 0f;
        bool leg = m >= NamcheFight.Move.Laat;

        // the blow comes from the hips: the trunk winds up, then whips through
        float turnBy = m == NamcheFight.Move.Mukka ? 16f : m == NamcheFight.Move.Ghussa ? -34f : m == NamcheFight.Move.Kuhino ? -52f : leg ? -14f : 0f;
        float leanBy = (m == NamcheFight.Move.Laat ? -20f : m == NamcheFight.Move.UdneLaat ? -26f : 7f) * Mathf.Max(0f, drive);
        float stance = 9f * guarded, rock = -26f * Smooth(stagger);
        bone[Spine].rotation = Quaternion.AngleAxis(turnBy * 0.35f * drive + stance * 0.4f, up) * Quaternion.AngleAxis(leanBy * 0.5f + 5f * guarded + rock * 0.5f, right) * bone[Spine].rotation;
        bone[Chest].rotation = Quaternion.AngleAxis(turnBy * 0.65f * drive + stance * 0.6f, up) * Quaternion.AngleAxis(leanBy * 0.5f + 4f * guarded + rock * 0.5f, right) * bone[Chest].rotation;
        Quaternion eyes = Quaternion.AngleAxis(-(turnBy * drive + stance) * 0.9f, up) * Quaternion.AngleAxis(-leanBy * 0.7f - 4f * guarded + 13f * Smooth(saluted) + rock * 0.4f, right);      // the eyes stay on the other
        bone[Head].rotation = eyes * bone[Head].rotation;

        Vector3 c = transform.InverseTransformPoint(bone[Chest].position), sl = transform.InverseTransformPoint(bone[ArmL].position), sr = transform.InverseTransformPoint(bone[ArmR].position);
        float bounce = Mathf.Sin((Time.time + idleOffset) * 5.2f) * 0.012f + Mathf.Sin(w * 2f) * 0.012f * stride;
        Vector3 gl = c + GuardL + Vector3.up * bounce, gr = c + GuardR + Vector3.up * (bounce * 0.7f), l = gl, r = gr;
        Vector3 poleL = new Vector3(-0.55f, -1f, -0.1f), poleR = new Vector3(0.55f, -1f, -0.1f), dirL = new Vector3(0.18f, 0.55f, 1f).normalized, dirR = new Vector3(-0.18f, 0.6f, 1f).normalized;
        Vector3 backL = new Vector3(-0.8f, 0.6f, 0f).normalized, backR = new Vector3(0.8f, 0.6f, 0f).normalized;
        float turned = Mathf.Clamp01(drive);
        switch (m)
        {
            case NamcheFight.Move.Mukka:
                l = Path(gl, gl + new Vector3(-0.02f, -0.03f, -0.10f), new Vector3(-0.02f, sl.y + 0.03f, sl.z + 0.56f), t, land);
                r += new Vector3(-0.03f, 0.05f, -0.03f) * turned;
                dirL = Vector3.Slerp(dirL, Vector3.forward, turned);
                backL = Vector3.Slerp(backL, Vector3.up, turned);                                                                // the fist turns over as it lands
                poleL = Vector3.Lerp(poleL, new Vector3(-1f, -0.35f, 0f), turned);
                break;
            case NamcheFight.Move.Ghussa:
                r = Path(gr, gr + new Vector3(0.09f, -0.04f, -0.15f), new Vector3(0.01f, sr.y + 0.02f, sr.z + 0.57f), t, land);
                l += new Vector3(0.02f, 0.05f, -0.13f) * turned;
                dirR = Vector3.Slerp(dirR, Vector3.forward, turned);
                backR = Vector3.Slerp(backR, Vector3.up, turned);
                poleR = Vector3.Lerp(poleR, new Vector3(1f, -0.35f, 0f), turned);
                break;
            case NamcheFight.Move.Kuhino:                                                                                        // the elbow swings across with the fist at the chest
                r = Path(gr, gr + new Vector3(0.14f, 0.02f, -0.14f), new Vector3(-0.17f, sr.y - 0.02f, sr.z + 0.15f), t, land);
                l += new Vector3(-0.03f, 0.03f, -0.10f) * turned;
                poleR = Vector3.Lerp(poleR, new Vector3(0.75f, 0.45f, 1.1f), turned);
                dirR = Vector3.Slerp(dirR, new Vector3(-1f, 0f, 0.1f).normalized, turned);
                backR = Vector3.Slerp(backR, Vector3.up, turned);
                break;
            case NamcheFight.Move.Laat: case NamcheFight.Move.UdneLaat:
                l += new Vector3(-0.10f, -0.02f, 0.02f) * turned;
                r += new Vector3(0.13f, -0.20f, -0.16f) * turned;                                                                // the arms balance the leg
                break;
        }
        float g = Smooth(guarded);
        if (g > 0.01f)
        {
            Move(ArmL, l, poleL, dirL, backL, g);
            Move(ArmR, r, poleR, dirR, backR, g);
            Fingers(Mathf.Lerp(0.4f, 1f, g));
        }
        if (leg && t > 0f)
        {
            Vector3 hip = transform.InverseTransformPoint(bone[LegR].position), foot = transform.InverseTransformPoint(bone[LegR + 2].position);
            Vector3 knee = hip + new Vector3(0.01f, -0.36f, 0.24f), hit = hip + new Vector3(-0.06f, m == NamcheFight.Move.Laat ? 0.06f : -0.02f, 0.84f);      // chamber the knee, then snap
            Vector3 to = Path(foot, knee, hit, t, land);
            Reach(LegR, to, new Vector3(0.12f, 0.9f, 0.7f), Vector3.forward);
            float flex = Mathf.Lerp(18f, -68f, Mathf.Clamp01(drive));                                                            // toes up, the heel leads
            Foot(LegR, Mathf.Lerp(0f, flex, Smooth(Mathf.Min(t / 0.12f, (1f - t) / 0.2f))), 0f, 4f);
            if (m == NamcheFight.Move.UdneLaat)                                                                                  // the other leg tucks under in the air
            {
                Vector3 h2 = transform.InverseTransformPoint(bone[LegL].position), f2 = transform.InverseTransformPoint(bone[LegL + 2].position);
                Reach(LegL, Vector3.Lerp(f2, h2 + new Vector3(-0.05f, -0.42f, -0.16f), turned), new Vector3(-0.15f, 0f, 1f), Vector3.forward);
                Foot(LegL, 40f * turned, 0f, -4f);
            }
        }
        if (saluted > 0.01f)                                                                                                     // respect first: palms together
            for (int i = 0; i < 2; i++) { float s = i == 0 ? -1f : 1f; Move(i == 0 ? ArmL : ArmR, c + new Vector3(s * 0.035f, 0.05f, 0.29f), new Vector3(s, -0.7f, 0f), new Vector3(0f, 1f, 0.12f).normalized, new Vector3(s, 0f, 0f), Smooth(saluted)); }
        if (stagger > 0f)                                                                                                        // arms fly out to keep the balance
        {
            float k = Smooth(stagger) * 0.7f;
            Move(ArmL, sl + new Vector3(-0.34f, -0.05f, 0.22f), new Vector3(-0.4f, -1f, -0.4f), new Vector3(-0.5f, 0.4f, 1f).normalized, Vector3.up, k);
            Move(ArmR, sr + new Vector3(0.34f, -0.05f, 0.22f), new Vector3(0.4f, -1f, -0.4f), new Vector3(0.5f, 0.4f, 1f).normalized, Vector3.up, k);
        }
    }

    /// Over a wall: both hands on its top, one knee up and across, then the legs swing through.
    void Climb()
    {
        float t = vault, hold = Smooth(t / 0.16f) * (1f - Smooth((t - 0.62f) / 0.24f)), over = Mathf.Sin(Mathf.Clamp01((t - 0.12f) / 0.80f) * Mathf.PI);
        Vector3 right = transform.right, edge = transform.InverseTransformPoint(vaultEdge);
        bone[Spine].rotation = Quaternion.AngleAxis(24f * over, right) * bone[Spine].rotation;
        bone[Chest].rotation = Quaternion.AngleAxis(16f * over, right) * bone[Chest].rotation;
        bone[Head].rotation = Quaternion.AngleAxis(-22f * over, right) * bone[Head].rotation;
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            Move(i == 0 ? ArmL : ArmR, edge + new Vector3(s * 0.20f, 0.07f, 0.02f), new Vector3(s * 0.8f, 0.2f, -0.9f), new Vector3(-s * 0.15f, -0.1f, 1f).normalized, Vector3.up, hold);
            int leg = i == 0 ? LegL : LegR;
            float lift = Mathf.Sin(Mathf.Clamp01((t - (i == 0 ? 0.24f : 0.08f)) / 0.62f) * Mathf.PI);                             // the right leg goes first
            Vector3 hip = transform.InverseTransformPoint(bone[leg].position), foot = transform.InverseTransformPoint(bone[leg + 2].position);
            Reach(leg, Vector3.Lerp(foot, hip + new Vector3(s * 0.12f, -0.34f, i == 0 ? 0.10f : 0.34f), Smooth(lift)), new Vector3(s * 0.35f, 0.2f, 1f), Vector3.forward);
            Foot(leg, 26f * lift, 0f, s * 6f);
        }
        Fingers(0.2f);
    }

    // ------------------------------------------------------------------ falling down

    /// Villagers get their joints only when somebody knocks them down. The joints are measured in the T-pose, so stand in it for a moment.
    public NamcheRagdoll Limp()
    {
        if (ragdoll != null || !ready) return ragdoll;
        Quaternion[] was = new Quaternion[bone.Length];
        for (int i = 0; i < bone.Length; i++) was[i] = bone[i].rotation;
        Vector3 hips = bone[Hips].position;
        bone[Hips].position = transform.TransformPoint(restPos[Hips]);
        for (int i = 0; i < bone.Length; i++) Turn(i, Quaternion.identity);
        ragdoll = gameObject.AddComponent<NamcheRagdoll>();
        ragdoll.Build(n => bone[System.Array.IndexOf(Names, n)]);
        bone[Hips].position = hips;
        for (int i = 0; i < bone.Length; i++) bone[i].rotation = was[i];
        return ragdoll;
    }

    /// What villagers add to standing and walking: sitting, a namaste, talking hands and a look at the climber.
    void Villager()
    {
        Vector3 up = transform.up;
        if (sit > 0f)
        {
            Vector3 hip = new Vector3(0f, 0.56f, -0.06f);
            bone[Hips].position = transform.TransformPoint(hip);
            Turn(Hips, Quaternion.Euler(-4f, 0f, 0f));
            Turn(Spine, Quaternion.Euler(3f, 0f, 0f));
            Turn(Chest, Quaternion.Euler(6f, 0f, 0f));
            Turn(Neck, Quaternion.identity);
            Turn(Head, Quaternion.identity);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                int leg = i == 0 ? LegL : LegR, arm = i == 0 ? ArmL : ArmR;
                Reach(leg, new Vector3(s * 0.15f, restPos[leg + 2].y, 0.40f), new Vector3(s * 0.12f, 0.5f, 1f), Vector3.forward);
                Foot(leg, 0f, 0f, s * 8f);
                Reach(arm, new Vector3(s * 0.15f, 0.70f, 0.20f), new Vector3(s * 0.8f, -0.4f, -0.5f), Vector3.back);
                Hand(arm + 2, new Vector3(-s * 0.15f, -0.25f, 1f).normalized, Vector3.up);
            }
        }
        // bending: forward under a load and over the hoe, back when startled
        float t0 = Time.time + idleOffset, dig = Mathf.Sin(t0 * 2.6f);
        float bendDown = carry * 14f + work * (22f + 14f * Mathf.Max(dig, 0f)) - startle * 12f;
        if (bendDown != 0f)
        {
            Vector3 side = transform.right;
            bone[Spine].rotation = Quaternion.AngleAxis(bendDown * 0.45f, side) * bone[Spine].rotation;
            bone[Chest].rotation = Quaternion.AngleAxis(bendDown * 0.55f, side) * bone[Chest].rotation;
            bone[Head].rotation = Quaternion.AngleAxis(-bendDown * 0.35f, side) * bone[Head].rotation;
        }
        bone[Chest].rotation = Quaternion.AngleAxis(look * 0.18f, up) * bone[Chest].rotation;
        bone[Neck].rotation = Quaternion.AngleAxis(look * 0.3f, up) * bone[Neck].rotation;
        bone[Head].rotation = Quaternion.AngleAxis(look * 0.45f, up) * Quaternion.AngleAxis(13f * Smooth(greet) + 2.5f * talk * Mathf.Sin(Time.time * 5.1f), transform.right) * bone[Head].rotation;
        Vector3 sh = transform.InverseTransformPoint(bone[Chest].position), hd = transform.InverseTransformPoint(bone[Head].position);
        if (work > 0f)                                       // a short hoe: both hands together, lifted and brought down
        {
            float lift = dig * 0.5f + 0.5f;
            Vector3 grip = new Vector3(0.05f, Mathf.Lerp(sh.y - 0.45f, sh.y + 0.25f, lift), sh.z + Mathf.Lerp(0.55f, 0.25f, lift));
            Move(ArmR, grip, new Vector3(1f, -0.6f, -0.3f), new Vector3(0f, -0.3f, 1f).normalized, new Vector3(1f, 0f, 0f), Smooth(work));
            Move(ArmL, grip + new Vector3(-0.08f, 0.14f, -0.06f), new Vector3(-1f, -0.6f, -0.3f), new Vector3(0f, -0.3f, 1f).normalized, new Vector3(-1f, 0f, 0f), Smooth(work));
        }
        if (carry > 0f && greet <= 0f)                       // hands on the straps of the basket
            for (int i = 0; i < 2; i++) { float s = i == 0 ? -1f : 1f; Move(i == 0 ? ArmL : ArmR, new Vector3(s * 0.13f, sh.y + 0.10f, sh.z + 0.10f), new Vector3(s, -1f, -0.4f), new Vector3(0f, 1f, 0.2f).normalized, new Vector3(s, 0f, 0f), Smooth(carry) * 0.9f); }
        if (pray > 0f && greet <= 0f && talk <= 0f)          // walking round the stupa with the hands together, lips moving
            for (int i = 0; i < 2; i++) { float s = i == 0 ? -1f : 1f; Move(i == 0 ? ArmL : ArmR, new Vector3(s * 0.035f, sh.y + 0.02f, sh.z + 0.25f), new Vector3(s, -0.7f, 0f), new Vector3(0f, 1f, 0.12f).normalized, new Vector3(s, 0f, 0f), Smooth(pray) * 0.85f); }
        if (shelter > 0f && work <= 0f)                      // a hand held over the head against the rain
        {
            Move(ArmL, new Vector3(-0.04f, hd.y + 0.16f, hd.z + 0.05f), new Vector3(-1f, 0.2f, -0.3f), new Vector3(0.6f, 0f, 1f).normalized, new Vector3(0f, 1f, 0f), Smooth(shelter));
            bone[Head].rotation = Quaternion.AngleAxis(9f * shelter, transform.right) * bone[Head].rotation;
        }
        if (wave > 0f && greet <= 0f)                        // a wave from a distance
            Move(ArmR, new Vector3(0.32f, hd.y + 0.22f, sh.z + 0.12f + 0.07f * Mathf.Sin(t0 * 9f)), new Vector3(1f, -0.4f, -0.3f), new Vector3(0.1f * Mathf.Sin(t0 * 9f), 1f, 0.3f).normalized, new Vector3(0f, 0f, 1f), Smooth(wave));
        if (startle > 0f)                                    // arms thrown up and out
            for (int i = 0; i < 2; i++) { float s = i == 0 ? -1f : 1f; Move(i == 0 ? ArmL : ArmR, new Vector3(s * 0.45f, sh.y + 0.15f, sh.z + 0.2f), new Vector3(s, -1f, -0.5f), new Vector3(s * 0.3f, 1f, 0.4f).normalized, new Vector3(0f, 0f, 1f), Smooth(startle)); }
        if (greet > 0f)                                      // namaste: the palms meet in front of the chest
            for (int i = 0; i < 2; i++) { float s = i == 0 ? -1f : 1f; Move(i == 0 ? ArmL : ArmR, new Vector3(s * 0.035f, sh.y + 0.06f, sh.z + 0.29f), new Vector3(s, -0.7f, 0f), new Vector3(0f, 1f, 0.12f).normalized, new Vector3(s, 0f, 0f), Smooth(greet)); }
        else if (talk > 0f)
        {
            float t = Time.time;
            Move(ArmR, new Vector3(0.17f + 0.05f * Mathf.Sin(t * 2.3f), sh.y - 0.03f + 0.05f * Mathf.Sin(t * 3.7f), sh.z + 0.31f), new Vector3(0.7f, -1f, -0.2f), new Vector3(-0.15f + 0.2f * Mathf.Sin(t * 2.9f), 0.45f, 1f).normalized, new Vector3(0.5f, -0.8f, 0.3f).normalized, Smooth(talk));
        }
    }

    /// Blends one arm from where it is now to a new place for the hand.
    void Move(int arm, Vector3 to, Vector3 pole, Vector3 dir, Vector3 back, float k)
    {
        Quaternion a = bone[arm].rotation, b = bone[arm + 1].rotation, c = bone[arm + 2].rotation;
        Reach(arm, to, pole, Vector3.back);
        Hand(arm + 2, dir, back);
        Quaternion a2 = bone[arm].rotation, b2 = bone[arm + 1].rotation, c2 = bone[arm + 2].rotation;
        bone[arm].rotation = Quaternion.Slerp(a, a2, k);
        bone[arm + 1].rotation = Quaternion.Slerp(b, b2, k);
        bone[arm + 2].rotation = Quaternion.Slerp(c, c2, k);
    }

    /// A weapon in the hands, or null. knife: one hand. small: a pistol, held out with both hands.
    public void Arm(Transform weapon, bool isKnife, bool isSmall, Vector3 foreGrip)
    {
        if (ready && weapon != gun && !ragdoll.Active) { Remember(0.25f); blendWorld = false; }
        gun = weapon;
        knife = isKnife;
        small = isSmall;
        fore = foreGrip;
        aim = kick = slash = reload = 0f;
    }

    /// Puts the weapon where it belongs for this moment and both hands on it.
    void Hold(float w, float run, float stride)
    {
        float a = Smooth(aim);
        Vector3 axis = transform.right;
        bone[Chest].rotation = Quaternion.AngleAxis(aimPitch * 0.35f * a, axis) * bone[Chest].rotation;
        bone[Head].rotation = Quaternion.AngleAxis(aimPitch * 0.45f * a, axis) * bone[Head].rotation;
        Vector3 sh = transform.InverseTransformPoint(bone[ArmR].position), carry, at;
        Quaternion low, high = Quaternion.Euler(aimPitch, 0f, 0f);
        Vector3 sway2 = new Vector3(Mathf.Sin(w) * 0.018f, Mathf.Cos(w * 2f) * 0.014f, 0f) * stride * (1f - a);
        if (knife)
        {
            float s = Mathf.Clamp01(slash), back = Smooth(s / 0.3f) * (1f - Smooth((s - 0.3f) / 0.25f)), cut = Smooth((s - 0.25f) / 0.3f) * (1f - Smooth((s - 0.7f) / 0.3f));
            carry = sh + new Vector3(0.10f, -0.42f, 0.20f + 0.05f * Mathf.Cos(w) * stride) + new Vector3(0.10f, 0.52f, -0.08f) * back + new Vector3(-0.34f, 0.14f, 0.30f) * cut;
            low = Quaternion.Euler(12f - 75f * back + 48f * cut, 25f * back - 60f * cut, 0f);
        }
        else if (small) { carry = new Vector3(0.10f, sh.y - 0.36f, sh.z + 0.28f); low = Quaternion.Euler(48f, -8f, 0f); }
        else { carry = new Vector3(0.15f, sh.y - 0.36f, sh.z + 0.14f); low = Quaternion.Euler(Mathf.Lerp(34f, -28f, run), -52f, 0f); }
        carry += sway2;
        if (small) at = new Vector3(sh.x * 0.45f, sh.y + 0.05f, sh.z) + high * new Vector3(0f, 0f, 0.47f);
        else at = sh + new Vector3(-0.05f, 0.02f, 0.05f) + high * new Vector3(0f, 0.035f, 0.40f);      // the stock rests in the shoulder
        float load = Mathf.Sin(Mathf.PI * Mathf.Clamp01(reload));
        Vector3 p = Vector3.Lerp(carry, at, a);
        Quaternion q = Quaternion.Slerp(low, high, a) * Quaternion.Euler(-7f * kick - 22f * load, 0f, 18f * load);
        p += q * new Vector3(0f, 0.012f * kick, -0.055f * kick);
        Vector3 palm = new Vector3(0.015f, -0.045f, -0.075f), wrist = p + q * palm;
        Reach(ArmR, wrist, new Vector3(0.75f, -0.8f, -0.25f), Vector3.back);
        Hand(ArmR + 2, q * new Vector3(0f, -0.12f, 1f).normalized, q * Vector3.right);
        p += transform.InverseTransformPoint(bone[ArmR + 2].position) - wrist;                    // the weapon stays in the hand even when the arm is too short
        gun.SetPositionAndRotation(transform.TransformPoint(p), transform.rotation * q);
        if (knife) return;
        Vector3 hold = p + q * (fore + new Vector3(0f, -0.11f, small ? 0f : -0.16f) * load), dir = q * (small ? new Vector3(0.35f, 0.05f, 1f) : new Vector3(0.55f, 0.15f, 1f)).normalized;
        Reach(ArmL, hold - dir * 0.085f - q * Vector3.up * 0.03f, new Vector3(-0.7f, -1f, 0.1f), Vector3.back);
        Hand(HandL, dir, q * (small ? new Vector3(-1f, -0.2f, 0f) : new Vector3(-0.35f, -1f, 0f)).normalized);
        Fingers(0.75f);
    }

    /// Where the ankle is when the boot stands on its heel (pitch below 0) or on its ball (pitch above 0).
    Vector3 Roll(int leg, float pitch)
    {
        Vector3 ankle = restPos[leg + 2], on = new Vector3(ankle.x, 0f, pitch > 0f ? restPos[leg + 3].z : ankle.z - 0.07f);
        return on + Quaternion.Euler(pitch, 0f, 0f) * (ankle - on) - ankle;
    }

    void Leg(int leg, float side, float p, float cycle, float stance, float run, float go, float amp, float fly, float paddle, ref float ground, ref Vector3 slope, ref float want)
    {
        p -= Mathf.Floor(p);
        float reach = cycle * stance * 0.5f, strike = Mathf.Lerp(-19f, -5f, run) * go, leave = Mathf.Lerp(36f, 44f, run) * go, z, pitch, toe, planted;
        Vector3 roll;
        if (p < stance)
        {
            float s = p / stance;                                      // on the ground: heel, flat, then off over the toes
            z = Mathf.Lerp(reach, -reach, s);
            pitch = strike * (1f - Smooth(s / 0.17f)) + leave * Smooth((s - Mathf.Lerp(0.52f, 0.42f, run)) / Mathf.Lerp(0.56f, 0.64f, run));
            toe = -Mathf.Max(0f, pitch);
            roll = Roll(leg, pitch);
            planted = 1f;
        }
        else
        {
            float s = (p - stance) / (1f - stance), s2 = s * s, s3 = s2 * s;     // swinging forward: the knee leads, the heel follows
            float off = -cycle * (1f - stance) * Mathf.Lerp(0.55f, 0.28f, run), on = off * 0.5f;
            float end = leave * Smooth((1f - Mathf.Lerp(0.52f, 0.42f, run)) / Mathf.Lerp(0.56f, 0.64f, run));
            z = -reach * (2f * s3 - 3f * s2 + 1f) + off * (s3 - 2f * s2 + s) + reach * (3f * s2 - 2f * s3) + on * (s3 - s2);
            pitch = Mathf.Lerp(end, strike, Smooth(s / 0.86f)) + Mathf.Sin(Mathf.Clamp01(s / 0.6f) * Mathf.PI) * Mathf.Lerp(9f, 30f, run) * go;
            toe = -end * (1f - Smooth(s / 0.4f));
            roll = Vector3.Lerp(Roll(leg, end), Roll(leg, strike), Smooth(s));
            roll.y += Mathf.Sin(Mathf.Pow(s, 0.82f) * Mathf.PI) * Smooth(s / 0.24f) * Smooth((1f - s) / 0.24f) * Mathf.Lerp(0.055f, 0.30f, run) * go;
            planted = 1f - Mathf.Sin(s * Mathf.PI);
        }
        roll.y += 1.4f * amp * (1f - amp) * Mathf.Abs(z);              // lifts the foot for the last small step when he stops
        Vector3 ankle = restPos[leg + 2];
        Vector3 t = new Vector3(ankle.x * Mathf.Lerp(Mathf.Lerp(0.92f, 0.62f, amp), 0.40f, run), ankle.y, ankle.z) + roll * amp;
        t.z += (z - 0.10f * run) * amp - (1f - amp) * side * 0.025f;
        pitch *= amp;
        toe *= amp;
        float yaw = side * Mathf.Lerp(10f, Mathf.Lerp(6f, 2f, run), amp);
        Quaternion tilt = Quaternion.identity;
        if (mode == Mode.Ground)
        {
            Vector3 o = transform.TransformPoint(new Vector3(t.x, 0.75f, t.z + 0.04f)), n = Vector3.up;
            RaycastHit hit;
            float g = 0f;
            if (Physics.Raycast(o, Vector3.down, out hit, 1.5f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore))
            {
                g = Mathf.Clamp(hit.point.y - transform.position.y, -0.45f, 0.45f);
                if (hit.normal.y > 0.6f) n = transform.InverseTransformDirection(hit.normal);
            }
            ground = Mathf.Lerp(ground, g, Ease(16f + 14f * Mathf.Min(smooth, 4f), Time.deltaTime));
            slope = Vector3.Lerp(slope, new Vector3(n.x, 0f, n.z), Ease(12f, Time.deltaTime));
            want = Mathf.Min(want, ground);
            t.y += ground;
            tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, new Vector3(slope.x, 1f, slope.z)), planted * (1f - fly));      // the sole lies on the slope
        }
        else slope = Vector3.Lerp(slope, Vector3.zero, Ease(6f, Time.deltaTime));

        Vector3 hip = transform.InverseTransformPoint(bone[leg].position), pole = new Vector3(side * Mathf.Lerp(0.16f, 0.05f, run), 0f, 1f);
        float rise = Mathf.Clamp01(falling / 4.5f), sink = Mathf.Clamp01(-falling / 6f);
        if (fly > 0f)
        {
            // pushes off long, tucks at the top, then reaches down for the ground
            Vector3 tuck = side < 0f ? new Vector3(-0.11f, -0.50f, 0.20f) : new Vector3(0.11f, -0.60f, -0.22f);
            Vector3 push = side < 0f ? new Vector3(-0.10f, -0.56f, 0.16f) : new Vector3(0.10f, -0.76f, -0.20f);
            Vector3 down = new Vector3(side * 0.17f, -0.73f, side < 0f ? 0.13f : 0.0f);
            Vector3 a = Vector3.Lerp(Vector3.Lerp(tuck, push, Smooth(rise)), down, Smooth(sink));
            float paw = Mathf.Sin(Time.time * 7f + side * 1.2f) * Mathf.Clamp01((-falling - 7f) / 6f);      // the legs fight the air in a long fall
            a.z += paw * 0.12f;
            t = Vector3.Lerp(t, hip + a, fly);
            pitch = Mathf.Lerp(pitch, Mathf.Lerp(Mathf.Lerp(side < 0f ? 14f : 34f, side < 0f ? 20f : 48f, rise), -4f, Smooth(sink)), fly);
            toe = Mathf.Lerp(toe, 0f, fly);
        }
        if (swim > 0f)
        {
            // frog kick: x = apart, y = how long the leg is, z = pitch of the foot. On the spot he treads water instead.
            Vector3 k = Loop(new Vector3(0.07f, 0.79f, 138f), new Vector3(0.07f, 0.78f, 138f), new Vector3(0.17f, 0.50f, 100f), new Vector3(0.36f, 0.62f, 92f), phase);
            Vector3 frog = hip + new Vector3(side * k.x, -k.y * 0.32f, -k.y * 0.94f);
            float q = (phase + (side < 0f ? 0f : 0.5f)) * Mathf.PI * 2f;
            Vector3 tread = hip + new Vector3(side * (0.15f + 0.06f * Mathf.Sin(q)), -0.64f + 0.06f * Mathf.Cos(q), -0.02f + 0.17f * Mathf.Sin(q));
            float open = Mathf.Clamp01((0.80f - k.y) / 0.30f);
            t = Vector3.Lerp(t, Vector3.Lerp(tread, frog, paddle), swim);
            pole = Vector3.Lerp(pole, Vector3.Lerp(new Vector3(side * 0.55f, 0f, 1f), new Vector3(side * (0.12f + 1.1f * open), -1f, 0.45f), paddle), swim);
            pitch = Mathf.Lerp(pitch, Mathf.Lerp(32f + 16f * Mathf.Cos(q), k.z, paddle), swim);
            yaw = Mathf.Lerp(yaw, side * Mathf.Lerp(12f, 8f + 22f * open, paddle), swim);
            toe *= 1f - swim;
        }
        Reach(leg, t, pole, Vector3.forward);
        Turn(leg + 2, tilt * Quaternion.Euler(pitch, yaw, 0f));
        Turn(leg + 3, tilt * Quaternion.Euler(pitch + toe, yaw, 0f));
    }

    /// swing: 1 = arm forward, -1 = arm back.
    void Arm(int arm, float side, float swing, float run, float go, float fly, float rise, float sink, float land, float paddle, float breath)
    {
        float l1 = (restPos[arm + 1] - restPos[arm]).magnitude, l2 = (restPos[arm + 2] - restPos[arm + 1]).magnitude;
        if (side > 0f) swing *= 0.82f;                             // the axe is heavy
        float a = (swing * Mathf.Lerp(23f, 42f, run) * go + Mathf.Lerp(3f, -9f, run * go)) * Mathf.Deg2Rad;
        float bow = Mathf.Lerp(16f, Mathf.Lerp(24f, 88f, run), go) + swing * Mathf.Lerp(11f, 16f, run) * go + breath * 0.6f + land * 90f;      // the elbow closes in front and opens behind
        Vector3 sh = transform.InverseTransformPoint(bone[arm].position);
        Vector3 up = new Vector3(side * (0.27f + land * 1.2f), -Mathf.Cos(a), Mathf.Sin(a)).normalized;
        Vector3 low = Quaternion.AngleAxis(-bow, Vector3.right) * up;
        low.x -= side * (Mathf.Lerp(0.10f, 0.30f, run) + Mathf.Max(0f, swing) * Mathf.Lerp(0.08f, 0.16f, run) * go);      // the hand comes in front of the chest
        low.Normalize();
        Vector3 elbow = up * l1, wrist = elbow + low * l2, pole = elbow - wrist * 0.5f;
        if (pole.sqrMagnitude < 0.0001f) pole = Vector3.back;
        pole = pole.normalized + new Vector3(side * 0.10f, 0f, -0.10f);
        Vector3 back = Vector3.right * side;
        if (fly > 0f)
        {
            // up with the jump, out wide for balance, higher the faster he falls
            float wild = Mathf.Clamp01((-falling - 7f) / 6f), turnAt = Time.time * 8f + side * 0.9f;
            Vector3 high = new Vector3(side * 0.25f, side < 0f ? -0.02f : -0.16f, side < 0f ? 0.36f : 0.24f), wide = new Vector3(side * 0.42f, -0.13f, 0.14f), drops = new Vector3(side * 0.43f, 0.08f, 0.12f);
            Vector3 goal = Vector3.Lerp(Vector3.Lerp(wide, high, fly > 0f ? rise / fly : 0f), drops, fly > 0f ? sink / fly : 0f);
            goal += new Vector3(0f, Mathf.Sin(turnAt), Mathf.Cos(turnAt)) * (0.13f * wild);
            wrist = Vector3.Lerp(wrist, goal, fly);
            pole = Vector3.Lerp(pole, new Vector3(side * 0.25f, -0.7f, -0.7f), fly);
            back = Vector3.Lerp(back, Vector3.up, fly * 0.7f);
        }
        if (swim > 0f)
        {
            // breast stroke: long glide, out, in under the chest, forward again
            Vector3 k = Loop(new Vector3(0.05f, 0.03f, 0.50f), new Vector3(0.40f, -0.04f, 0.29f), new Vector3(0.13f, -0.24f, 0.25f), new Vector3(0.04f, -0.09f, 0.40f), phase);
            float q = phase * Mathf.PI * 4f;                       // on the spot: flat hands press the water
            Vector3 press = new Vector3(side * (0.32f + 0.09f * Mathf.Sin(q)), -0.20f + 0.025f * Mathf.Cos(q), 0.25f);
            wrist = Vector3.Lerp(wrist, Vector3.Lerp(press, new Vector3(side * k.x, k.y, k.z), paddle), swim);
            pole = Vector3.Lerp(pole, new Vector3(side * 0.9f, -0.35f, -0.35f), swim);
            back = Vector3.Lerp(back, Vector3.up, swim);
        }
        Reach(arm, sh + wrist, pole, Vector3.back);
        Vector3 d = transform.InverseTransformPoint(bone[arm + 2].position) - transform.InverseTransformPoint(bone[arm + 1].position);
        Hand(arm + 2, d.normalized, back);
    }

    void Ride()
    {
        drop = air = swim = squat = squatV = rest = 0f;
        float dt = Time.deltaTime;
        Spring(ref nod, ref nodV, bump, 10f, 0.35f, dt);                                  // the head and chest follow the hips a moment later
        Spring(ref sway, ref swayV, rideLean, 8f, 0.65f, dt);
        float late = Mathf.Clamp((nod - bump) * mount, -0.06f, 0.06f), throwOut = Mathf.Clamp((sway - rideLean) * mount, -0.5f, 0.5f);
        float on = Smooth(mount), over = Mathf.Sin(Mathf.Clamp01(mount) * Mathf.PI);      // over: how high the leg swings
        float c = rideCrouch, down = Mathf.Max(footL, footR), lean = 14f + 24f * c + 12f * surge - 5f * down;
        float shift = -rideLean * 0.06f - 0.045f * footL + 0.045f * footR;
        Vector3 seat = new Vector3(shift, 1.02f + 0.13f * c - 0.02f * down + bump, -0.25f - 0.04f * c + 0.05f * surge);
        Vector3 beside = new Vector3(-0.50f, 0.94f, -0.12f);
        bone[Hips].position = transform.TransformPoint(Vector3.Lerp(beside, seat, on) + Vector3.up * (over * 0.10f));
        float l = Mathf.Lerp(10f, lean, on), roll = rideLean * on;
        float tip = over * 14f;                                                         // leans left while the right leg goes over
        Turn(Hips, Quaternion.Euler(l * 0.5f, 0, roll * 5f + tip * 0.5f));
        Turn(Spine, Quaternion.Euler(l * 0.9f, 0, roll * 2f + tip * 0.8f));
        Turn(Chest, Quaternion.Euler(l * 1.1f + bump * 60f - late * 70f, roll * 5f, -roll * 4f - throwOut * 9f + tip));
        Turn(Neck, Quaternion.Euler(l * 0.4f - late * 60f, roll * 8f, -roll * 10f - throwOut * 6f + tip * 0.4f));
        Turn(Head, Quaternion.Euler(2f + over * 18f + late * 90f + surge * 4f, roll * 24f, -roll * 15f));          // the eyes stay level and look into the corner
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            int arm = i == 0 ? ArmL : ArmR, leg = i == 0 ? LegL : LegR;
            Transform grip = i == 0 ? gripL : gripR, peg = i == 0 ? pegL : pegR;
            Vector3 gp = transform.InverseTransformPoint(grip.position), sh = transform.InverseTransformPoint(bone[arm].position);
            Vector3 hd = new Vector3((gp - sh).normalized.x * 0.35f, -0.28f, 1f).normalized;
            Vector3 hand = gp - hd * 0.085f + Vector3.up * 0.028f, hang = sh + new Vector3(side * 0.16f, -0.50f, 0.10f);
            float hold = Smooth(i == 0 ? mount / 0.2f : (mount - 0.25f) / 0.35f);         // the left hand takes the bars first
            Reach(arm, Vector3.Lerp(hang, hand, hold), new Vector3(side * (0.9f + 0.4f * c), -0.15f + 0.35f * c, -0.5f), Vector3.back);
            Hand(arm + 2, hd, Vector3.up);

            Vector3 pp = transform.InverseTransformPoint(peg.position) + new Vector3(side * 0.012f, 0.125f, -0.10f);
            float ground = Mathf.Max(i == 0 ? footL : footR, 0f), kick = i == 0 ? kickL : kickR, low = GroundAt(side * 0.34f, 0.02f);
            Vector3 floor = new Vector3(side * 0.34f, low + 0.145f, 0.02f);              // on the ball of the foot
            Vector3 t = Vector3.Lerp(pp, floor, Smooth(ground));
            t.y += Mathf.Sin(Mathf.Clamp01(ground) * Mathf.PI) * 0.06f;
            t = Vector3.Lerp(t, new Vector3(side * 0.40f, Mathf.Max(low + 0.16f, 0.27f), 0.38f), Smooth(kick));
            float pitch = Mathf.Lerp(Mathf.Lerp(4f, 14f, ground), -22f, kick);
            if (mount < 1f)
            {
                if (i == 0) t = Vector3.Lerp(new Vector3(-0.46f, GroundAt(-0.46f, -0.08f) + 0.115f, -0.08f), t, Smooth((mount - 0.75f) / 0.25f));   // stands on the left leg
                else
                {
                    Vector3 a = new Vector3(-0.30f, GroundAt(-0.30f, -0.22f) + 0.115f, -0.22f), top = new Vector3(0.02f, 1.12f, -0.82f);   // behind him and over the seat
                    float u = Smooth(mount);
                    t = Vector3.Lerp(Vector3.Lerp(a, top, u), Vector3.Lerp(top, t, u), u) + Vector3.up * (over * 0.22f);
                    pitch = Mathf.Lerp(pitch, 35f, over);
                }
            }
            Reach(leg, t, new Vector3(side * (0.22f + 0.5f * kick + 0.25f * ground + 0.45f * Mathf.Max(0f, roll * side) * (1f - c)), 0.1f, 1f), Vector3.forward);
            Foot(leg, pitch, 0f, side * Mathf.Lerp(7f, 18f, ground));
        }
        Fingers(Mathf.Lerp(0.35f, 0.72f, Smooth(mount / 0.2f)));
    }

    /// Height of the ground beside the bike, in the bike's own space.
    float GroundAt(float x, float z)
    {
        RaycastHit h;
        if (!Physics.Raycast(transform.TransformPoint(new Vector3(x, 0.8f, z)), -transform.up, out h, 1.5f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)) return 0f;
        return Mathf.Clamp(0.8f - h.distance, -0.16f, 0.35f);
    }

    /// The backpack goes on the back seat: there is no room for it behind a driver.
    public void ShowPack(bool on)
    {
        if (hidden == null) return;
        if (worn.Count == 0)
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) worn[r] = r.sharedMaterials;
        foreach (KeyValuePair<Renderer, Material[]> w in worn)
        {
            Material[] m = (Material[])w.Value.Clone();
            if (!on) for (int i = 0; i < m.Length; i++) if (m[i] != null && m[i].name.StartsWith("M_Climber_Pack")) m[i] = hidden;
            w.Key.sharedMaterials = m;
        }
    }

    /// Sitting at the wheel: hands follow it, the right foot works the pedals. mount moves him from the open door to the seat.
    void Drive()
    {
        drop = air = swim = squat = squatV = rest = 0f;
        Spring(ref nod, ref nodV, Mathf.Clamp((climbSlow - climbFast) * 0.030f, -0.030f, 0.035f), 13f, 0.5f, Time.deltaTime);      // bounces on the seat
        Spring(ref sway, ref swayV, surge, 8f, 0.55f, Time.deltaTime);
        float jolt = Mathf.Clamp(nod, -0.012f, 0.035f) * mount, out1 = corner * mount;       // out1: pushed outwards in a corner, 1 = a right turn
        float on = Smooth(mount), over = Mathf.Sin(Mathf.Clamp01(mount) * Mathf.PI), breath = Mathf.Sin(Time.time * 1.6f);
        Vector3 beside = new Vector3(seat.x + 0.95f, 0.92f, seat.z + 0.10f);
        bone[Hips].position = transform.TransformPoint(Vector3.Lerp(beside, seat, on) + Vector3.up * (over * 0.05f + jolt));
        float back = Mathf.Lerp(6f, -13f, on) + sway * 9f + over * 26f;                  // ducks under the roof
        Turn(Hips, Quaternion.Euler(back, 0, -over * 8f));
        Turn(Spine, Quaternion.Euler(back * 0.9f, 0, out1 * 4f - over * 10f));
        Turn(Chest, Quaternion.Euler(back * 0.55f + 4f * on + breath * 0.6f + jolt * 60f, wheelTurn * 0.015f, out1 * 7f - over * 8f));
        Turn(Neck, Quaternion.Euler(8f * on + over * 12f + jolt * 120f, 0, out1 * 3f));
        Turn(Head, Quaternion.Euler(3f + sway * 6f - jolt * 90f, Mathf.Clamp(-wheelTurn * 0.10f, -24f, 24f), -out1 * 5f));
        Quaternion tilt = Quaternion.Euler(28f, 0, 0);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f, a = (i == 0 ? 168f : 12f) * Mathf.Deg2Rad + Mathf.Clamp(wheelTurn, -100f, 100f) * Mathf.Deg2Rad * 0.75f;
            int arm = i == 0 ? ArmL : ArmR, leg = i == 0 ? LegL : LegR;
            Vector3 rim = wheelAt + tilt * new Vector3(Mathf.Cos(a) * 0.19f, Mathf.Sin(a) * 0.19f, 0f);
            Vector3 sh = transform.InverseTransformPoint(bone[arm].position), hang = sh + new Vector3(side * 0.18f, -0.48f, 0.12f), hd = new Vector3(-side * 0.35f, 0.35f, 0.9f).normalized;
            Reach(arm, Vector3.Lerp(hang, rim - hd * 0.075f, Smooth((mount - 0.55f) / 0.45f)), new Vector3(side * 0.7f, -0.8f, -0.25f), Vector3.back);
            Hand(arm + 2, hd, new Vector3(side * 0.6f, 0.6f, -0.4f).normalized);
            Vector3 foot = new Vector3(seat.x + side * 0.11f, 0.735f, seat.z + 0.70f + (i == 1 ? pedal * 0.045f : 0f)), stand = new Vector3(beside.x + side * 0.12f, GroundAt(beside.x + side * 0.12f, beside.z) + 0.115f, beside.z);
            float u = Smooth(i == 0 ? mount / 0.62f : (mount - 0.30f) / 0.62f);              // the inner foot goes in first
            Vector3 t = Vector3.Lerp(stand, foot, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.20f);
            Reach(leg, t, new Vector3(side * 0.20f, 1f, 0.35f), Vector3.forward);
            Foot(leg, Mathf.Lerp(0f, i == 1 ? -32f + pedal * 16f : -28f, u), 0f, side * 6f);
        }
        Fingers(Mathf.Lerp(0.3f, 0.72f, Smooth((mount - 0.6f) / 0.3f)));
    }

    public void ShowAxe(bool on) { foreach (GameObject g in iceAxe) if (g != null) g.SetActive(on); }
}
