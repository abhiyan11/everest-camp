using UnityEngine;

/// The valley's life you hear more than see: the mountain plane that lands uphill and takes off downhill,
/// monks chanting at dawn and dusk, the market crowd by day, dogs at night and yak bells on the pastures.
/// Loops follow the nearest source and stop when nobody is near, so they cost nothing far away.
public class NamcheAmbience : MonoBehaviour
{
    public Vector3 runwayCentre;                 // y = height of the runway's middle
    public float runwayHeading, runwayLength = 500f, runwayGrade = 0.1f;
    public Transform plane;
    public Vector3[] chant = new Vector3[0], crowd = new Vector3[0], bells = new Vector3[0], dogs = new Vector3[0];
    public float parkedSeconds = 240f, awaySeconds = 150f;

    enum Fly { Parked, TaxiOut, Roll, Climb, Away, Approach, Rollout, TaxiIn }
    Fly state = Fly.Parked;
    float stateAt, speed, nextDog, nextBell, check;
    Vector3 parkAt;
    Quaternion parkTurn;
    AudioSource engine, chantSrc, crowdSrc;
    Renderer[] planeLooks = new Renderer[0];

    void Start()
    {
        stateAt = Time.time - Random.value * parkedSeconds;
        chantSrc = NamcheSounds.Loop(new GameObject("Chant").gameObject, "Chant", 12f, 160f);
        crowdSrc = NamcheSounds.Loop(new GameObject("Crowd").gameObject, "Crowd", 10f, 90f);
        chantSrc.transform.SetParent(transform, false);
        crowdSrc.transform.SetParent(transform, false);
        if (plane == null) return;
        parkAt = plane.position;
        parkTurn = plane.rotation;
        planeLooks = plane.GetComponentsInChildren<Renderer>(true);
        engine = NamcheSounds.Loop(plane.gameObject, "Plane", 25f, 1800f);
    }

    Vector3 Dir { get { float a = runwayHeading * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); } }   // uphill along the runway
    Vector3 OnRunway(float s) { return runwayCentre + Dir * s + Vector3.up * (runwayGrade * s); }
    Quaternion Facing(bool uphill, float pitchUp = 0f)
    {
        float slope = Mathf.Atan(runwayGrade) * Mathf.Rad2Deg * (uphill ? -1f : 1f);
        return Quaternion.Euler(slope - pitchUp, runwayHeading + (uphill ? 0f : 180f), 0f);
    }

    void Go(Fly s) { state = s; stateAt = Time.time; }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Flying(dt);
        if (Time.time < check) return;
        check = Time.time + 0.4f;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 ear = cam.transform.position;
        float hour = NamcheSky.Hour;
        // monks chant at dawn and at dusk, quietly through the day
        float chantLoud = (hour > 4.5f && hour < 8f) || (hour > 17f && hour < 20f) ? 0.9f : hour > 8f && hour < 17f ? 0.35f : 0f;
        Follow(chantSrc, chant, ear, chantLoud, 180f);
        bool foul = NamcheWeather.Main != null && NamcheWeather.Main.Fall > 0.4f;
        Follow(crowdSrc, crowd, ear, hour > 8f && hour < 19.5f && !foul ? 0.55f : 0f, 100f);
        // dogs bark through the night, now and then by day
        if (Time.time > nextDog)
        {
            bool night = hour < 6f || hour > 20f;
            nextDog = Time.time + Random.Range(night ? 6f : 25f, night ? 22f : 70f);
            Vector3 d;
            if (Nearest(dogs, ear, 300f, out d)) NamcheSounds.Play("Dog_" + Random.Range(0, 3), d + new Vector3(Random.Range(-40f, 40f), 2f, Random.Range(-40f, 40f)), 0.7f, Random.Range(0.9f, 1.12f), 8f, 260f);
        }
        if (Time.time > nextBell)
        {
            nextBell = Time.time + Random.Range(2.5f, 8f);
            Vector3 b;
            if (Nearest(bells, ear, 220f, out b)) NamcheSounds.Play("YakBell_" + Random.Range(0, 3), b + new Vector3(Random.Range(-25f, 25f), 1f, Random.Range(-25f, 25f)), 0.5f, Random.Range(0.95f, 1.05f), 5f, 200f);
        }
    }

    static bool Nearest(Vector3[] all, Vector3 ear, float range, out Vector3 at)
    {
        at = Vector3.zero;
        float best = range * range;
        bool found = false;
        foreach (Vector3 p in all) { float d = (p - ear).sqrMagnitude; if (d < best) { best = d; at = p; found = true; } }
        return found;
    }

    static void Follow(AudioSource s, Vector3[] at, Vector3 ear, float loud, float range)
    {
        if (s == null) return;
        Vector3 p;
        bool near = Nearest(at, ear, range, out p);
        if (near) s.transform.position = p + Vector3.up * 3f;
        s.volume = Mathf.MoveTowards(s.volume, near ? loud : 0f, 0.15f);
        if (s.volume > 0.004f && !s.isPlaying && s.clip != null) { s.time = Random.value * s.clip.length * 0.9f; s.Play(); }
        else if (s.volume <= 0.004f && s.isPlaying) s.Stop();
    }

    /// The plane's day: parked, taxi to the top, roll downhill and off the edge, away, back in from below, land uphill, roll out, taxi in.
    void Flying(float dt)
    {
        if (plane == null) return;
        float t = Time.time - stateAt, half = runwayLength / 2f;
        float loud = 0f, pitch = 1f;
        switch (state)
        {
            case Fly.Parked:
                if (t > parkedSeconds && (NamcheWeather.Main == null || NamcheWeather.Main.Fall < 0.3f) && NamcheSky.Hour > 6.5f && NamcheSky.Hour < 16f) Go(Fly.TaxiOut);
                break;
            case Fly.TaxiOut:
                {
                    float k = Mathf.Clamp01(t / 25f);
                    Vector3 top = OnRunway(half - 15f);
                    plane.position = Vector3.Lerp(parkAt, top, Mathf.SmoothStep(0f, 1f, k));
                    plane.rotation = Quaternion.Slerp(parkTurn, Facing(false), Mathf.Clamp01(k * 1.6f - 0.3f));
                    loud = 0.45f; pitch = 0.75f;
                    if (k >= 1f) { speed = 0f; Go(Fly.Roll); }
                    break;
                }
            case Fly.Roll:                                                         // downhill, full power: the slope helps
                {
                    speed += dt * 5.5f;
                    float s = half - 15f - (speed * speed) / (2f * 5.5f);
                    plane.position = OnRunway(s);
                    plane.rotation = Facing(false, s < -half + 80f ? 6f : 0f);
                    loud = 1f; pitch = 1f + speed * 0.006f;
                    if (s < -half) Go(Fly.Climb);
                    break;
                }
            case Fly.Climb:
                plane.position += plane.forward * (speed * dt) + Vector3.up * (dt * 7f);
                plane.rotation = Quaternion.Slerp(plane.rotation, Quaternion.Euler(-8f, runwayHeading + 180f + t * 0.8f, 0f), dt * 0.6f);
                speed = Mathf.Min(speed + dt * 2f, 55f);
                loud = 1f; pitch = 1.2f;
                if (t > 60f) { Show(false); Go(Fly.Away); }
                break;
            case Fly.Away:
                if (t > awaySeconds) { Show(true); speed = 42f; Go(Fly.Approach); }
                break;
            case Fly.Approach:                                                     // in from below the low end, on a steep final
                {
                    float k = Mathf.Clamp01(t / 50f);
                    Vector3 touch = OnRunway(-half + 40f), from = touch - Dir * 2100f + Vector3.up * 260f;
                    plane.position = Vector3.Lerp(from, touch, k);
                    plane.rotation = Quaternion.Euler(-2f - (1f - k) * 2f, runwayHeading, 0f);
                    loud = 0.85f; pitch = 1.05f;
                    if (k >= 1f) { speed = 30f; Go(Fly.Rollout); }
                    break;
                }
            case Fly.Rollout:                                                      // uphill, braking: the slope stops it short
                {
                    speed = Mathf.Max(0f, speed - dt * 6f);
                    float s = -half + 40f + (900f - speed * speed) / 12f;
                    plane.position = OnRunway(Mathf.Min(s, half - 20f));
                    plane.rotation = Facing(true);
                    loud = 0.7f; pitch = 0.9f + speed * 0.004f;
                    if (speed <= 0.1f) Go(Fly.TaxiIn);
                    break;
                }
            case Fly.TaxiIn:
                {
                    float k = Mathf.Clamp01(t / 25f);
                    Vector3 from = OnRunway(half - 20f);
                    plane.position = Vector3.Lerp(from, parkAt, Mathf.SmoothStep(0f, 1f, k));
                    plane.rotation = Quaternion.Slerp(Facing(true), parkTurn, k);
                    loud = 0.45f * (1f - k * 0.8f); pitch = 0.75f;
                    if (k >= 1f) Go(Fly.Parked);
                    break;
                }
        }
        NamcheSounds.Fade(engine, loud, pitch, 2f);
    }

    void Show(bool on) { foreach (Renderer r in planeLooks) if (r != null) r.enabled = on; }
}
