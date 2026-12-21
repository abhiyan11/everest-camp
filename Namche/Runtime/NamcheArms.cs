using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// The weapons the climber has bought: taking them out, aiming, shooting, reloading, and the small display for money and ammunition.
[DefaultExecutionOrder(50)]
public class NamcheArms : MonoBehaviour
{
    public class Weapon
    {
        public string name, note, rounds, sound;
        public int price, mag, pack, packPrice, pellets = 1;
        public float wait, spread, push, kick, reload;
        public bool blade, small, auto, scope;                // a knife; held in one hand; fires while the trigger is held; has a scope
        public Vector3 fore, muzzle;                          // where the left hand holds it, and where the shot leaves
    }

    public static readonly Weapon[] All =
    {
        new Weapon { name = "Yeti 9 pistol", note = "Light and quick, 12 rounds", rounds = "pistol rounds", sound = "Gun_Pistol", price = 900, mag = 12, pack = 24, packPrice = 120, wait = 0.22f, spread = 0.9f, push = 5f, kick = 0.5f, reload = 1.2f, fore = new Vector3(-0.015f, -0.05f, 0.01f), muzzle = new Vector3(0f, 0.066f, 0.17f), small = true },
        new Weapon { name = "Khumbu 12 shotgun", note = "Two barrels, smashes crates up close", rounds = "shells", sound = "Gun_Shotgun", price = 1800, mag = 2, pack = 12, packPrice = 180, pellets = 9, wait = 0.42f, spread = 3.2f, push = 5f, kick = 1.2f, reload = 1.7f, fore = new Vector3(0f, 0f, 0.36f), muzzle = new Vector3(0f, 0.062f, 0.8f) },
        new Weapon { name = "Sagarmatha rifle", note = "Scoped, for long shots", rounds = "rifle rounds", sound = "Gun_Rifle", price = 3200, mag = 5, pack = 15, packPrice = 240, wait = 0.85f, spread = 0.12f, push = 22f, kick = 1f, reload = 2f, fore = new Vector3(0f, 0.005f, 0.36f), muzzle = new Vector3(0f, 0.062f, 0.93f), scope = true },
        new Weapon { name = "Khukuri", note = "The curved knife of the Gurkhas", sound = "Swing", price = 450, wait = 0.55f, push = 9f, blade = true },
        // modern ones, made by Tools/namche-gen
        new Weapon { name = "Annapurna AR-7 carbine", note = "Automatic, 30 rounds, red-dot sight", rounds = "5.56 rounds", sound = "Gun_AR", price = 5200, mag = 30, pack = 60, packPrice = 300, wait = 0.09f, spread = 0.55f, push = 9f, kick = 0.45f, reload = 1.8f, fore = new Vector3(0f, 0f, 0.45f), muzzle = new Vector3(0f, 0.05f, 0.84f), auto = true },
        new Weapon { name = "Gorkha SMG-9", note = "Fast and quiet, 32 rounds", rounds = "9 mm rounds", sound = "Gun_SMG", price = 3800, mag = 32, pack = 64, packPrice = 200, wait = 0.065f, spread = 1.2f, push = 5f, kick = 0.3f, reload = 1.5f, fore = new Vector3(0f, -0.03f, 0.25f), muzzle = new Vector3(0f, 0.045f, 0.44f), auto = true },
        new Weapon { name = "Everest .338 long rifle", note = "Bolt action, big scope, 5 rounds", rounds = ".338 rounds", sound = "Gun_Sniper", price = 7500, mag = 5, pack = 10, packPrice = 400, wait = 1.3f, spread = 0.05f, push = 40f, kick = 1.6f, reload = 2.6f, fore = new Vector3(0f, 0f, 0.5f), muzzle = new Vector3(0f, 0.05f, 1.17f), scope = true },
        new Weapon { name = "Kalash-pattern 7.62 rifle", note = "Automatic, 30 rounds, rugged and loud", rounds = "7.62 rounds", sound = "Gun_AK", price = 4600, mag = 30, pack = 60, packPrice = 320, wait = 0.1f, spread = 0.8f, push = 12f, kick = 0.6f, reload = 2f, fore = new Vector3(0f, 0f, 0.42f), muzzle = new Vector3(0f, 0.045f, 0.83f), auto = true },
        new Weapon { name = "Six-shot revolver", note = "Heavy and slow, 6 rounds", rounds = ".357 rounds", sound = "Gun_Rev", price = 1400, mag = 6, pack = 18, packPrice = 150, wait = 0.45f, spread = 0.7f, push = 9f, kick = 0.9f, reload = 2.2f, fore = new Vector3(-0.015f, -0.05f, 0.01f), muzzle = new Vector3(0f, 0.06f, 0.2f), small = true },
        new Weapon { name = "Ice axe", note = "A climber's axe: pick and adze", sound = "Swing", price = 600, wait = 0.7f, push = 11f, blade = true },
        new Weapon { name = "Hasiya", note = "The curved sickle for grass and fodder", sound = "Swing", price = 250, wait = 0.45f, push = 7f, blade = true },
        new Weapon { name = "Lathi", note = "A long bamboo staff with a long reach", sound = "Swing", price = 120, wait = 0.6f, push = 13f, blade = true },
    };

    public GameObject[] models = new GameObject[0];           // in the order of the list above
    public ParticleSystem dust;
    public Light flash;
    public Transform flare;                                   // the flame at the muzzle
    public Material jacket;
    public Texture jacketFirst, jacketPlain, jacketCamo;
    public NamcheMenu menu;

    public static bool ScriptFire, ScriptAim, ScriptNext;     // for tests
    /// 0 to 1: how far the camera has moved in over the shoulder.
    public static float Zoom { get; private set; }
    public static bool Scope { get { return me != null && me.held >= 0 && All[me.held].scope; } }
    static NamcheArms me;
    static float waitUntil;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Forget() { me = null; Zoom = 0f; waitUntil = 0f; ScriptFire = ScriptAim = ScriptNext = false; }

    NamchePlayer player;
    readonly int[] loaded = new int[All.Length];
    int held = -1;                                            // -1: nothing in the hands
    float echoAt, nextShot, reloadAt, ready, kick, slash, hitAt = -1f, sayUntil, purseUntil;
    bool reloading;
    int purseWas = -1;
    GameObject screen;
    RectTransform cross;
    Text ammo, purse, said;

    public int Held { get { return held; } }

    // bare hands
    NamcheFight.Move blow, nextBlow, lastBlow;
    float blowAt, fistsUntil, comboUntil, guard, saluteUntil, countUntil;
    bool landed, saluted;
    int count;
    Text combo;
    /// The fists are up.
    public static bool Fists { get { return me != null && me.held < 0 && (me.guard > 0.2f || me.blow != NamcheFight.Move.None); } }
    /// The fists are up to take a blow, not to give one.
    public static bool Guarding { get { return me != null && me.held < 0 && me.blocking && me.blow == NamcheFight.Move.None; } }
    bool blocking;

    void Awake() { me = this; player = GetComponent<NamchePlayer>(); foreach (GameObject g in models) g.SetActive(false); flash.enabled = false; flare.gameObject.SetActive(false); }

    public static void Say(string s) { if (me == null) return; me.Make(); me.said.text = s; me.sayUntil = Time.time + 3.2f; }
    /// The click that closed a menu must not fire a shot.
    public static void Wait() { waitUntil = Time.unscaledTime + 0.25f; }

#if ENABLE_INPUT_SYSTEM
    static bool Free { get { return Mouse.current != null && Cursor.lockState == CursorLockMode.Locked; } }
    static bool Fire { get { return NamcheInput.Scripted ? Once(ref ScriptFire) : (Free && Mouse.current.leftButton.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame); } }
    static bool FireHeld { get { return NamcheInput.Scripted ? Once(ref ScriptFire) : (Free && Mouse.current.leftButton.isPressed) || (Gamepad.current != null && Gamepad.current.rightShoulder.isPressed); } }
    static bool Aim { get { return NamcheInput.Scripted ? ScriptAim : (Free && Mouse.current.rightButton.isPressed) || (Gamepad.current != null && Gamepad.current.leftShoulder.isPressed); } }
    static bool Next { get { return NamcheInput.Scripted ? Once(ref ScriptNext) : (Keyboard.current != null && Keyboard.current[Key.X].wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.dpad.right.wasPressedThisFrame); } }
#else
    static bool Free { get { return Cursor.lockState == CursorLockMode.Locked; } }
    static bool Fire { get { return NamcheInput.Scripted ? Once(ref ScriptFire) : Free && Input.GetMouseButtonDown(0); } }
    static bool FireHeld { get { return NamcheInput.Scripted ? Once(ref ScriptFire) : Free && Input.GetMouseButton(0); } }
    static bool Aim { get { return NamcheInput.Scripted ? ScriptAim : Free && Input.GetMouseButton(1); } }
    static bool Next { get { return NamcheInput.Scripted ? Once(ref ScriptNext) : Input.GetKeyDown(KeyCode.X); } }
#endif
    static bool Once(ref bool b) { bool was = b; b = false; return was; }

    /// Takes a weapon in the hand; -1 puts it away.
    public void Take(int n)
    {
        if (held >= 0) models[held].SetActive(false);
        held = n;
        reloading = false;
        slash = 0f;
        hitAt = -1f;
        NamcheBody b = player.body;
        b.Arm(n < 0 ? null : models[n].transform, n >= 0 && All[n].blade, n >= 0 && All[n].small, n < 0 ? Vector3.zero : All[n].fore);
        if (n < 0) { b.ShowAxe(player.riding == null); return; }
        models[n].SetActive(true);
        if (!All[n].blade && loaded[n] == 0 && NamchePurse.Ammo[n] > 0) Fill(n);
        NamcheSounds.Any("Cloth", 2, transform.position, 0.6f);
    }

    void Fill(int n) { int k = Mathf.Min(All[n].mag - loaded[n], NamchePurse.Ammo[n]); loaded[n] += k; NamchePurse.Ammo[n] -= k; }

    void Update()
    {
        Make();
        bool play = Time.timeScale > 0f && !NamcheLoading.Active && !NamcheShop.Open && (menu == null || !menu.Open);
        if (screen.activeSelf != play) screen.SetActive(play);
        if (!play) return;
        float dt = Time.deltaTime;
        bool can = !KhumbuFlight.Riding && player.riding == null && !player.Down && !player.Moving && !player.Swimming && !NamcheInput.MapUp;
        if (!can && held >= 0) Take(-1);
        if (can && Next)
        {
            int n = held;
            for (int i = 0; i <= All.Length; i++) { n = n >= All.Length - 1 ? -1 : n + 1; if (n < 0 || (NamchePurse.Guns >> n & 1) == 1) break; }
            if (n != held) Take(n);
            else if (NamchePurse.Guns == 0) Say("You have no weapon. Visit the shop Khukuri & Arms.");
        }
        bool aim = false;
        if (held >= 0)
        {
            Weapon w = All[held];
            bool quiet = Time.unscaledTime < waitUntil, fire = (w.auto ? FireHeld : Fire) && !quiet;
            aim = !w.blade && Aim && !reloading;
            LowerFists();
            if (w.blade) Blade(w, fire, dt);
            else
            {
                if (reloading && Time.time > reloadAt) { reloading = false; Fill(held); NamchePurse.Save(); }
                if (!reloading && loaded[held] < w.mag && NamchePurse.Ammo[held] > 0 && (NamcheInput.ResetBike || (fire && loaded[held] == 0)))
                {
                    reloading = true;
                    reloadAt = Time.time + w.reload;
                    NamcheSounds.Play("Gun_Reload", transform.position, 0.7f, held == 1 ? 0.85f : 1f);
                    fire = false;
                }
                if (fire && !reloading && Time.time > nextShot)
                {
                    ready = 1.3f;
                    if (loaded[held] == 0) { NamcheSounds.Play("Gun_Empty", transform.position, 0.6f); Say("No more " + w.rounds); nextShot = Time.time + 0.3f; }
                    else Shoot(w);
                }
            }
        }
        else if (can && !player.Vaulting) BareHands(dt);
        else LowerFists();
        ready = aim ? 0.35f : Mathf.Max(0f, ready - dt);
        bool up = held >= 0 && !All[held].blade && ready > 0f && !reloading;
        NamcheBody body = player.body;
        kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-11f * dt));
        body.aim = Mathf.MoveTowards(body.aim, up ? 1f : 0f, dt * 5.5f);
        body.kick = kick;
        body.slash = slash;
        body.reload = reloading ? Mathf.Clamp01(1f - (reloadAt - Time.time) / All[held].reload) : 0f;
        if (player.cam != null)
        {
            Vector3 e = player.cam.transform.eulerAngles;
            body.aimPitch = Mathf.DeltaAngle(0f, e.x);
            if (up || slash > 0f || (held < 0 && (blocking || blow != NamcheFight.Move.None))) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, e.y, 0f), 1f - Mathf.Exp(-22f * dt));
        }
        Zoom = Mathf.MoveTowards(Zoom, aim ? 1f : 0f, dt * 5f);
        if (held >= 0) body.ShowAxe(false);
        Display(aim);
    }

    void LowerFists()
    {
        blow = nextBlow = NamcheFight.Move.None;
        blocking = false;
        guard = 0f;
        NamcheBody b = player.body;
        b.guard = b.salute = 0f;
        b.strike = NamcheFight.Move.None;
        b.strikeAt = 0f;
    }

    /// Mukka, ghussa, kuhino, laat: every click throws the next blow while the last one still rolls. In the air it is a flying kick.
    void BareHands(float dt)
    {
        NamcheFight.Sounds();
        NamcheBody b = player.body;
        bool quiet = Time.unscaledTime < waitUntil, press = Fire && !quiet;
        blocking = Aim && !quiet;
        if (blocking) fistsUntil = Time.time + 1.2f;
        if (press)
        {
            if (Time.time > fistsUntil && !saluted) { saluted = true; saluteUntil = Time.time + 0.65f; }       // the first fight of the day begins with a namaste
            fistsUntil = Time.time + 4f;
            NamcheFight.Move m = !player.OnGround ? NamcheFight.Move.UdneLaat : NamcheFight.After(Time.time < comboUntil ? lastBlow : NamcheFight.Move.None);
            if (blow == NamcheFight.Move.None) { if (Time.time > saluteUntil) Throw(m); else nextBlow = m; }
            else if (b.strikeAt > 0.35f) nextBlow = player.OnGround ? NamcheFight.After(blow) : NamcheFight.Move.None;
        }
        if (blow == NamcheFight.Move.None && nextBlow != NamcheFight.Move.None && Time.time > saluteUntil) Throw(nextBlow);
        if (blow != NamcheFight.Move.None)
        {
            NamcheFight.Style s = NamcheFight.Of(blow);
            blowAt += dt / (s.time * (player.Tired ? 1.35f : 1f));
            if (!landed && blowAt >= s.land)
            {
                landed = true;
                if (NamcheFight.Land(transform, blow, 1f, dust))
                {
                    count = Time.time < countUntil ? count + 1 : 1;
                    countUntil = Time.time + 1.8f;
                    player.Freeze(0.025f + s.power * 0.014f);
                    player.Shake(0.05f + s.power * 0.05f);
                }
            }
            if (nextBlow != NamcheFight.Move.None && blowAt > s.land + 0.24f) Throw(nextBlow);
            else if (blowAt >= 1f) { blow = NamcheFight.Move.None; blowAt = 0f; }
        }
        guard = Time.time < fistsUntil && Time.time > saluteUntil ? 1f : 0f;
        b.guard = blocking ? 1f : guard * 0.92f;
        b.salute = Time.time < saluteUntil ? 1f : 0f;
        b.strike = blow;
        b.strikeAt = blowAt;
        if (Time.time > fistsUntil + 60f) saluted = false;
        if (b.guard > 0f || b.salute > 0f || blow != NamcheFight.Move.None) b.ShowAxe(false);
        else if (Time.time < fistsUntil + 0.5f) b.ShowAxe(player.riding == null);
    }

    void Throw(NamcheFight.Move m)
    {
        nextBlow = NamcheFight.Move.None;
        NamcheFight.Style s = NamcheFight.Of(m);
        if (!player.Spend(s.cost)) { blow = NamcheFight.Move.None; return; }
        blow = lastBlow = m;
        blowAt = 0f;
        landed = false;
        comboUntil = Time.time + s.time + 0.55f;
        player.Lunge(s.step);
        NamcheSounds.Play("Swing", transform.position + Vector3.up * 1.3f, 0.45f, m >= NamcheFight.Move.Laat ? 0.85f : Random.Range(1.25f, 1.45f));
        if (m >= NamcheFight.Move.Kuhino) NamcheSounds.Any("Effort", 2, transform.position + Vector3.up * 1.6f, 0.35f);
    }

    void Blade(Weapon w, bool fire, float dt)
    {
        if (slash > 0f) { slash += dt / w.wait; if (slash >= 1f) slash = 0f; }
        else if (fire) { slash = 0.001f; hitAt = Time.time + w.wait * 0.42f; NamcheSounds.Play("Swing", transform.position, 0.7f, Random.Range(0.9f, 1.1f)); }
        if (hitAt < 0f || Time.time < hitAt) return;
        hitAt = -1f;
        RaycastHit h;
        Vector3 d = transform.forward;
        if (Physics.SphereCast(transform.position + Vector3.up * 1.1f, 0.35f, d, out h, 1.2f, ~(1 << NamchePlayer.WaterLayer), QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(transform)) Land(h, d, w.push, true);   // people too, not only walls
    }

    void Shoot(Weapon w)
    {
        loaded[held]--;
        nextShot = Time.time + w.wait;
        float pitch = Random.Range(0.95f, 1.05f);
        NamcheSounds.Play(w.sound, transform.position + Vector3.up * 1.4f, 1f, pitch, 12f, 900f);
        if (Time.time > echoAt) { NamcheSounds.Echo(w.sound, transform.position, w.auto ? 0.7f : 1f, pitch); echoAt = Time.time + (w.auto ? 0.45f : 0f); }   // a burst echoes as one
        NamcheVillager.Gunshot(transform.position, w.sound == "Gun_SMG" ? 35f : 70f);
        player.Shake(w.kick * 0.22f);
        kick = w.kick;
        Transform cam = player.cam.transform;
        // starts beside the climber, not at the camera behind him
        Vector3 from = cam.position + cam.forward * Mathf.Max(0f, Vector3.Dot(transform.position + Vector3.up * 1.5f - cam.position, cam.forward) + 0.35f);
        float spread = w.spread * (Zoom > 0.6f ? 1f : 2.2f);
        bool loud = true;
        for (int i = 0; i < w.pellets; i++)
        {
            Vector3 d = cam.rotation * Quaternion.Euler(Random.insideUnitCircle * spread) * Vector3.forward;
            RaycastHit h;
            if (!Physics.Raycast(from, d, out h, 900f, ~(1 << NamchePlayer.WaterLayer), QueryTriggerInteraction.Ignore) || h.collider.transform.IsChildOf(transform)) continue;
            Land(h, d, w.push, loud);
            loud = false;
        }
        Vector3 m = models[held].transform.TransformPoint(w.muzzle);
        flash.transform.position = m;
        flash.enabled = true;
        flare.gameObject.SetActive(true);
        flare.SetPositionAndRotation(m, models[held].transform.rotation * Quaternion.Euler(0, 0, Random.value * 360f));
        flare.localScale = Vector3.one * Random.Range(0.8f, 1.2f) * (w.small ? 0.6f : w.sound == "Gun_SMG" ? 0.35f : 1f);
        CancelInvoke("Dark");
        Invoke("Dark", 0.05f);
        NamchePurse.Save();
    }

    void Dark() { flash.enabled = false; flare.gameObject.SetActive(false); }

    void Land(RaycastHit h, Vector3 d, float push, bool loud)
    {
        NamcheTarget t = h.collider.GetComponentInParent<NamcheTarget>();
        NamcheBreakable b = h.collider.GetComponentInParent<NamcheBreakable>();
        if (t != null) t.Shot(h.point);
        NamcheVillager v = h.collider.GetComponentInParent<NamcheVillager>();
        if (v != null) v.Hit(transform.position);
        if (b != null && b.breaks) b.Break(d * push * 0.6f);
        else if (h.rigidbody != null && !h.rigidbody.isKinematic) h.rigidbody.AddForceAtPosition(d * (push * 6f), h.point, ForceMode.Impulse);
        if (loud) NamcheSounds.Play("Gun_Hit", h.point, 0.7f, Random.Range(0.8f, 1.2f), 4f, 80f);
        if (dust == null) return;
        ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
        for (int i = 0; i < 5; i++)
        {
            e.position = h.point + h.normal * 0.03f;
            e.velocity = h.normal * Random.Range(0.6f, 2.2f) + Random.insideUnitSphere * 0.7f;
            e.startSize = Random.Range(0.12f, 0.35f);
            e.startLifetime = Random.Range(0.35f, 0.8f);
            dust.Emit(e, 1);
        }
    }

    void Make()
    {
        if (screen != null) return;
        screen = new GameObject("Weapons display");
        NamcheUI.Screen(screen, 12);
        Vector2 mid = new Vector2(0.5f, 0.5f), tr = new Vector2(1, 1);
        cross = NamcheUI.Group("Cross", screen.transform);
        for (int i = 0; i < 4; i++) NamcheUI.Box(cross, new Color(1, 1, 1, 0.9f), mid, Quaternion.Euler(0, 0, i * 90) * Vector2.up * 13f, i % 2 == 0 ? new Vector2(2, 10) : new Vector2(10, 2));
        NamcheUI.Box(cross, NamcheUI.Gold, mid, Vector2.zero, new Vector2(3, 3));
        ammo = NamcheUI.Label(screen.transform, "", 30, Color.white, tr, new Vector2(-44, -112), TextAnchor.MiddleRight);
        purse = NamcheUI.Label(screen.transform, "", 26, NamcheUI.Gold, tr, new Vector2(-44, -74), TextAnchor.MiddleRight);
        combo = NamcheUI.Write(screen.transform, "", NamcheUI.TitleFont, 46, Color.white, new Vector2(1, 0.5f), new Vector2(-70, 40), TextAnchor.MiddleRight, 3f);
        said = NamcheUI.Label(screen.transform, "", 28, Color.white, new Vector2(0.5f, 0), new Vector2(0, 250), TextAnchor.MiddleCenter);
    }

    void Display(bool aim)
    {
        bool gun = held >= 0 && !All[held].blade;
        if (cross.gameObject.activeSelf != gun) cross.gameObject.SetActive(gun);
        string a = held < 0 ? "" : !gun ? All[held].name : All[held].name + "   " + (reloading ? "..." : loaded[held].ToString()) + " / " + NamchePurse.Ammo[held];
        if (ammo.text != a) ammo.text = a;
        if (purseWas != NamchePurse.Money) { purseWas = NamchePurse.Money; purse.text = "Rs " + purseWas.ToString("N0", System.Globalization.CultureInfo.InvariantCulture); purseUntil = Time.time + 5f; }
        Color c = NamcheUI.Gold;
        c.a = held >= 0 ? 1f : Mathf.Clamp01(purseUntil - Time.time);
        purse.color = c;
        c = Color.white;
        c.a = Mathf.Clamp01((sayUntil - Time.time) * 2f);
        said.color = c;
        c.a = Mathf.Clamp01((countUntil - Time.time) * 1.6f);
        combo.color = c;
        if (c.a > 0f && lastBlow != NamcheFight.Move.None)
        {
            string s = NamcheFight.Of(lastBlow).name + (count > 1 ? "   x" + count : "");
            if (combo.text != s) combo.text = s;
        }
    }
}
