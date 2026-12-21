using UnityEngine;

/// Third-person climber: walking, running, jumping, sliding on steep ground, swimming, pushing things and riding the bike.
[RequireComponent(typeof(CharacterController))]
public class NamchePlayer : MonoBehaviour
{
    public const int WaterLayer = 4, ActorLayer = 2;                 // Unity's own "Water" and "Ignore Raycast" layers
    public const int SolidMask = ~((1 << WaterLayer) | (1 << ActorLayer));

    public NamcheBody body;
    public NamcheBike bike;
    public Camera cam;
    public float walkSpeed = 2.0f, runSpeed = 5.6f, jumpHeight = 1.05f, swimSpeed = 1.5f;
    public float mouseSpeed = 1f;

    /// 1 = fresh, 0 = out of breath. Running, jumping, swimming and steep ground use it up.
    public float Stamina { get { return stamina; } }
    /// 1 = unhurt, 0 = out cold. Comes back slowly when nothing has hit him for a while.
    public float Health { get { return health; } }
    [HideInInspector] public float hurtAt = -99f;
    float health = 1f;
    bool rescued;
    public bool Tired { get { return tired; } }
    public bool Moving { get { return getting || leaving; } }
    public bool Swimming { get { return body.mode == NamcheBody.Mode.Swim; } }
    public NamcheRide Last { get { return last != null ? last : bike; } }
    float stamina = 1f, restFrom;
    bool tired;
    NamcheRide last;

    [HideInInspector] public NamcheRide riding;
    [HideInInspector] public string prompt = "";

    CharacterController cc;
    Vector3 planar, spawn, groundNormal = Vector3.up;
    bool down, getting, leaving;
    float downAt, stillFor, shake, slowUntil, mountAt;
    float fall, yaw, pitch = 12f, dist = 3.3f, lastGround, waterAt, waterCheck, lookIdle;
    bool hasWater;
    // climbing over walls, jumps that forgive a late key, and the short freeze when a blow lands
    bool vaulting, jumped, jumpHeldBefore;
    float vaultAt, vaultTime, jumpWanted = -1f, freezeUntil;
    Vector3 vaultFrom, vaultOver, vaultTo, vaultWay;
    public bool Vaulting { get { return vaulting; } }
    readonly Collider[] near = new Collider[8];

    public bool Down { get { return down; } }
    public bool OnGround { get { return Time.time - lastGround < 0.15f; } }

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(WaterLayer, i, true);     // you can wade into water
        if (cam == null) cam = Camera.main;
        yaw = transform.eulerAngles.y;
        spawn = transform.position;
    }

    void Start() { if (!NamcheInput.Scripted && !NamcheLoading.Active) Lock(true); }
    public static void Lock(bool on) { Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }

    /// Height of the water surface at a point, or false.
    public static bool Water(Vector3 p, out float y)
    {
        RaycastHit h;
        y = 0f;
        if (!Physics.Raycast(new Vector3(p.x, p.y + 25f, p.z), Vector3.down, out h, 50f, 1 << WaterLayer, QueryTriggerInteraction.Ignore)) return false;
        y = h.point.y;
        return true;
    }

    private Renderer[] passengerRenderers;
    private bool[] previousVisibility;
    private float cold, shelterCheck;
    private bool sheltered;
    public float Cold => cold;

    public void BeginFlight()
    {
        if (passengerRenderers == null)
        {
            passengerRenderers = body.GetComponentsInChildren<Renderer>(true);
            previousVisibility = new bool[passengerRenderers.Length];
        }
        for (int i = 0; i < passengerRenderers.Length; i++)
        {
            Renderer r = passengerRenderers[i];
            if (r == null) continue;
            previousVisibility[i] = r.forceRenderingOff;
            r.forceRenderingOff = true;
        }
        body.speed = 0;
        cc.enabled = false;
        prompt = "";
    }

    public void EndFlight(Vector3 gate, float heading)
    {
        for (int i = 0; i < passengerRenderers.Length; i++)
            if (passengerRenderers[i] != null) passengerRenderers[i].forceRenderingOff = previousVisibility[i];
        if (Physics.Raycast(gate + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, SolidMask, QueryTriggerInteraction.Ignore))
            gate = hit.point;
        transform.SetPositionAndRotation(gate + Vector3.up * .08f, Quaternion.Euler(0,heading,0));
        yaw = heading;
        pitch = 10;
        fall = 0;
        planar = Vector3.zero;
        prompt = "";
        cc.enabled = true;
    }

    private float Exposure(float dt)
    {
        if (Time.time >= shelterCheck)
        {
            shelterCheck = Time.time + .5f;
            sheltered = Physics.Raycast(transform.position + Vector3.up * 1.5f, Vector3.up, 10f, SolidMask, QueryTriggerInteraction.Ignore);
        }
        float height = Mathf.InverseLerp(400,1800,transform.position.y);
        NamcheWeather w = NamcheWeather.Main;
        float weather = w == null ? 0 : .3f * w.Fall + .2f * Mathf.InverseLerp(6,22,w.WindSpeed);
        float target = sheltered ? 0 : Mathf.Clamp01(height * .55f + weather + NamcheSky.Night * .25f);
        cold = Mathf.MoveTowards(cold,target,dt / (sheltered ? 18f : 90f));
        return 1 + .22f * height + .25f * cold;
    }

    void Update()
    {
        if (KhumbuFlight.Riding) return;
        if (Time.timeScale == 0f || NamcheLoading.Active) return;                    // paused, or the start menu is open
        Time.timeScale = Time.unscaledTime < freezeUntil ? 0.05f : Time.unscaledTime < slowUntil ? 0.35f : 1f;
        if (health > 0f && Time.time > hurtAt + 6f) health = Mathf.Min(1f, health + Time.deltaTime / 45f);
        prompt = "";
        if (riding != null || down) stamina = Mathf.Min(1f, stamina + Time.deltaTime / 10f);
        if (down) { Lie(); return; }
        if (getting || leaving) { Swing(); return; }
        if (vaulting) { Over(); return; }
        if (riding != null)
        {
            if (riding.Speed > 3f) { prompt = "E  jump out"; if (NamcheInput.Use) Bail(); return; }
            NamcheCar car = riding as NamcheCar;
            if (car != null)                                                         // E stops the car first, then the driver gets out
            {
                prompt = "E  get out";
                if (NamcheInput.Use) car.stopping = !car.stopping;
                if (Mathf.Abs(NamcheInput.Move.y) > 0.3f) car.stopping = false;
                if (car.stopping && riding.Speed < 1.2f) { leaving = true; mountAt = Time.time; riding.Hold(true); }
            }
            else if (riding.Speed < 4f)
            {
                prompt = "E  get off";
                if (NamcheInput.Use) { if (riding.Speed < 1.2f) { leaving = true; mountAt = Time.time; riding.Hold(true); } else Dismount(); }
            }
            return;
        }
        if (KhumbuFlight.TryBoard(this)) return;
        if (prompt.Length > 0) { Walk(); return; }
        NamcheRide close = null;
        float best = float.MaxValue;
        foreach (NamcheRide r in NamcheRide.All)
        {
            float far = (r.transform.TransformPoint(r.doorAt) - transform.position).sqrMagnitude;
            if (far < best && r.Near(transform.position)) { best = far; close = r; }
        }
        if (close != null && !Swimming)
        {
            prompt = close.Fallen ? "E  pick up the bike" : (close.isCar ? "E  drive the " : "E  ride the ") + close.rideName;
            if (NamcheInput.Use) { if (close.Fallen) close.PutUpright(); else Mount(close); return; }
        }
        else if (!Swimming && NamcheUse.Try(this)) return;
        Walk();
    }

    void Walk()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (Time.time > waterCheck) { waterCheck = Time.time + 0.1f; hasWater = Water(transform.position, out waterAt); }
        float depth = hasWater ? waterAt - transform.position.y : -1f;
        bool swimming = depth > 1.25f;

        Vector2 m = Vector2.ClampMagnitude(NamcheInput.Move, 1f);
        Vector3 wish = Quaternion.Euler(0, yaw, 0) * new Vector3(m.x, 0, m.y);
        bool run = NamcheInput.Run && NamcheArms.Zoom < 0.2f && !tired && m.sqrMagnitude > 0.1f;
        float top = swimming ? swimSpeed * (tired ? 0.6f : 1f) : run ? runSpeed * Mathf.Lerp(0.82f, 1f, stamina * 4f) : walkSpeed;
        float uphill = Mathf.Clamp01(Vector3.Dot(wish.normalized, -Vector3.ProjectOnPlane(groundNormal, Vector3.up)) * 2f);
        float use = swimming ? (m.sqrMagnitude > 0.1f ? 1f / 70f : 0f) : run ? (1f + uphill * 1.2f) / 26f : 0f;
        float exertion = Exposure(dt);
        use *= exertion;
        if (use > 0f) { stamina = Mathf.Max(0f, stamina - use * dt); restFrom = Time.time + 0.8f; if (stamina <= 0f) tired = true; }
        else if (Time.time > restFrom) stamina = Mathf.Min(1f, stamina + dt / exertion / (m.sqrMagnitude > 0.1f ? 11f : 5.5f));
        if (tired && stamina > 0.3f) tired = false;
        if (!swimming && depth > 0.3f) top *= Mathf.Lerp(1f, 0.45f, depth);

        bool grounded = cc.isGrounded;
        if (grounded) lastGround = Time.time;
        float steep = Vector3.Angle(groundNormal, Vector3.up);
        if (grounded && !swimming)                                                   // slower uphill, like a real climb
        {
            float climb = Vector3.Dot(wish.normalized, -Vector3.ProjectOnPlane(groundNormal, Vector3.up));
            top *= 1f - Mathf.Clamp(climb, -0.1f, 0.75f) * 0.75f;
        }
        if (NamcheArms.Fists) top *= 0.72f;                                          // light steps with the fists up
        // quick off the mark, softer to a stop: no gliding, and no jerk either
        float grip = swimming ? 4f : !OnGround ? 5f : wish.sqrMagnitude < 0.01f ? 13f : Vector3.Dot(planar, wish) < 0f ? 24f : 15f;
        planar = Vector3.MoveTowards(planar, wish * top, grip * dt);

        // a jump pressed just before landing, or just after an edge, still counts
        bool jumpKey = NamcheInput.JumpHeld;
        if (jumpKey && !jumpHeldBefore) jumpWanted = Time.time + 0.14f;
        jumpHeldBefore = jumpKey;
        bool canJump = steep < cc.slopeLimit && !tired && stamina > 0.05f && !swimming;
        if (Time.time < jumpWanted && canJump && Time.time - lastGround < 0.2f && Vault(wish)) return;

        if (swimming) fall = Mathf.Lerp(fall, (waterAt - 1.30f - transform.position.y) * 3f, 1f - Mathf.Exp(-5f * dt));
        else if (grounded && fall < -13.5f) { Crash(planar + Vector3.up * (fall * 0.35f), transform.right * 3f, -fall - 6f); return; }   // fell too far
        else if (grounded && fall < 0f)
        {
            float landing = -fall;
            if (landing > 4.5f) NamcheSounds.Play("Land", transform.position, Mathf.Clamp01(landing / 13f), 1f, 3f);
            if (landing > 10f) { Hurt((landing - 9f) * 0.05f, 0.05f); NamcheSounds.Any("Hurt", 2, transform.position + Vector3.up * 1.6f, 0.5f); Shake(landing * 0.02f); }
            fall = -3f;
            jumped = false;
            if ((jumpKey || Time.time < jumpWanted) && canJump) Jump();
        }
        else if (!grounded && !jumped && Time.time < jumpWanted && Time.time - lastGround < 0.12f && canJump) Jump();
        else fall = Mathf.Max(fall - (jumped && fall > 2.2f && !jumpKey ? 30f : 13.2f) * dt, -55f);         // letting go early makes a short hop

        Vector3 v = planar;
        RaycastHit under;                                                            // the edge of a stair or stone also looks steep, so ask the ground right below too
        if (steep > cc.slopeLimit && Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out under, 1f, SolidMask, QueryTriggerInteraction.Ignore) && Vector3.Angle(under.normal, Vector3.up) < cc.slopeLimit) steep = 0f;
        if (grounded && steep > cc.slopeLimit && !swimming)                          // too steep to stand on: slide
            v = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized * Mathf.Lerp(3f, 9f, (steep - cc.slopeLimit) / 35f) + planar * 0.25f;
        v.y += fall;
        groundNormal = Vector3.up;
        Vector3 before = transform.position;
        CollisionFlags touched = cc.Move(v * dt);
        if ((touched & CollisionFlags.Above) != 0 && fall > 0f) fall = 0f;           // bumped the head
        Vector3 moved = transform.position - before;
        moved.y = 0f;

        float turn = 0f;
        if (wish.sqrMagnitude > 0.01f)
        {
            Quaternion to = Quaternion.LookRotation(wish);
            turn = Mathf.Clamp(Mathf.DeltaAngle(transform.eulerAngles.y, to.eulerAngles.y) / 60f, -1f, 1f);
            transform.rotation = Quaternion.Slerp(transform.rotation, to, 1f - Mathf.Exp(-9f * dt));
        }
        body.speed = Mathf.Min(moved.magnitude / dt, top + 0.5f);
        body.turn = Mathf.Lerp(body.turn, turn, 1f - Mathf.Exp(-6f * dt));
        body.mode = swimming ? NamcheBody.Mode.Swim : OnGround ? NamcheBody.Mode.Ground : NamcheBody.Mode.Air;

        if (transform.position.y < -440f)                                            // fell out of the world
        {
            cc.enabled = false;
            transform.position = spawn + Vector3.up;
            cc.enabled = true;
            fall = 0f;
        }
    }

    void Jump()
    {
        stamina = Mathf.Max(0f, stamina - 0.04f);
        restFrom = Time.time + 0.8f;
        jumped = true;
        jumpWanted = -1f;
        NamcheSounds.Any("Effort", 2, transform.position + Vector3.up * 1.6f, 0.35f);
        fall = Mathf.Sqrt(2f * 13.2f * jumpHeight);
        lastGround = -1f;
    }

    /// A wall or ledge up to chest height right ahead: put the hands on it and go over.
    bool Vault(Vector3 wish)
    {
        Vector3 d = wish.sqrMagnitude > 0.05f ? wish.normalized : transform.forward;
        RaycastHit wall = new RaycastHit(), top;
        bool found = false;
        for (float y = 0.40f; y < 1.3f && !found; y += 0.25f)
            found = Physics.SphereCast(transform.position + Vector3.up * y - d * 0.15f, 0.10f, d, out wall, 1.0f, SolidMask, QueryTriggerInteraction.Ignore) && wall.normal.y < 0.45f && !(wall.collider is TerrainCollider);
        if (!found || (wall.rigidbody != null && !wall.rigidbody.isKinematic)) return false;                    // loose things get pushed, not climbed
        Vector3 into = Vector3.ProjectOnPlane(-wall.normal, Vector3.up).normalized;
        if (Vector3.Dot(into, d) < 0.45f) return false;
        Vector3 over = wall.point + into * 0.22f;
        if (!Physics.Raycast(new Vector3(over.x, transform.position.y + 2.05f, over.z), Vector3.down, out top, 1.75f, SolidMask, QueryTriggerInteraction.Ignore)) return false;
        float h = top.point.y - transform.position.y;
        if (h < 0.45f || h > 1.65f || top.normal.y < 0.6f) return false;
        if (Physics.CheckCapsule(top.point + Vector3.up * 0.42f, top.point + Vector3.up * 1.2f, 0.20f, SolidMask, QueryTriggerInteraction.Ignore)) return false;       // no room up there
        RaycastHit land;
        vaultTo = top.point + into * 0.10f;                                                                      // stand on it, unless there is ground close behind it
        Vector3 beyond = wall.point + into * 1.15f;
        if (Physics.Raycast(new Vector3(beyond.x, top.point.y + 0.6f, beyond.z), Vector3.down, out land, h + 2.4f, SolidMask, QueryTriggerInteraction.Ignore) && land.normal.y > 0.6f
            && !Physics.CheckCapsule(land.point + Vector3.up * 0.45f, land.point + Vector3.up * 1.5f, 0.24f, SolidMask, QueryTriggerInteraction.Ignore)) vaultTo = land.point;
        vaultTo += Vector3.up * 0.05f;
        vaultFrom = transform.position;
        vaultOver = new Vector3(top.point.x, top.point.y, top.point.z);
        vaultWay = into;
        vaultAt = 0f;
        vaultTime = 0.50f + 0.24f * h;
        vaulting = true;
        jumpWanted = -1f;
        body.vaultEdge = new Vector3(wall.point.x, top.point.y, wall.point.z);
        stamina = Mathf.Max(0f, stamina - 0.05f);
        restFrom = Time.time + 0.6f;
        cc.enabled = false;
        NamcheSounds.Any("Effort", 2, transform.position + Vector3.up * 1.5f, 0.4f);
        NamcheSounds.Any("Cloth", 2, transform.position + Vector3.up, 0.6f);
        return true;
    }

    void Over()
    {
        float dt = Time.deltaTime;
        vaultAt = Mathf.Min(1f, vaultAt + dt / vaultTime);
        float t = vaultAt, u = t * t * (3f - 2f * t);
        Vector3 mid = vaultOver + Vector3.up * -0.28f;                                                            // the hips pass just above the top, the legs fold beside it
        Vector3 a = Vector3.Lerp(vaultFrom, mid, Mathf.Clamp01(u * 2f)), b = Vector3.Lerp(mid, vaultTo, Mathf.Clamp01(u * 2f - 1f));
        Vector3 c = 2f * mid - (vaultFrom + vaultTo) * 0.5f;                                                      // a curve through all three
        transform.position = Vector3.Lerp((1f - u) * (1f - u) * vaultFrom + 2f * u * (1f - u) * c + u * u * vaultTo, u < 0.5f ? a : b, 0.25f);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(vaultWay), 1f - Mathf.Exp(-16f * dt));
        body.mode = NamcheBody.Mode.Ground;
        body.speed = 0f;
        body.vault = Mathf.Max(t, 0.001f);
        if (t < 1f) return;
        vaulting = false;
        body.vault = 0f;
        transform.position = vaultTo;
        cc.enabled = true;
        fall = -1f;
        jumped = false;
        planar = vaultWay * 2.6f;
        lastGround = Time.time;
        NamcheSounds.Play("Land", transform.position, 0.35f, 1.1f, 3f);
    }

    void StopVault() { vaulting = false; if (body != null) body.vault = 0f; }

    // ------------------------------------------------------------------ fighting
    /// A step into the blow.
    public void Lunge(float speed) { if (!vaulting && riding == null) planar += transform.forward * speed; }
    /// Is there breath left for another blow?
    public bool Spend(float breath) { if (tired || stamina < breath) return false; stamina -= breath; restFrom = Time.time + 0.7f; return true; }
    /// The world holds its breath for a moment when a blow lands.
    public void Freeze(float seconds) { freezeUntil = Mathf.Max(freezeUntil, Time.unscaledTime + seconds); }

    /// Somebody hits the climber. Fists up and facing them takes most of it.
    public bool Struck(Vector3 from, Vector3 d, float power)
    {
        if (down || riding != null || vaulting || getting || leaving || KhumbuFlight.Riding) return false;
        Vector3 to = from - transform.position;
        to.y = 0f;
        bool blocked = NamcheArms.Guarding && Vector3.Dot(transform.forward, to.normalized) > 0.35f && Spend(0.04f);
        Shake(blocked ? 0.12f : 0.18f + power * 0.09f);
        planar += d * (power * (blocked ? 0.6f : 1.7f));
        if (blocked) { NamcheSounds.Play("Fist", transform.position + Vector3.up * 1.4f, 0.4f, 0.8f, 3f); return true; }
        body.stagger = 1f;
        Hurt(power * 0.045f);
        NamcheSounds.Any("Hurt", 2, transform.position + Vector3.up * 1.6f, 0.6f);
        if (health <= 0f) Crash(d * 3.2f + Vector3.up * 1.6f, Vector3.Cross(Vector3.up, d) * 3f, 5f);
        return true;
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y > 0.2f) groundNormal = hit.normal;
        Rigidbody rb = hit.rigidbody;
        if (rb != null && !rb.isKinematic && hit.moveDirection.y > -0.3f)
        {
            // pushes with the strength of his legs: light things get carried along at his own speed, heavy ones only creep
            Vector3 d = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            float lack = Mathf.Max(0f, Vector3.Dot(planar, d) - Vector3.Dot(rb.GetPointVelocity(hit.point), d));
            rb.AddForceAtPosition(d * Mathf.Min(lack * rb.mass, 420f * Time.deltaTime), hit.point, ForceMode.Impulse);
        }
    }

    public void Mount(NamcheRide r)
    {
        riding = last = r;
        cc.enabled = false;
        transform.SetParent(r.transform, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        NamcheBike b = r as NamcheBike;
        NamcheCar c = r as NamcheCar;
        if (b != null)
        {
            body.mode = NamcheBody.Mode.Ride;
            body.gripL = b.gripL; body.gripR = b.gripR; body.pegL = b.pegL; body.pegR = b.pegR;
        }
        else
        {
            body.mode = NamcheBody.Mode.Drive;
            body.seat = c.seat;
            body.wheelAt = c.transform.InverseTransformPoint(c.steering.position);
            body.wheelTurn = body.pedal = 0f;
            body.ShowPack(false);
        }
        NamcheSounds.Any("Cloth", 2, r.transform.position + Vector3.up, 0.5f);
        body.ShowAxe(false);
        planar = Vector3.zero;
        r.Board(this);
        r.Hold(true);
        getting = true;
        mountAt = Time.time;
        body.mount = 0f;
        body.footL = 1f;
        body.footR = body.kickL = body.kickR = body.surge = body.bump = 0f;
    }

    /// Swings the leg over the seat, or back again.
    void Swing()
    {
        float t = (Time.time - mountAt) / (riding == null ? 1f : riding.mountTime * (getting ? 1f : 0.8f));
        body.mount = Mathf.Clamp01(getting ? t : 1f - t);
        if (t < 1f || riding == null) { if (riding == null) getting = leaving = false; return; }
        if (getting) riding.Hold(false);
        bool off = leaving;
        getting = leaving = false;
        if (off) Dismount();
    }

    void Hurt(float part, float least = 0f)
    {
        if (part <= 0f) return;
        health = Mathf.Max(Mathf.Min(health, least), health - part);
        hurtAt = Time.time;
    }

    /// Out of the door at speed: the vehicle rolls on and the climber pays for it.
    void Bail()
    {
        NamcheRide r = riding;
        float v = r.Speed;
        Vector3 going = r.GetComponent<Rigidbody>().linearVelocity, side = r.transform.right * r.exitSide;
        NamcheBike b = r as NamcheBike;
        if (b != null) b.Fall(v * 0.4f, side);                                       // lets go of the handlebars: the bike falls too
        else
        {
            transform.position += side * 0.7f;
            Crash(going * 0.85f + side * 3f + Vector3.up * 1.4f, Vector3.Cross(Vector3.up, going).normalized * Mathf.Clamp(v * 0.4f, 1.5f, 6f), v * 0.4f);
        }
        Hurt(0.06f + v * 0.02f);
    }

    /// Goes limp and tumbles. hit: how sudden the stop was, in metres per second.
    public void Crash(Vector3 velocity, Vector3 spin, float hit)
    {
        if (down) return;
        StopVault();
        NamcheRide b = riding;
        riding = null;
        getting = leaving = false;
        if (b != null) { transform.SetParent(null, true); transform.localScale = Vector3.one; body.ragdoll.Ignore(b.GetComponentsInChildren<Collider>(true)); if (b.isCar) { b.Leave(); body.ShowPack(true); } }
        cc.enabled = false;
        down = true;
        downAt = Time.time;
        stillFor = 0f;
        body.ShowAxe(false);
        body.ragdoll.Go(Vector3.ClampMagnitude(velocity, 32f), Vector3.ClampMagnitude(spin, 10f));
        Shake(hit * 0.05f);
        if (hit > 9f) slowUntil = Time.unscaledTime + 0.9f;
        NamcheSounds.Any("Hurt", 2, transform.position + Vector3.up, 0.8f);
        stamina = Mathf.Min(stamina, 0.4f);
        Hurt((hit - 5f) * 0.03f);
    }

    /// A knock while driving.
    public void Jolt(float hit)
    {
        Shake(hit * 0.04f);
        if (hit > 5f) NamcheSounds.Any("Effort", 2, transform.position + Vector3.up * 1.2f, 0.6f);
        if (hit > 11f) slowUntil = Time.unscaledTime + 0.7f;
        Hurt((hit - 8f) * 0.02f, 0.05f);
    }

    /// Food, tea or a blessing: gives back health and breath.
    public void Rest(float heal, float breath) { health = Mathf.Min(1f, health + heal); stamina = Mathf.Min(1f, stamina + breath); tired = false; }
    public void Shake(float amount) { shake = Mathf.Clamp(Mathf.Max(shake, amount), 0f, 0.8f); }

    void Lie()
    {
        stillFor = body.ragdoll.Speed < 0.7f ? stillFor + Time.deltaTime : 0f;
        float t = Time.time - downAt;
        if (health <= 0f)                                                            // out cold: wakes up at the nearest place
        {
            if (t > 2.4f && !rescued && NamcheMenu.Instance != null) { rescued = true; NamcheMenu.Instance.game.Rescue(transform.position); }
            return;
        }
        if (t > 1.5f) prompt = "Space  get up";
        Vector3 p = body.ragdoll.Hips.position;
        if (!(stillFor > 1.2f || t > 9f || (t > 1.5f && NamcheInput.JumpHeld) || p.y < -440f)) return;
        RaycastHit h;
        if (p.y < -440f) p = spawn;
        else if (Physics.Raycast(p + Vector3.up * 0.8f, Vector3.down, out h, 6f, SolidMask, QueryTriggerInteraction.Ignore)) p = h.point + Vector3.up * 0.05f;
        body.BlendFromHere();
        body.ragdoll.Stop();
        Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        transform.SetPositionAndRotation(p, Quaternion.LookRotation(f.sqrMagnitude > 0.01f ? f : Vector3.forward));
        cc.enabled = true;
        fall = 0f;
        planar = Vector3.zero;
        lastGround = Time.time;
        body.speed = 0f;
        body.mode = NamcheBody.Mode.Ground;
        body.ShowAxe(true);
        down = false;
    }

    /// Takes the climber and the bike to another place.
    public void Travel(Vector3 to, float heading)
    {
        if (riding != null) { getting = leaving = false; Dismount(); }
        RaycastHit h;
        if (Physics.Raycast(to + Vector3.up * 6f, Vector3.down, out h, 60f, SolidMask, QueryTriggerInteraction.Ignore)) to = h.point;
        Teleport(to + Vector3.up * 0.06f, heading);
        Quaternion q = Quaternion.Euler(0, heading, 0);
        NamcheRide ride = Last;
        foreach (NamcheRide r in NamcheRide.All)                                     // nobody arrives inside a parked car
            if (r != ride && (r.transform.position - to).sqrMagnitude < 12f) Park(r, to, heading);
        if (ride != null) Park(ride, to, heading);
        pitch = 8f;
    }

    static readonly Collider[] inTheWay = new Collider[1];

    /// Puts a vehicle down close by, on the flattest dry ground with nothing in the way.
    static void Park(NamcheRide ride, Vector3 to, float heading)
    {
        Quaternion q = Quaternion.Euler(0, heading, 0);
        Vector3 first = ride.isCar ? new Vector3(-2.6f, 0, 3.2f) : new Vector3(1.4f, 0, 1.8f), best = to + q * first;
        float turned = heading + (ride.isCar ? 0f : 25f), least = float.MaxValue;
        for (int i = 0; i < 49; i++)
        {
            float ring = ride.isCar ? 4.1f + (i - 1) / 16 * 2.5f : 2.3f + (i - 1) / 16 * 1.5f;
            Vector3 p = to + (i == 0 ? q * first : Quaternion.Euler(0, heading - 40f + (i - 1) % 16 * 22.5f, 0) * Vector3.forward * ring);
            RaycastHit h;
            if (!Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out h, 40f, SolidMask, QueryTriggerInteraction.Ignore)) continue;
            p = h.point;
            float y, cost = Vector3.Angle(h.normal, Vector3.up) + (p - to).magnitude * 0.8f + Mathf.Abs(p.y - to.y) * 2f;
            if (Water(p, out y) && y > p.y - 0.1f) cost += 100f;
            Vector3 half = ride.isCar ? new Vector3(1.1f, 0.6f, 2.5f) : new Vector3(0.45f, 0.5f, 1.1f);
            if (Physics.OverlapBoxNonAlloc(p + Vector3.up * (half.y + 0.75f), half, inTheWay, Quaternion.Euler(0, turned, 0), SolidMask, QueryTriggerInteraction.Ignore) > 0) cost += 60f;
            foreach (NamcheRide r in NamcheRide.All) if (r != ride && (r.transform.position - p).sqrMagnitude < (r.isCar || ride.isCar ? 20f : 4f)) cost += 80f;
            if (cost < least) { least = cost; best = p; }
        }
        ride.Place(best + Vector3.up * 0.2f, Quaternion.Euler(0, turned, 0));
        ride.PutUpright();
    }

    static readonly Collider[] around = new Collider[16];

    /// Would somebody standing here be inside a car?
    static bool InCar(Vector3 p)
    {
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.45f, p + Vector3.up * 1.5f, 0.24f, around, 1 << ActorLayer, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (around[i].GetComponentInParent<NamcheCar>() != null && around[i].GetComponentInParent<NamchePlayer>() == null) return true;
        return false;
    }

    public void Dismount()
    {
        NamcheRide b = riding;
        if (b == null) return;
        body.ShowPack(true);
        float out1 = b.exitAt;
        riding = null;
        transform.SetParent(null, true);
        Vector3 flat = Vector3.ProjectOnPlane(b.transform.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, flat);
        Vector3 p = b.transform.position + Vector3.up * (b.isCar ? 2.4f : 0.3f);          // no room on any side: onto the roof, never inside the car
        for (int i = 0; i < 4; i++)                                                  // left first, like a real bike
        {
            Vector3 q = b.transform.position + (b.isCar ? b.transform.TransformPoint(b.doorAt) - b.transform.position : Vector3.zero) * (i == 0 ? 1f : 0f) + (i == 0 ? (b.isCar ? Vector3.zero : -right) : i == 1 ? right * -b.exitSide : i == 2 ? flat * -1.6f : flat * 1.8f) * out1;
            RaycastHit h;
            if (!Physics.Raycast(q + Vector3.up * 2f, Vector3.down, out h, 6f, SolidMask, QueryTriggerInteraction.Ignore)) continue;
            Vector3 c = h.point + Vector3.up * 0.06f;
            if (Physics.OverlapCapsuleNonAlloc(c + Vector3.up * 0.45f, c + Vector3.up * 1.5f, 0.26f, near, SolidMask, QueryTriggerInteraction.Ignore) == 0 && !InCar(c)) { p = c; break; }
        }
        transform.SetPositionAndRotation(p, Quaternion.LookRotation(flat));
        transform.localScale = Vector3.one;
        cc.enabled = true;
        fall = 0f;
        body.ShowAxe(true);
        body.speed = 0f;
        body.mode = NamcheBody.Mode.Ground;
        body.mount = 1f;
        b.Hold(false);
        b.Leave();
    }

    // riding camera: a focus carried along with the ride and pulled onto it by a critically damped spring, and its roll
    NamcheRide camRide;
    Vector3 camFocus, camVel, camSpring;
    float camYawVel, camPitchVel, camRoll, camRollVel;

    void LateUpdate()
    {
        if (KhumbuFlight.Riding || cam == null || Time.timeScale == 0f || NamcheLoading.Active) return;
        float dt = Time.deltaTime;
        Vector2 look = NamcheInput.Look * ((1f - 0.55f * NamcheArms.Zoom)) * (mouseSpeed * NamcheSettings.Mouse);
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, -35f, 70f);
        lookIdle = look.sqrMagnitude > 0.0004f ? 0f : lookIdle + dt;
        Vector3 focus;
        float want, fov = 55f;
        if (riding != null)
        {
            Rigidbody moving = riding.GetComponent<Rigidbody>();
            Vector3 v = moving != null && !moving.isKinematic ? moving.linearVelocity : Vector3.zero, flat = new Vector3(v.x, 0f, v.z);
            Vector3 ahead = Vector3.ProjectOnPlane(riding.transform.forward, Vector3.up);
            float speed = riding.Speed;
            // aim a little ahead along the way it is going. The focus moves with the low-passed velocity and a spring pulls
            // it onto the aim, so suspension bob and bumps are filtered out without the camera lagging behind at speed
            Vector3 aim = riding.transform.position + Vector3.up * riding.camHeight + Vector3.ClampMagnitude(flat * 0.06f, 2f);
            if (camRide != riding) { camRide = riding; camFocus = aim; camVel = v; camSpring = Vector3.zero; camYawVel = camPitchVel = 0f; }
            camVel = Vector3.Lerp(camVel, v, 1f - Mathf.Exp(-6f * dt));
            camFocus += camVel * dt;
            camFocus = Vector3.SmoothDamp(camFocus, aim, ref camSpring, 0.12f, Mathf.Infinity, dt);
            focus = camFocus;
            want = riding.camDistance + speed * 0.05f;
            fov += speed * 0.55f;
            if (getting || leaving) focus += riding.transform.right * (0.4f * riding.exitSide * (1f - body.mount));
            if (lookIdle > 0.15f && speed > 2f)                                      // swing back behind; looking around pauses this only while the look input moves
            {
                float heading = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
                if (flat.magnitude > 3f && Vector3.Dot(flat, ahead) > 0f) heading = Mathf.LerpAngle(heading, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 0.8f);   // in a slide, look where it is going
                yaw = Mathf.SmoothDampAngle(yaw, heading, ref camYawVel, 0.35f, Mathf.Infinity, dt);
                float hill = Mathf.Asin(Mathf.Clamp(-riding.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                pitch = Mathf.SmoothDamp(pitch, Mathf.Clamp(11f + hill * 0.6f, -12f, 40f), ref camPitchVel, 0.5f, Mathf.Infinity, dt);
            }
            else camYawVel = camPitchVel = 0f;
            NamcheBike ridden = riding as NamcheBike;
            camRoll = Mathf.SmoothDamp(camRoll, ridden != null && !ridden.Fallen ? ridden.LeanAngle * 0.3f : 0f, ref camRollVel, 0.15f, Mathf.Infinity, dt);   // leans with the bike, a third as much
        }
        else if (down)
        {
            focus = body.ragdoll.Hips.position + Vector3.up * 0.5f;
            want = 4.6f;
        }
        else
        {
            focus = transform.position + Vector3.up * 1.5f + Quaternion.Euler(0, yaw, 0) * Vector3.right * 0.35f;
            want = Mathf.Lerp(3.3f, NamcheArms.Scope ? 0.5f : 1.25f, NamcheArms.Zoom);                         // closer over the shoulder while aiming
            focus += Quaternion.Euler(0, yaw, 0) * Vector3.right * ((NamcheArms.Scope ? 0.16f : 0.18f) * NamcheArms.Zoom);
            fov = Mathf.Lerp(55f, NamcheArms.Scope ? 20f : 42f, NamcheArms.Zoom);
        }
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-4f * dt));
        if (riding == null) { camRide = null; camRoll = Mathf.SmoothDamp(camRoll, 0f, ref camRollVel, 0.15f, Mathf.Infinity, dt); }
        Quaternion q = Quaternion.Euler(pitch, yaw, camRoll);                       // the roll leaves q * Vector3.back unchanged
        RaycastHit h;
        float room = want;
        if (Physics.SphereCast(focus, 0.22f, q * Vector3.back, out h, want, SolidMask, QueryTriggerInteraction.Ignore) && h.rigidbody == null) room = Mathf.Max(h.distance - 0.05f, 0.5f);
        if (riding == null && Physics.SphereCast(focus, 0.2f, q * Vector3.back, out h, room, 1 << ActorLayer, QueryTriggerInteraction.Ignore) && h.rigidbody != null && h.rigidbody.GetComponent<NamcheCar>() != null) room = Mathf.Max(h.distance - 0.05f, 0.6f);
        if (riding == null && !down)
            foreach (NamcheRide r in NamcheRide.All)                                 // never inside a parked car
            {
                if (!r.isCar || (r.transform.position - focus).sqrMagnitude > 64f) continue;
                for (int i = 0; i < 12 && room > 0.6f; i++)
                {
                    Vector3 e = r.transform.InverseTransformPoint(focus + q * Vector3.back * room);
                    if (Mathf.Abs(e.x) > 1.15f || Mathf.Abs(e.z) > 2.6f || e.y > 2.2f || e.y < -0.5f) break;
                    room = Mathf.Max(0.6f, room * 0.85f);
                }
            }
        dist = room < dist ? room : Mathf.Lerp(dist, room, 1f - Mathf.Exp(-4f * dt));
        if (shake > 0.001f)
        {
            float n = Time.unscaledTime * 23f;
            q *= Quaternion.Euler((Mathf.PerlinNoise(n, 0.3f) - 0.5f) * shake * 16f, (Mathf.PerlinNoise(0.7f, n) - 0.5f) * shake * 16f, (Mathf.PerlinNoise(n, n) - 0.5f) * shake * 12f);
            shake *= Mathf.Exp(-4.5f * Time.unscaledDeltaTime);
        }
        Vector3 eye = focus + Quaternion.Euler(pitch, yaw, 0) * Vector3.back * dist;
        if (riding == null && !down && Swimming) eye.y = Mathf.Max(eye.y, waterAt + 0.35f);        // never half under water
        cam.transform.SetPositionAndRotation(eye, q);
    }

    /// Where the camera looks; used by tests and cut-scenes.
    public void SetView(float newYaw, float newPitch) { yaw = newYaw; pitch = newPitch; }

    public void Teleport(Vector3 p, float heading)
    {
        StopVault();
        if (down) { body.ragdoll.Stop(); down = false; body.ShowAxe(true); }
        stamina = health = 1f;
        tired = rescued = false;
        cc.enabled = false;
        transform.SetPositionAndRotation(p, Quaternion.Euler(0, heading, 0));
        cc.enabled = true;
        fall = 0f;
        planar = Vector3.zero;
        yaw = heading;
    }
}
