using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// A villager with a name, a character, a voice and a day of their own: sleeping, praying around the stupa, working the fields,
/// carrying loads, herding, meeting friends on the square, and going home when it rains. They look at the climber, greet,
/// talk when asked (E), jump aside from a fast bike, and remember how often you spoke.
/// Costs little when far away: the body is neither drawn nor animated, only the plan moves on.
[DefaultExecutionOrder(-10)]
public class NamcheVillager : MonoBehaviour
{
    public static readonly string[] Ids = { "namaste", "tea", "weather", "slow", "where", "everest", "cold", "well", "jacket", "khukuri", "food", "peace", "load", "bye" };
    static readonly string[] English =
    {
        "Hello! Welcome to Namche.", "Would you like some tea?", "The weather is good today.", "Walk slowly.", "Where are you going?", "That is Mount Everest.", "It gets very cold at night.",
        "How are you?", "This jacket is warm.", "This khukuri is a good one.", "The dal bhat is ready.", "There is peace in the monastery.", "The load is heavy!", "See you again."
    };

    public enum Role { Villager, Shopkeeper, LodgeOwner, Monk, Porter, Farmer, Shepherd, Elder, Child, Guide, Youth, Trekker, Pilot, Trader }   // new ones only at the end: scenes store the number
    public enum Act { Idle, Sleep, Home, Pray, Work, Social, Wander, Carry, Herd, Shelter, Play, Dance, Trek, Rest, Flee }

    [System.Serializable]
    public class Persona
    {
        public string name = "";
        public Role role = Role.Villager;
        [Range(0f, 1f)] public float friendly = 0.6f, talky = 0.5f, energy = 0.5f, piety = 0.5f, humour = 0.4f;
        public NamcheBabble.Voice voice = new NamcheBabble.Voice { pitch = 1f, rate = 1f, breath = 0.15f, timbre = 1f };
        public string Trait { get { return humour > 0.65f ? "funny" : friendly < 0.35f ? "grumpy" : piety > 0.72f ? "pious" : talky > 0.72f ? "chatty" : friendly > 0.75f ? "friendly" : ""; } }
    }

    public NamcheBody body;
    public Renderer[] shown = new Renderer[0];
    public int[] lines = { 0 };                              // recorded Nepali lines, for the first greeting and for people indoors
    public bool sits, keeper;                                // keeper: stands behind a counter and greets on their own
    public Vector3 pathTo;                                   // old simple walkers: a place to walk to and back
    public bool walks;
    public bool woman;                                       // speaks with the woman's recordings
    public float pace = 0.95f, range = 70f;
    public Texture2D script;                                 // the Nepali lines as a picture, because Unity's text cannot join Nepali letters

    [Header("A day of their own")]
    public bool routine;                                     // false: the old behaviour (indoor people, shopkeepers)
    public Persona me = new Persona();
    public Vector3 homeAt, workAt, prayAt, meetAt, farAt;    // door step, work place, shrine centre, meeting place, far end of a carry
    public float workRadius = 8f, prayRadius = 9f;
    public float hourShift;                                  // this person's own lateness or earliness, in hours
    public Vector3[] route = new Vector3[0];                 // trekkers: a road from the village out to a hamlet

    /// Everyone outside, for meeting each other and hearing shots without searching the scene.
    public static readonly List<NamcheVillager> All = new List<NamcheVillager>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Forget() { All.Clear(); player = null; }
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    float fleeUntil, hurry = 1f, nextCall, danceSeed;

    static NamchePlayer player;
    Vector3 home;
    float check, heading, talkUntil, greetUntil, waitUntil, speed, nextHello, voicePitch, bodyTick, nextAmbient, startle, chatAt;
    int line;
    bool near, outward = true, inside, met;
    Act act = Act.Idle, planned = (Act)(-1);
    List<Vector3> way;
    int wayAt;
    int askId;
    float kora;                                              // angle around the shrine
    float stopUntil, workPose, prayPose, shelterPose, carryPose, wavePose;
    System.Random rnd;
    AudioSource mouth;
    Collider solid;
    NamcheUse talkUse;
    Transform head;
    NamcheVillager partner;

    [SerializeField] private ResidentProfile residentProfile;
    [SerializeField] private string residentId;
    private System.Random soundRandom;
    private string memoryKey;
    private float mood, nextFoot;
    float anger, nextGrump;                                  // anger rises when bumped, hit or shot near, and fades over a few minutes
    Vector3 lastPlayer;
    public float Anger { get { return anger; } }
    bool Tough { get { return !woman && (me.role == Role.Porter || me.role == Role.Farmer || me.role == Role.Youth || me.role == Role.Villager || me.role == Role.Trader) && me.friendly < 0.6f; } }
    private int soundIndex;
    private static readonly string[] stone = { "Step_Stone_0", "Step_Stone_1", "Step_Stone_2", "Step_Stone_3" };
    private static readonly string[] snow = { "Step_Snow_0", "Step_Snow_1", "Step_Snow_2", "Step_Snow_3" };
    private static readonly string[] gravel = { "Step_Gravel_0", "Step_Gravel_1", "Step_Gravel_2", "Step_Gravel_3" };

    public string ResidentId => residentId;
    public void BindResident(string id, ResidentProfile defaults)
    {
        if (string.IsNullOrEmpty(residentId)) residentId = id;
        if (residentProfile == null) residentProfile = defaults;
    }

    public static int IdentitySeed(string key)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char c in key) hash = (hash ^ c) * 16777619;
            return (int)(hash & 0x7fffffff);
        }
    }

    private void OnDestroy() { if (body != null) body.step -= Footfall; }

    private void Footfall(float velocity)
    {
        if (!near || inside || player == null || velocity <= 0f || Time.time < nextFoot) return;
        Vector3 p = transform.position;
        if ((p - player.transform.position).sqrMagnitude > 144f) return;
        nextFoot = Time.time + .14f;
        int i = soundIndex++ & 3;
        NamcheWeather weather = NamcheWeather.Main;
        bool snowy = weather != null && weather.Snow > .35f && p.y > weather.snowLine;
        string clip = residentProfile.Boot(i);
        if (string.IsNullOrEmpty(clip) || NamcheSounds.Clip(clip) == null)
            clip = me.role == Role.Shepherd || act == Act.Trek ? gravel[i] : stone[i];
        NamcheSounds.Play(snowy ? snow[i] : clip, p, .13f, voicePitch, 1.1f, 13f);
        if (soundRandom.NextDouble() < residentProfile.ClothChance)
        {
            string cloth = residentProfile.Fabric(soundRandom.Next());
            if (!string.IsNullOrEmpty(cloth)) NamcheSounds.Play(cloth, p + Vector3.up, .08f, voicePitch, 1f, 9f);
        }
    }

    void Start()
    {
        home = transform.position;
        heading = transform.eulerAngles.y;
        memoryKey = string.IsNullOrEmpty(residentId) ? name + "/" + me.voice.seed + "/" +
            Mathf.RoundToInt(home.x * 10) + "/" + Mathf.RoundToInt(home.z * 10) : residentId;
        int seed = IdentitySeed(memoryKey);
        rnd = new System.Random(seed);
        soundRandom = new System.Random(seed ^ 0x2dc99);
        voicePitch = .94f + .12f * (float)soundRandom.NextDouble();
        waitUntil = Time.time + 8f * (float)rnd.NextDouble();
        body.sit = sits ? 1f : 0f;
        if (string.IsNullOrEmpty(me.name)) me.name = "";
        if (me.voice.pitch <= 0f) me.voice = new NamcheBabble.Voice { pitch = woman ? 1.6f : 1f, rate = 1f, breath = 0.15f, timbre = woman ? 1.15f : 1f, seed = seed };
        if (residentProfile != null)
        {
            pace *= residentProfile.Speed * (.94f + .12f * (float)rnd.NextDouble());
            hourShift += residentProfile.Flex * (2f * (float)rnd.NextDouble() - 1f);
            me.voice.rate = Mathf.Clamp(me.voice.rate * residentProfile.Rate * voicePitch, .65f, 1.55f);
            me.voice.seed = seed;
            body.SetGait(residentProfile.Stride * (.96f + .08f * (float)rnd.NextDouble()), 60f * (float)rnd.NextDouble());
            soundIndex = seed & 3;
            body.step += Footfall;
        }
        solid = GetComponent<Collider>();
        talkUse = GetComponentInChildren<NamcheUse>(true);
        head = FindDeep(transform, "Head");
        mouth = gameObject.AddComponent<AudioSource>();
        mouth.playOnAwake = false;
        mouth.spatialBlend = 1f;
        mouth.minDistance = 2.5f;
        mouth.maxDistance = 28f;
        mouth.rolloffMode = AudioRolloffMode.Linear;
        mouth.dopplerLevel = 0f;
        near = true;
        Near(false);
    }

    static Transform FindDeep(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { Transform f = FindDeep(c, n); if (f != null) return f; }
        return null;
    }

    void Near(bool on)
    {
        on &= !inside;
        if (near == on) return;
        near = on;
        RaycastHit h;
        if (on && routine && Physics.Raycast(transform.position + Vector3.up * 40f, Vector3.down, out h, 90f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore))
            transform.position = h.point;                                       // walked out of sight on a rough guess of the ground: put the feet back on it
        body.enabled = on;
        foreach (Renderer r in shown) if (r != null) r.enabled = on;
    }

    void Hide(bool now)
    {
        if (inside == now) return;
        inside = now;
        if (solid != null) solid.enabled = !now;
        if (talkUse != null) talkUse.gameObject.SetActive(!now);
        if (now) Near(false);
    }

    public bool Talking { get { return Time.time < talkUntil; } }
    public bool Indoors { get { return inside; } }
    public Act Doing { get { return act; } }
    string Who => memoryKey;

    /// E was pressed next to them.
    public void Talk()
    {
        if (Talking) return;
        if (!routine) { Say(lines[line % lines.Length]); line++; return; }
        int n = NamcheTown.Talked(Who);
        NamcheTown.TalkedTo(Who);
        if (n == 0 && me.role != Role.Child && me.friendly > 0.3f) { Say(0); return; }            // a real namaste the first time
        Speak(Choose(n), true, 1f);
    }

    /// What to say now: the hour, the weather, what they are doing, who they are, and how often you came by.
    string Choose(int n)
    {
        NamcheTown town = NamcheTown.Main;
        if (town == null) return English[2];
        if (residentProfile != null && (act == Act.Work || act == Act.Carry || act == Act.Herd || act == Act.Shelter) && rnd.NextDouble() < .35)
        {
            string custom = residentProfile.Line(act == Act.Shelter, n);
            if (!string.IsNullOrWhiteSpace(custom)) return custom;
        }
        string role = me.role.ToString(), trait = me.Trait;
        List<string> ctx = new List<string>();
        if (n >= 4 && rnd.NextDouble() < 0.5) ctx.Add("again");
        if (n <= 1) ctx.Add(GreetCtx());
        NamcheWeather w = NamcheWeather.Main;
        if (w != null && (w.now != NamcheWeather.Kind.Clear || rnd.NextDouble() < 0.35)) ctx.Add("weather_" + w.now.ToString().ToLowerInvariant());
        string doing = act == Act.Work ? "act_work" : act == Act.Pray ? "act_pray" : act == Act.Carry ? "act_carry" : act == Act.Herd ? "act_herd" : act == Act.Social ? "act_social" : act == Act.Wander ? "act_wander" : act == Act.Shelter ? "act_shelter" : act == Act.Home || act == Act.Sleep ? "act_home" : act == Act.Play ? "act_play" : act == Act.Dance ? "act_dance" : act == Act.Trek ? "act_trek" : act == Act.Rest ? "act_rest" : act == Act.Flee ? "gunfire" : null;
        if (doing != null) ctx.Add(doing);
        ctx.Add("lore");
        if (trait == "funny") ctx.Add("joke");
        if (me.friendly < 0.3f && n == 0) ctx.Insert(0, "shy");
        if (player != null && player.transform.position.y > 650f) ctx.Add("altitude");
        if (rnd.NextDouble() < 0.3) ctx.Add("direction");
        if (n >= 3 && rnd.NextDouble() < 0.25) ctx.Add("farewell");
        for (int tries = 0; tries < 6; tries++)
        {
            string c = ctx[tries == 0 && ctx[0] == "shy" ? 0 : rnd.Next(ctx.Count)];
            if (c == "direction")
            {
                string place, dist, dir;
                if (!town.Direction(transform.position, rnd, out place, out dist, out dir)) continue;
                string t = town.Pick("direction", role, trait, rnd);
                if (t != null) return t.Replace("{place}", place).Replace("{dist}", dist).Replace("{dir}", dir);
                continue;
            }
            string s = town.Pick(c, role, trait, rnd);
            if (s != null) return s;
        }
        return town.Pick("lore", role, "", rnd) ?? English[2];
    }

    static string GreetCtx()
    {
        float h = NamcheSky.Hour;
        return h < 5f || h >= 21f ? "greet_night" : h < 11f ? "greet_morning" : h < 17.5f ? "greet_day" : "greet_evening";
    }

    void Say(int id)
    {
        string sound = "Voice_" + Ids[id] + (woman ? "_f" : "");
        AudioClip voice = NamcheSounds.Clip(sound);
        float last = voice != null ? Mathf.Max(2.6f, voice.length + 0.8f) : 3.4f;
        talkUntil = Time.time + last;
        if (id == 0 || id == 13) greetUntil = Time.time + 2f;
        if (voice != null) NamcheSounds.Play(sound, transform.position + Vector3.up * 1.6f, 1f, voicePitch, 3f, 30f);
        Subtitle(script, id, English[id], last);
    }

    /// Says a line in their own made-up voice. Asked: the subtitle at the bottom of the screen; overheard: floating above them.
    void Grumble(string ctx)
    {
        nextGrump = Time.time + 4f + (float)rnd.NextDouble() * 3f;
        if (NamcheTown.Main == null || Talking) return;
        NamcheBabble.Voice keep = me.voice;                   // a sharper, faster voice while angry
        me.voice.pitch *= 1.07f;
        me.voice.rate *= 1.2f;
        Speak(NamcheTown.Main.Pick(ctx, me.role.ToString(), me.Trait, rnd), false, 1.4f);
        me.voice = keep;
        wavePose = 1f;
    }

    void Speak(string text, bool asked, float volume)
    {
        if (string.IsNullOrEmpty(text)) return;
        AudioClip c = NamcheBabble.Speak(text, me.voice);
        float last = Mathf.Max(2.2f, c.length + 1.2f, text.Length * 0.055f);
        talkUntil = Time.time + Mathf.Min(last, c.length + 0.4f);
        mouth.pitch = 1f;
        mouth.PlayOneShot(c, volume);
        if (asked) Subtitle(null, 0, (string.IsNullOrEmpty(me.name) ? "" : me.name + ":  ") + text, last);
        else NamcheTown.Overheard(head != null ? head : transform, text, last);
    }

    // ------------------------------------------------------------------ the day
    struct Block { public float at; public Act act; public Block(float h, Act a) { at = h; act = a; } }
    static readonly Dictionary<Role, Block[]> Days = new Dictionary<Role, Block[]>
    {
        { Role.Farmer,   new[] { new Block(0f, Act.Sleep), new Block(5.5f, Act.Pray), new Block(6.5f, Act.Home), new Block(7.5f, Act.Work), new Block(12f, Act.Home), new Block(13f, Act.Work), new Block(17.5f, Act.Social), new Block(19f, Act.Home), new Block(21f, Act.Sleep) } },
        { Role.Monk,     new[] { new Block(0f, Act.Sleep), new Block(4.5f, Act.Pray), new Block(7f, Act.Home), new Block(8f, Act.Pray), new Block(11f, Act.Wander), new Block(12f, Act.Home), new Block(13.5f, Act.Pray), new Block(17f, Act.Social), new Block(18.5f, Act.Pray), new Block(20f, Act.Sleep) } },
        { Role.Porter,   new[] { new Block(0f, Act.Sleep), new Block(5f, Act.Home), new Block(6f, Act.Carry), new Block(11.5f, Act.Social), new Block(12.5f, Act.Carry), new Block(17f, Act.Social), new Block(19f, Act.Home), new Block(21f, Act.Sleep) } },
        { Role.Shepherd, new[] { new Block(0f, Act.Sleep), new Block(5.5f, Act.Herd), new Block(11f, Act.Work), new Block(12f, Act.Herd), new Block(17.5f, Act.Home), new Block(20f, Act.Sleep) } },
        { Role.Elder,    new[] { new Block(0f, Act.Sleep), new Block(6f, Act.Pray), new Block(9f, Act.Social), new Block(12f, Act.Home), new Block(14f, Act.Pray), new Block(16f, Act.Social), new Block(18.5f, Act.Home), new Block(20.5f, Act.Sleep) } },
        { Role.Child,    new[] { new Block(0f, Act.Sleep), new Block(7f, Act.Home), new Block(8f, Act.Wander), new Block(12f, Act.Home), new Block(13f, Act.Wander), new Block(18f, Act.Home), new Block(20f, Act.Sleep) } },
        { Role.Guide,    new[] { new Block(0f, Act.Sleep), new Block(6f, Act.Social), new Block(7f, Act.Wander), new Block(12f, Act.Social), new Block(13f, Act.Wander), new Block(17f, Act.Social), new Block(20f, Act.Home), new Block(22f, Act.Sleep) } },
        { Role.Youth,    new[] { new Block(0f, Act.Sleep), new Block(7.5f, Act.Home), new Block(9f, Act.Wander), new Block(12f, Act.Home), new Block(13f, Act.Social), new Block(16f, Act.Wander), new Block(17.5f, Act.Dance), new Block(20.5f, Act.Social), new Block(22.5f, Act.Home), new Block(23.5f, Act.Sleep) } },
        { Role.Trekker,  new[] { new Block(0f, Act.Sleep), new Block(6f, Act.Home), new Block(7f, Act.Trek), new Block(12f, Act.Rest), new Block(13f, Act.Trek), new Block(17f, Act.Social), new Block(19.5f, Act.Home), new Block(21f, Act.Sleep) } },
        { Role.Pilot,    new[] { new Block(0f, Act.Sleep), new Block(6f, Act.Work), new Block(11f, Act.Social), new Block(12f, Act.Work), new Block(16f, Act.Social), new Block(18f, Act.Home), new Block(21f, Act.Sleep) } },
        { Role.Trader,   new[] { new Block(0f, Act.Sleep), new Block(6.5f, Act.Home), new Block(7.5f, Act.Work), new Block(12f, Act.Home), new Block(13f, Act.Work), new Block(18f, Act.Social), new Block(20f, Act.Home), new Block(21.5f, Act.Sleep) } },
        { Role.Villager, new[] { new Block(0f, Act.Sleep), new Block(6f, Act.Pray), new Block(7f, Act.Home), new Block(8f, Act.Work), new Block(12f, Act.Home), new Block(13f, Act.Wander), new Block(15f, Act.Work), new Block(17.5f, Act.Social), new Block(19.5f, Act.Home), new Block(21.5f, Act.Sleep) } },
    };

    Act Planned()
    {
        Block[] day;
        if (!Days.TryGetValue(me.role, out day)) day = Days[Role.Villager];
        float h = Mathf.Repeat(NamcheSky.Hour - hourShift, 24f);
        Act a = day[0].act;
        foreach (Block b in day) if (h >= b.at) a = b.act;
        if (residentProfile != null) a = residentProfile.At(h, a);
        if (a == Act.Pray && me.piety < 0.3f) a = Act.Wander;                      // not everyone goes round the stupa every morning
        if (a == Act.Wander && me.role == Role.Child) a = Act.Play;                // children run about and chase each other
        if (a == Act.Trek && route.Length < 2) a = Act.Wander;
        NamcheWeather w = NamcheWeather.Main;
        bool foul = w != null && w.Fall > 0.35f;
        if (foul && a != Act.Sleep && a != Act.Home && me.role != Role.Porter && me.role != Role.Shepherd && me.role != Role.Trekker) a = Act.Shelter;
        if (foul && a == Act.Dance) a = Act.Shelter;
        return a;
    }

    void Plan()
    {
        Act want = Planned();
        if (want == planned) return;
        planned = act = want;
        way = null;
        stopUntil = 0f;
        partner = null;
        Hide(false);
        switch (act)
        {
            case Act.Sleep: case Act.Home: case Act.Shelter: GoTo(homeAt); break;
            case Act.Pray: kora = Mathf.Atan2(transform.position.z - prayAt.z, transform.position.x - prayAt.x); GoTo(KoraPoint(kora)); break;
            case Act.Work: GoTo(Around(workAt, workRadius)); break;
            case Act.Social: GoTo(Around(meetAt, 5f)); break;
            case Act.Wander: GoTo(Around(me.role == Role.Child || me.role == Role.Guide ? meetAt : homeAt, me.role == Role.Guide ? 120f : 45f)); break;
            case Act.Carry: outward = Vector3.Distance(transform.position, farAt) > Vector3.Distance(transform.position, workAt); GoTo(outward ? farAt : workAt); break;
            case Act.Herd: GoTo(Around(farAt, 55f)); break;
            case Act.Play: GoTo(Around(meetAt, 22f)); break;
            case Act.Dance: danceSeed = (float)rnd.NextDouble() * 10f; GoTo(Around(meetAt, 4f)); break;
            case Act.Rest: GoTo(Around(workAt, 3f)); break;
            case Act.Trek: Trek(); break;
        }
    }

    /// Out along the road and back again, from wherever they are on it.
    void Trek()
    {
        int near = 0;
        for (int i = 1; i < route.Length; i++) if ((route[i] - transform.position).sqrMagnitude < (route[near] - transform.position).sqrMagnitude) near = i;
        outward = near < route.Length - 1 && (outward || near == 0);
        way = new List<Vector3>();
        if (outward) for (int i = near; i < route.Length; i++) way.Add(route[i]);
        else for (int i = near; i >= 0; i--) way.Add(route[i]);
        wayAt = 0;
    }

    /// A shot rang out nearby: run home and keep inside for a while.
    public static void Gunshot(Vector3 at, float range)
    {
        foreach (NamcheVillager v in All)
        {
            if (v.inside || (v.transform.position - at).sqrMagnitude > range * range) continue;
            v.Scare(at, false);
        }
    }

    // ------------------------------------------------------------------ fists
    float toughness = 3.4f, downAt = -1f, stillFor, nextSwing, swingAt;
    NamcheFight.Move swing;
    bool swung;
    Vector3 shove;
    public bool Fallen { get { return downAt >= 0f; } }

    /// A fist, an elbow or a foot. Children are never hit. False when the blow does not count.
    public bool Struck(Transform by, Vector3 d, float power, bool heavy)
    {
        if (Fallen || inside || me.role == Role.Child || rnd == null) return false;
        d.y = 0f;
        d.Normalize();
        shove = d * (1.1f + power * 0.9f);
        body.stagger = 1f;
        swing = NamcheFight.Move.None;
        toughness -= power * (Tough ? 0.62f : 1f);
        anger += 0.5f;
        if (keeper || sits) { startle = 1f; Scare(by.position, true); return true; }
        if (toughness <= 0f || heavy && power > 2.8f) { KnockDown(d * (1.5f + power * 0.75f) + Vector3.up * (0.5f + power * 0.30f), Vector3.Cross(Vector3.up, d) * (1.2f + power * 0.5f)); return true; }
        if (!Tough) Scare(by.position, true);
        else { anger = Mathf.Max(anger, 1.15f); stopUntil = 0f; nextSwing = Mathf.Max(nextSwing, Time.time + 0.55f); if (NamcheTown.Main != null && !Talking) Speak(NamcheTown.Main.Pick("hurt", me.role.ToString(), me.Trait, rnd), false, 1.2f); }
        return true;
    }

    void KnockDown(Vector3 v, Vector3 spin)
    {
        NamcheRagdoll r = body.Limp();
        if (r == null) return;
        downAt = Time.time;
        stillFor = 0f;
        toughness = 3.4f;
        partner = null;
        if (solid != null) { r.Ignore(new[] { solid }); solid.enabled = false; }
        if (talkUse != null) talkUse.gameObject.SetActive(false);
        body.guard = 0f;
        body.strike = NamcheFight.Move.None;
        r.Go(v, spin);
        NamcheSounds.Play("Land", transform.position, 0.7f, 0.9f, 3f);
        if (NamcheTown.Main != null) Speak(NamcheTown.Main.Pick("hurt", me.role.ToString(), me.Trait, rnd), false, 1.2f);
    }

    /// Lies there, then gets up where the body came to rest, and has had enough.
    void Lie()
    {
        NamcheRagdoll r = body.ragdoll;
        stillFor = r.Speed < 0.5f ? stillFor + Time.deltaTime : 0f;
        float t = Time.time - downAt;
        if (t < 2.2f || (stillFor < 0.8f && t < 7f)) return;
        Vector3 p = r.Hips.position;
        RaycastHit h;
        if (Physics.Raycast(p + Vector3.up * 0.8f, Vector3.down, out h, 6f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)) p = h.point;
        body.BlendFromHere();
        r.Stop();
        transform.position = p;
        downAt = -1f;
        speed = 0f;
        shove = Vector3.zero;
        if (solid != null) solid.enabled = true;
        if (talkUse != null) talkUse.gameObject.SetActive(true);
        anger = Tough ? 0.8f : 0.5f;
        Scare(player.transform.position, true);
    }

    /// Blow for blow with the climber.
    bool FightBack(float dt, float dist, float toward)
    {
        bool wants = Tough && anger > 1f && !player.Down && dist < 9f && act != Act.Flee;
        body.guard = Mathf.MoveTowards(body.guard, wants && dist < 3.2f ? 0.9f : 0f, dt * 4f);
        if (swing != NamcheFight.Move.None)
        {
            NamcheFight.Style s = NamcheFight.Of(swing);
            swingAt += dt / (s.time * 1.25f);                                    // a little slower than the climber, so there is time to block
            if (!swung && swingAt >= s.land) { swung = true; NamcheFight.Land(transform, swing, 0.75f, null); }
            if (swingAt >= 1f) { swing = NamcheFight.Move.None; swingAt = 0f; }
        }
        else if (wants && dist < 1.25f && Time.time > nextSwing && body.stagger <= 0f && Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, toward)) < 30f)
        {
            swing = (NamcheFight.Move)(1 + rnd.Next(rnd.NextDouble() < 0.2 ? 4 : 2));
            swingAt = 0f;
            swung = false;
            nextSwing = Time.time + 1.1f + (float)rnd.NextDouble() * 1.4f;
            NamcheFight.Sounds();
            NamcheSounds.Play("Swing", transform.position + Vector3.up * 1.3f, 0.4f, 1.2f);
        }
        body.strike = swing;
        body.strikeAt = swingAt;
        return wants;
    }

    /// Hit by a shot or a blade: a cry and away.
    public void Hit(Vector3 from) { Scare(from, true); }

    void Scare(Vector3 from, bool hit)
    {
        if (rnd == null) return;
        startle = 1f;
        bool brave = me.role == Role.Monk || (me.role == Role.Elder && me.friendly < 0.4f);
        if (NamcheTown.Main != null && !Talking && (hit || rnd.NextDouble() < 0.5))
            Speak(NamcheTown.Main.Pick(hit ? "hurt" : brave ? "gunfire_scold" : "gunfire", me.role.ToString(), me.Trait, rnd), false, 1.3f);
        anger += hit ? 1.2f : brave ? 0.5f : Tough ? 0.4f : 0.1f;
        if (!routine) return;
        if (brave && !hit) { stopUntil = Time.time + 2f; return; }
        if (Tough && anger > 0.9f && anger < 2.4f && (hit || rnd.NextDouble() < 0.5)) { stopUntil = 0f; return; }   // stands up to the climber instead of running
        act = Act.Flee;
        planned = (Act)(-1);
        fleeUntil = Time.time + 40f + (float)rnd.NextDouble() * 40f;
        hurry = 2.3f;
        stopUntil = 0f;
        partner = null;
        Vector3 away = transform.position - from;
        away.y = 0f;
        if ((homeAt - from).sqrMagnitude > 25f * 25f || Vector3.Dot(homeAt - transform.position, away) > 0f) GoTo(homeAt);
        else { way = new List<Vector3> { transform.position + away.normalized * 30f }; wayAt = 0; }
    }

    Vector3 KoraPoint(float a) { return prayAt + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * prayRadius; }

    Vector3 Around(Vector3 c, float r)
    {
        NamcheTown town = NamcheTown.Main;
        Vector3 at;
        if (town != null && town.Inside(c) && town.Somewhere(c, r, rnd, out at)) return at;
        float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rnd.NextDouble()) * r;
        return c + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
    }

    void GoTo(Vector3 to)
    {
        way = null;
        wayAt = 0;
        int id = ++askId;
        NamcheTown town = NamcheTown.Main;
        if (town != null && town.Inside(transform.position) && town.Inside(to))
            town.Ask(transform.position, to, w => { if (id != askId) return; way = w ?? new List<Vector3> { to }; wayAt = 0; });     // an older answer is thrown away
        else way = new List<Vector3> { to };
    }

    /// Where they are in their plan, and what to do on arrival.
    void Arrived()
    {
        switch (act)
        {
            case Act.Sleep: case Act.Home: case Act.Shelter: Hide(true); break;
            case Act.Pray:
                kora -= 0.35f;                                                  // clockwise: the shrine stays on the right
                if (rnd.NextDouble() < 0.12) stopUntil = Time.time + 6f;       // a bow, a word with someone
                way = new List<Vector3> { KoraPoint(kora) };
                wayAt = 0;
                break;
            case Act.Work: stopUntil = Time.time + 6f + (float)rnd.NextDouble() * 14f; GoTo(Around(workAt, workRadius)); break;
            case Act.Social: stopUntil = Time.time + 9999f; break;
            case Act.Wander: stopUntil = Time.time + 3f + (float)rnd.NextDouble() * 8f; GoTo(Around(me.role == Role.Child || me.role == Role.Guide ? meetAt : homeAt, me.role == Role.Guide ? 120f : 45f)); break;
            case Act.Carry: outward = !outward; stopUntil = Time.time + 20f + (float)rnd.NextDouble() * 20f; GoTo(outward ? farAt : workAt); break;
            case Act.Herd: stopUntil = Time.time + 8f + (float)rnd.NextDouble() * 20f; GoTo(Around(farAt, 55f)); break;
            case Act.Play:                                                      // tag: run after another child nearby, or off somewhere new
                NamcheVillager other = null;
                foreach (NamcheVillager v in All) if (v != this && v.me.role == Role.Child && v.act == Act.Play && !v.inside && (v.transform.position - transform.position).sqrMagnitude < 30f * 30f) { other = v; break; }
                if (other != null && rnd.NextDouble() < 0.6) { way = new List<Vector3> { other.transform.position }; wayAt = 0; if (rnd.NextDouble() < 0.3 && NamcheTown.Main != null) Speak(NamcheTown.Main.Pick("play", me.role.ToString(), me.Trait, rnd), false, 0.8f); }
                else { stopUntil = Time.time + (float)rnd.NextDouble() * 3f; GoTo(Around(meetAt, 22f)); }
                break;
            case Act.Dance: case Act.Rest: stopUntil = Time.time + 9999f; break;
            case Act.Trek:                                                      // a stop for the view and a photo, then on or back
                stopUntil = Time.time + 8f + (float)rnd.NextDouble() * 20f;
                if (NamcheTown.Main != null && rnd.NextDouble() < 0.25) Speak(NamcheTown.Main.Pick("trek", me.role.ToString(), me.Trait, rnd), false, 0.7f);
                outward = !outward;
                Trek();
                break;
            case Act.Flee: Hide(true); break;
            default: stopUntil = Time.time + 5f; break;
        }
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;
        if (player == null) { player = FindAnyObjectByType<NamchePlayer>(); if (player == null) return; }
        if (Fallen) { Lie(); return; }
        if (Time.time > check)
        {
            check = Time.time + 0.25f + Random.value * 0.1f;
            Vector3 eye = player.cam != null ? player.cam.transform.position : player.transform.position;
            float far = (eye - transform.position).sqrMagnitude, limit = near ? range * 1.1f : range;
            Near(far < limit * limit);
            if (residentProfile != null)
            {
                var weather = NamcheWeather.Main;
                float target = (me.energy - .5f) * .5f + (act == Act.Social ? .3f : 0f)
                    - (weather == null ? 0f : weather.Fall * .55f) - startle;
                mood = Mathf.MoveTowards(mood, Mathf.Clamp(target, -1f, 1f), .08f);
            }
            if (routine && Time.time > fleeUntil) { if (act == Act.Flee) { hurry = 1f; planned = (Act)(-1); } Plan(); }
        }
        if (!near)
        {
            if (!routine || inside) return;
            bodyTick += Time.deltaTime;                                     // out of sight the plan still moves on, a few times a second
            if (bodyTick < 0.25f) return;
            Walk(bodyTick, false);
            bodyTick = 0f;
            return;
        }
        if (routine) Live(Time.deltaTime);
        else Old(Time.deltaTime);
    }

    // the first version's simple behaviour, still used by people indoors and at counters
    void Old(float dt)
    {
        Vector3 d = player.transform.position - transform.position;
        float dist = new Vector2(d.x, d.z).magnitude, want = heading, go = 0f;
        bool close = dist < 2.6f && Mathf.Abs(d.y) < 2f && player.riding == null;
        if (keeper && dist < 4f && Mathf.Abs(d.y) < 2f && Time.time > nextHello) { nextHello = Time.time + 60f; line = 0; Talk(); }
        if (Talking || close || keeper && dist < 4f) want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        else if (walks && Time.time > waitUntil)
        {
            Vector3 to = (outward ? pathTo : home) - transform.position;
            to.y = 0f;
            if (to.magnitude < 0.3f) { outward = !outward; waitUntil = Time.time + Random.Range(4f, 11f); heading = transform.eulerAngles.y; }
            else { want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; go = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, want)) < 50f ? pace : 0f; }
        }
        Face(want, dt, sits || keeper);
        Move(go, dt);
        Pose(dt);
    }

    void Live(float dt)
    {
        Vector3 d = player.transform.position - transform.position;
        float dist = new Vector2(d.x, d.z).magnitude;
        bool flat = Mathf.Abs(d.y) < 2.5f;
        float toward = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        // a fast vehicle coming at them: jump aside and shout
        NamcheRide ride = player.riding;
        if (ride != null && flat && dist < 9f && Mathf.Abs(ride.Speed) > 7f && startle <= 0f)
        {
            Rigidbody rb = ride.GetComponent<Rigidbody>();
            Vector3 v = rb != null ? rb.linearVelocity : Vector3.zero;
            if (Vector3.Dot(v, -d) > v.magnitude * 0.6f)
            {
                startle = 1f;
                Vector3 side = Vector3.Cross(Vector3.up, v.normalized) * (Vector3.Dot(Vector3.Cross(Vector3.up, v), -d) > 0f ? 1f : -1f);
                way = new List<Vector3> { transform.position + side * 2.2f };
                wayAt = 0;
                stopUntil = 0f;
                if (NamcheTown.Main != null) Speak(NamcheTown.Main.Pick("bike_warn", me.role.ToString(), me.Trait, rnd), false, 1.2f);
            }
        }
        if (ride != null && NamcheInput.Horn && dist < 18f && !Talking && NamcheTown.Main != null && rnd.NextDouble() < 0.5) Speak(NamcheTown.Main.Pick("horn", me.role.ToString(), me.Trait, rnd), false, 1f);
        startle = Mathf.MoveTowards(startle, 0f, dt * 1.4f);

        // anger: shoved by a running climber, hit or shot near. Most glare and scold; the tough ones walk up and shout.
        Vector3 pp = player.transform.position;
        float pv = dt > 0f ? (pp - lastPlayer).magnitude / dt : 0f;
        lastPlayer = pp;
        anger = Mathf.MoveTowards(anger, 0f, dt * 0.02f);
        if (ride == null && flat && dist < 1.1f && pv > 4.2f && pv < 30f && Time.time > nextGrump) { anger += 0.35f; Grumble("bumped"); }
        if (shove.sqrMagnitude > 0.01f)                                         // rocked back by a blow, sliding to a stop
        {
            Vector3 back = transform.position + shove * dt;
            RaycastHit g;
            if (!Physics.Raycast(transform.position + Vector3.up * 0.9f, shove.normalized, 0.45f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)
                && Physics.Raycast(back + Vector3.up * 0.9f, Vector3.down, out g, 2f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)) transform.position = g.point;
            shove = Vector3.MoveTowards(shove, Vector3.zero, dt * 7f);
        }
        bool fighting = flat && ride == null && FightBack(dt, dist, toward);
        if (!fighting) { body.guard = Mathf.MoveTowards(body.guard, 0f, dt * 3f); body.strike = NamcheFight.Move.None; }
        if (anger > 0.45f && act != Act.Flee && flat && dist < 14f && ride == null)
        {
            Face(toward, dt, false);
            Move(Tough && anger > 1f && dist > (fighting ? 1.05f : 1.7f) ? pace * (fighting ? 1.7f : 1.25f) : 0f, dt);
            if (Time.time > nextGrump) Grumble(anger > 1f ? "angry_shout" : "angry");
            Pose(dt);
            return;
        }

        // greet the climber passing by, once in a while, if they are the friendly kind
        bool close = dist < 2.8f && flat && ride == null;
        if (anger < 0.3f && !Talking && ride == null && flat && dist < 6f && Time.time > nextAmbient && NamcheTown.Main != null && Time.time - NamcheTown.Main.lastAmbient > NamcheTown.Main.ambientGap)
        {
            nextAmbient = Time.time + 90f + (float)rnd.NextDouble() * 60f;
            if (rnd.NextDouble() < me.friendly * (.8f + mood * .2f))
            {
                NamcheTown.Main.lastAmbient = Time.time;
                if (!met && me.friendly > 0.5f) greetUntil = Time.time + 1.6f;
                else wavePose = 1f;
                met = true;
                Speak(NamcheTown.Main.Pick(GreetCtx(), me.role.ToString(), me.Trait, rnd), false, 0.9f);
            }
        }

        // two people meeting on the square talk with each other
        if (act == Act.Social && dist < 22f && Time.time > chatAt && !Talking) Chat();

        // traders call out to the climber walking past their stall
        if (me.role == Role.Trader && act == Act.Work && dist < 14f && flat && Time.time > nextCall && !Talking && NamcheTown.Main != null)
        {
            nextCall = Time.time + 25f + (float)rnd.NextDouble() * 20f;
            Speak(NamcheTown.Main.Pick("trader_call", me.role.ToString(), me.Trait, rnd), false, 1.1f);
        }

        float want = transform.eulerAngles.y;
        float go = 0f;
        bool busy = Talking || close;
        if (busy && act != Act.Carry) want = toward;
        else if (partner != null && act == Act.Social) want = Mathf.Atan2(partner.transform.position.x - transform.position.x, partner.transform.position.z - transform.position.z) * Mathf.Rad2Deg;
        if (!busy || act == Act.Carry)
        {
            float w2;
            go = Walk(dt, true, out w2);
            if (go > 0f) want = w2;
        }
        bool dancing = act == Act.Dance && go == 0f && !busy;
        if (dancing) want += Mathf.Sin(Time.time * 1.7f + danceSeed) * 35f;        // turning to the beat
        Face(want, dt, false);
        body.look = Mathf.Lerp(body.look, Mathf.Clamp(Mathf.DeltaAngle(transform.eulerAngles.y, dist < 10f && (busy || dist < 5f) ? toward : want), -55f, 55f), 1f - Mathf.Exp(-5f * dt));
        Move(go, dt);
        if (dancing) wavePose = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.2f + danceSeed);   // arms up and down with the music

        // what the body does
        bool working = act == Act.Work && go == 0f && (me.role == Role.Farmer || me.role == Role.Villager);
        workPose = Mathf.MoveTowards(workPose, working ? 1f : 0f, dt * 1.5f);
        prayPose = Mathf.MoveTowards(prayPose, act == Act.Pray && !busy ? 1f : 0f, dt * 2f);
        NamcheWeather wx = NamcheWeather.Main;
        shelterPose = Mathf.MoveTowards(shelterPose, wx != null && wx.Fall > 0.3f && !busy ? 1f : 0f, dt * 2f);
        carryPose = Mathf.MoveTowards(carryPose, act == Act.Carry ? 1f : 0f, dt * 2f);
        wavePose = Mathf.MoveTowards(wavePose, 0f, dt * 0.6f);
        body.work = workPose;
        body.pray = prayPose;
        body.shelter = shelterPose;
        body.carry = carryPose;
        body.wave = Mathf.Clamp01(wavePose * 2f);
        body.startle = startle;
        Pose(dt);
    }

    void Chat()
    {
        chatAt = Time.time + 5f + (float)rnd.NextDouble() * 6f;
        if (partner == null)
            foreach (NamcheVillager v in All)
                if (v != this && v.routine && v.act == Act.Social && !v.inside && v.partner == null && (v.transform.position - transform.position).sqrMagnitude < 4.5f * 4.5f) { partner = v; v.partner = this; break; }
        if (partner == null || partner.Talking || NamcheTown.Main == null || rnd.NextDouble() > 0.6f + me.talky * 0.4f) return;
        string a, b;
        if (!NamcheTown.Main.Chat(me.role.ToString(), rnd, out a, out b)) return;
        Speak(a, false, 0.55f);
        partner.ReplyLater(b, talkUntil - Time.time + 0.4f);
        partner.chatAt = Time.time + 8f;
    }

    public void ReplyLater(string text, float after) { StartCoroutine(Reply(text, after)); }
    System.Collections.IEnumerator Reply(string text, float after) { yield return new WaitForSeconds(after); if (!inside && near) Speak(text, false, 0.55f); }

    /// Follows the path; returns the speed and the heading to walk at.
    float Walk(float dt, bool shown, out float heading)
    {
        heading = transform.eulerAngles.y;
        if (inside || way == null || wayAt >= way.Count || Time.time < stopUntil) return 0f;
        Vector3 to = way[wayAt] - transform.position;
        to.y = 0f;
        float pace = Pace();
        if (to.magnitude < 0.45f + pace * dt)
        {
            wayAt++;
            if (wayAt >= way.Count) Arrived();
            return 0f;
        }
        heading = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        // step around other people and the climber
        if (shown)
        {
            Vector3 push = Vector3.zero;
            if (player != null) { Vector3 o = transform.position - player.transform.position; o.y = 0f; if (o.sqrMagnitude < 1.2f) push += o.normalized; }
            if (push != Vector3.zero) heading = Mathf.Atan2(to.normalized.x + push.x * 0.8f, to.normalized.z + push.z * 0.8f) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, heading)) < 60f ? pace : 0f;
        }
        return pace;
    }

    void Walk(float dt, bool shown) { float h; float v = Walk(dt, shown, out h); if (v <= 0f) return; transform.rotation = Quaternion.Euler(0f, h, 0f); Move(v, dt, true); }

    float Pace()
    {
        float p = pace * Mathf.Lerp(0.85f, 1.2f, me.energy);
        if (me.role == Role.Child && act == Act.Wander) p *= 1.9f;
        if (me.role == Role.Youth) p *= 1.08f;
        if (me.role == Role.Elder) p *= 0.75f;
        if (act == Act.Carry) p *= 0.8f;
        if (act == Act.Play) p *= 1.6f;
        p *= hurry * (1f + .08f * mood);
        if (act == Act.Shelter || startle > 0.5f) p *= 1.7f;
        return p;
    }

    void Face(float want, float dt, bool headOnly)
    {
        float off = Mathf.DeltaAngle(transform.eulerAngles.y, want);
        if (headOnly) { body.look = Mathf.Lerp(body.look, Mathf.Clamp(off, -65f, 65f), 1f - Mathf.Exp(-4f * dt)); return; }
        transform.rotation = Quaternion.Euler(0f, Mathf.MoveTowardsAngle(transform.eulerAngles.y, want, 150f * dt), 0f);
        if (!routine) body.look = Mathf.Lerp(body.look, Mathf.Clamp(off, -50f, 50f), 1f - Mathf.Exp(-5f * dt));
    }

    void Move(float go, float dt, bool far = false)
    {
        speed = far ? go : Mathf.MoveTowards(speed, go, dt * 2f);
        if (speed <= 0.01f) return;
        Vector3 p = transform.position + transform.forward * (speed * dt);
        NamcheTown town = NamcheTown.Main;
        RaycastHit h;
        if (far) p.y = town != null ? town.Ground(p, p.y) : p.y;
        else if (Physics.Raycast(p + Vector3.up * 0.9f, Vector3.down, out h, 2.4f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)) p.y = Mathf.Lerp(p.y, h.point.y, 1f - Mathf.Exp(-12f * dt));
        else if (town != null) p.y = town.Ground(p, p.y);
        transform.position = p;
    }

    void Pose(float dt)
    {
        body.speed = speed;
        body.mode = NamcheBody.Mode.Ground;
        body.greet = Mathf.MoveTowards(body.greet, Time.time < greetUntil ? 1f : 0f, dt * 3.5f);
        body.talk = Mathf.MoveTowards(body.talk, Talking && Time.time > greetUntil ? 1f : 0f, dt * 3f);
    }

    // ------------------------------------------------------------------ the subtitle, shared by everyone

    static Subtitles board;
    static void Subtitle(Texture2D picture, int id, string english, float seconds)
    {
        if (board == null) board = new GameObject("Subtitles").AddComponent<Subtitles>();
        board.Show(picture, id, english, seconds);
    }

    class Subtitles : MonoBehaviour
    {
        RawImage nepali;
        Text english;
        CanvasGroup all;
        float until;

        void Awake()
        {
            NamcheUI.Screen(gameObject, 13);
            all = gameObject.AddComponent<CanvasGroup>();
            Vector2 low = new Vector2(0.5f, 0f);
            Image back = NamcheUI.Box(transform, new Color(0.03f, 0.04f, 0.06f, 0.62f), low, new Vector2(0, 292), new Vector2(800, 118), NamcheUI.Bar);
            GameObject g = new GameObject("Nepali", typeof(RectTransform));
            g.transform.SetParent(back.transform, false);
            nepali = g.AddComponent<RawImage>();
            nepali.raycastTarget = false;
            nepali.color = NamcheUI.Gold;
            nepali.rectTransform.sizeDelta = new Vector2(780, 55.6f);
            nepali.rectTransform.anchoredPosition = new Vector2(0, 20);
            english = NamcheUI.Label(back.transform, "", 24, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, -34), TextAnchor.MiddleCenter);
            english.horizontalOverflow = HorizontalWrapMode.Wrap;
            english.rectTransform.sizeDelta = new Vector2(760, 90);
        }

        public void Show(Texture2D picture, int id, string text, float seconds)
        {
            if (picture != null) picture.requestedMipmapLevel = 0;
            nepali.texture = picture;
            nepali.enabled = picture != null;
            nepali.uvRect = new Rect(0f, 1f - (id + 1) * 73f / 1024f, 1f, 73f / 1024f);
            english.text = text;
            english.rectTransform.anchoredPosition = new Vector2(0, picture != null ? -34 : 0);
            until = Time.time + seconds;
        }

        void Update() { all.alpha = NamcheShop.Open ? 0f : Mathf.Clamp01((until - Time.time) * 3f); }
    }
}
