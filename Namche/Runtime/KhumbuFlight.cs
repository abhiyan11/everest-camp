using System;
using UnityEngine;

[DefaultExecutionOrder(-20), DisallowMultipleComponent]
public sealed class KhumbuFlight : MonoBehaviour
{
    public enum Phase { Parked, Delayed, Boarding, TaxiOut, Roll, Climb, Transit, Final, Rollout, TaxiIn, Unload }
    [SerializeField] private DomesticRoute route;
    [SerializeField] private MountainStrip home;
    [SerializeField, Tooltip("Optional second authored airfield. Empty runs the off-map hub and return.")]
    private MountainStrip other;
    [SerializeField] private NamcheAmbience ambience;
    [SerializeField, Tooltip("Optional replacement for the generated plane. Local +Z is nose, origin at tyres.")]
    private Transform airframePrefab;
    [SerializeField] private NamcheVillager[] groundCrew = Array.Empty<NamcheVillager>();
    [SerializeField, Tooltip("Optional reusable luggage props at the home apron, ordered by loading sequence.")]
    private GameObject[] stagedBags = Array.Empty<GameObject>();

    public static KhumbuFlight Main { get; private set; }
    public static bool Riding => Main != null && Main.passenger != null;
    public Phase State { get; private set; }
    public int LoadedSeats { get; private set; }
    public int LoadedKg { get; private set; }
    public event Action<Phase> Changed;
    private MountainStrip field, destination;
    private Transform plane;
    private AudioSource engine;
    private Collider[] hull;
    private bool[] originallySolid;
    private NamchePlayer passenger;
    private NamcheGame game;
    private int consumed = -1, slot, count;
    private float elapsed, nextDispatch, nextCheck, wind;
    private bool inboundClear;
    private bool returningToStand;
    private float boardingDuration;
    private int shownBags = -1;
    private string reason, boardText;
    private const float Taxi = 12f;
    private const float Speed = 40f;

    public void Configure(NamcheAmbience source, DomesticRoute service, MountainStrip strip, NamcheVillager[] crew)
    {
        ambience = source;
        route = service;
        home = strip;
        groundCrew = crew;
    }

    private void Awake()
    {
        if (Main != null || route == null || home == null || !home.Ready ||
            (other != null && !other.Ready) || ambience == null || (ambience.plane == null && airframePrefab == null))
        {
            Debug.LogError("[Namche] Invalid or duplicate flight service. Check runway, gate, stand and aircraft.", this);
            enabled = false;
            return;
        }
        Main = this;
        field = home;
        plane = ambience.plane;
        if (airframePrefab != null)
        {
            if (plane != null) plane.gameObject.SetActive(false);
            plane = Instantiate(airframePrefab, transform);
        }
        // Take ownership before NamcheAmbience.Start. Chant, market and bell loops stay active.
        ambience.plane = null;
        hull = plane.GetComponentsInChildren<Collider>(true);
        originallySolid = Array.ConvertAll(hull, c => c.enabled);
        Park();
    }

    private void Start()
    {
        game = NamcheGame.Main;
        engine = NamcheSounds.Loop(plane.gameObject,"Plane",25,1800);
    }

    private void OnDisable()
    {
        if (Main != this) return;
        if (engine != null) { engine.Stop(); engine.volume = 0; }
        if (passenger != null) Release(field);
        if (plane != null && field != null) Park();
    }

    private void OnDestroy() { if (Main == this) Main = null; }

    private void Move(Vector3 point, Quaternion rotation) => plane.SetPositionAndRotation(point, rotation);
    private void Park()
    {
        Pose spot = field.Stand;
        Move(spot.position,spot.rotation);
        plane.gameObject.SetActive(true);
        for (int i = 0; i < hull.Length; ++i) hull[i].enabled = originallySolid[i];
        LoadedKg = LoadedSeats = 0;
        Bags(0);
        Change(Phase.Parked);
    }

    private void Bags(int total)
    {
        if (shownBags == total) return;
        shownBags = total;
        for (int i = 0; i < stagedBags.Length; i++)
            if (stagedBags[i] != null) stagedBags[i].SetActive(i < total);
    }

    private void Change(Phase phase)
    {
        elapsed = 0;
        if (State == phase) return;
        State = phase;
        Changed?.Invoke(phase);
    }

    private bool Open(MountainStrip at)
    {
        NamcheWeather w = NamcheWeather.Main;
        Vector2 v = w == null ? Vector2.zero : w.WindVector;
        wind = Vector3.Dot(new Vector3(v.x,0,v.y),at.Right);
        if ((w != null && w.now == NamcheWeather.Kind.Storm) ||
            !route.Permits(NamcheSky.Hour,w == null ? 0 : w.Mist,w == null ? 0 : w.Fall,wind))
        { reason = "Weather or daylight hold"; return false; }
        if (game != null && game.player != null && passenger == null && at.Occupied(game.player.transform.position))
        { reason = "Runway occupied"; return false; }
        foreach (NamcheRide ride in NamcheRide.All)
            if (ride != null && at.Occupied(ride.transform.position)) { reason = "Vehicle on runway"; return false; }
        foreach (NamcheVillager vlg in NamcheVillager.All)
            if (!vlg.Indoors && at.Occupied(vlg.transform.position)) { reason = "Runway occupied"; return false; }
        return true;
    }

    private bool Dispatchable()
    {
        if (!Open(field)) return false;
        if (field != home || groundCrew.Length == 0) return true;
        foreach (NamcheVillager crew in groundCrew)
            if (crew != null && crew.isActiveAndEnabled && !crew.Indoors && crew.Doing != NamcheVillager.Act.Flee
                && (crew.transform.position - field.Gate).sqrMagnitude < 45f * 45f) return true;
        reason = "Waiting for ground crew";
        return false;
    }

    private void Dispatch()
    {
        int key = route.Slot(NamcheSky.Day,NamcheSky.Hour);
        if (key <= consumed) { Change(Phase.Parked); return; }
        if (!Dispatchable()) { Change(Phase.Delayed); return; }
        slot = key;
        destination = other == null ? home : field == home ? other : home;
        boardText = other == null ? "E  board " + route.Hub + " round trip" : "E  fly to " + destination.Station;
        count = new System.Random(slot).Next(0,route.Seats);
        boardingDuration = route.Boarding + count * .35f + route.Cargo * .025f;
        returningToStand = false;
        Change(Phase.Boarding);
    }

    public static bool TryBoard(NamchePlayer p)
    {
        KhumbuFlight f = Main;
        if (f == null || !f.isActiveAndEnabled || f.game == null || f.game.Travelling || NamcheInput.MapUp ||
            p.cam == null || p.Swimming || NamcheShop.Open || (f.field.Gate - p.transform.position).sqrMagnitude > 5f) return false;
        if (f.State != Phase.Boarding)
        {
            if (f.State == Phase.Delayed) p.prompt = "E  " + f.reason;
            else if (f.State == Phase.Parked) p.prompt = "E  flight information";
            else return false;
            if (!NamcheInput.Use) return false;
            f.game.hud.Card(f.field.Station,f.State == Phase.Delayed ? f.reason : f.route.Timetable());
            return true;
        }
        p.prompt = f.boardText;
        if (!NamcheInput.Use) return false;
        f.passenger = p;
        p.BeginFlight();
        NamcheInput.Swallow();
        return true;
    }

    private void Release(MountainStrip at)
    {
        if (passenger == null) return;
        passenger.EndFlight(at.Gate, at.transform.eulerAngles.y - 90f);
        passenger = null;
        NamcheInput.Swallow();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0 || NamcheLoading.Active) return;
        elapsed += dt;
        if (passenger != null && (State == Phase.Boarding || State == Phase.Transit) && NamcheInput.Use)
            Release(field);
        float volume = 0, pitch = .78f;
        float u;
        switch (State)
        {
            case Phase.Parked:
            case Phase.Delayed:
                if (Time.time >= nextDispatch) { nextDispatch = Time.time + .5f; Dispatch(); }
                break;
            case Phase.Boarding:
                u = Mathf.Clamp01(elapsed / boardingDuration);
                LoadedSeats = Mathf.FloorToInt(count * u) + (passenger == null ? 0 : 1);
                LoadedKg = Mathf.FloorToInt(route.Cargo * u);
                if (field == home && route.Cargo > 0) Bags(Mathf.CeilToInt((1-u) * stagedBags.Length));
                if (u < 1) break;
                if (route.Slot(NamcheSky.Day,NamcheSky.Hour) != slot || !Dispatchable())
                {
                    Release(field);
                    LoadedKg = LoadedSeats = 0;
                    Change(Phase.Parked);
                    break;
                }
                foreach (Collider c in hull) c.enabled = false;
                Change(Phase.TaxiOut);
                break;
            case Phase.TaxiOut:
            case Phase.TaxiIn:
                bool outgoing = State == Phase.TaxiOut;
                u = Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed / Taxi));
                Pose stand = field.Stand;
                float t = outgoing ? u : 1 - u;
                Move(Vector3.Lerp(stand.position,field.Point(field.Crest),t),
                    Quaternion.Slerp(stand.rotation,field.Facing(!outgoing && !returningToStand),t));
                volume = .46f;
                if (u < 1) break;
                if (!outgoing) { Change(Phase.Unload); break; }
                if (!Open(field)) { returningToStand = true; Change(Phase.TaxiIn); break; }
                consumed = slot;
                Change(Phase.Roll);
                break;
            case Phase.Roll:
                u = Mathf.Clamp01(elapsed * Speed / (2 * (field.Crest - field.Lift)));
                Move(field.Point(Mathf.Lerp(field.Crest,field.Lift,u*u)),
                    Quaternion.Slerp(field.Facing(false),field.Heading * Quaternion.Euler(-10,180,0),Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,1,u))));
                volume = 1; pitch = .85f + .35f * u;
                if (u >= 1) Change(Phase.Climb);
                break;
            case Phase.Climb:
                u = Mathf.Clamp01(elapsed / 24f);
                Move(field.Climb(u),field.Heading * Quaternion.Euler(-10,180,Mathf.Sin(u * Mathf.PI) * wind * .35f));
                volume = 1; pitch = 1.2f;
                if (u >= 1)
                {
                    engine.Stop(); engine.volume = 0;
                    plane.gameObject.SetActive(false);
                    inboundClear = false;
                    nextCheck = 0;
                    Change(Phase.Transit);
                    if (passenger != null) game.hud.Card(other == null ? route.Hub : destination.Station,
                        other == null ? "Off-map stop • returning to Khumbu" : "In transit");
                    return;
                }
                break;
            case Phase.Transit:
                if (elapsed < route.Transit || Time.time < nextCheck) return;
                nextCheck = Time.time + 1;
                inboundClear = Open(destination);
                if (!inboundClear) return;
                field = destination;
                Move(field.Final(0),field.Heading * Quaternion.Euler(3,0,0));
                plane.gameObject.SetActive(true);
                Change(Phase.Final);
                break;
            case Phase.Final:
                u = Mathf.Clamp01(elapsed / 30f);
                float flare = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.84f,1,u));
                Move(field.Final(u),Quaternion.Slerp(field.Heading * Quaternion.Euler(3,0,Mathf.Sin(u * Mathf.PI) * wind * .3f),field.Facing(true),flare));
                volume = .75f; pitch = 1.04f;
                if (u >= 1) Change(Phase.Rollout);
                break;
            case Phase.Rollout:
                u = Mathf.Clamp01(elapsed * Speed / (2 * (field.Crest - field.Touch)));
                Move(field.Point(Mathf.Lerp(field.Touch,field.Crest,MountainStrip.Rollout(u))),field.Facing(true));
                volume = .65f; pitch = 1.04f - .25f * u;
                if (u >= 1) Change(Phase.TaxiIn);
                break;
            case Phase.Unload:
                if (field == home && LoadedKg > 0) Bags(Mathf.FloorToInt(Mathf.Clamp01(elapsed / 2) * stagedBags.Length));
                if (elapsed >= 3) { Release(field); Park(); }
                break;
        }
        if (plane.gameObject.activeSelf && (volume > 0 || engine.isPlaying))
            NamcheSounds.Fade(engine, volume, pitch, 3f);
    }

    private void LateUpdate()
    {
        if (passenger == null || Time.timeScale <= 0) return;
        passenger.prompt = State == Phase.Boarding ? "E  leave flight" :
            State == Phase.Transit ? (elapsed >= route.Transit && !inboundClear ? "E  return to gate • arrival on hold" : "E  return to gate") : "";
        Transform view = passenger.cam.transform;
        if (State == Phase.Transit)
        {
            Vector3 overlook = field.Gate + Vector3.up * 14;
            view.SetPositionAndRotation(overlook, Quaternion.LookRotation(field.Point(field.Touch) - overlook));
            return;
        }
        Vector3 focus = plane.position + Vector3.up * 2;
        Vector3 eye = focus + plane.rotation * new Vector3(8,6,-20);
        if (Physics.Linecast(focus,eye,out RaycastHit hit,NamchePlayer.SolidMask,QueryTriggerInteraction.Ignore))
            eye = Vector3.Lerp(focus,hit.point,.92f);
        if ((focus-eye).sqrMagnitude > .01f) view.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
    }
}
