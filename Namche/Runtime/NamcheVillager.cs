using UnityEngine;
using UnityEngine.UI;

/// A villager: stands, sits or walks a short path, turns to the climber, greets him with a namaste and talks in Nepali.
/// Costs nothing when far away: the body is neither drawn nor moved.
[DefaultExecutionOrder(-10)]
public class NamcheVillager : MonoBehaviour
{
    public static readonly string[] Ids = { "namaste", "tea", "weather", "slow", "where", "everest", "cold", "well", "jacket", "khukuri", "food", "peace", "load", "bye" };
    static readonly string[] English =
    {
        "Hello! Welcome to Namche.", "Would you like some tea?", "The weather is good today.", "Walk slowly.", "Where are you going?", "That is Mount Everest.", "It gets very cold at night.",
        "How are you?", "This jacket is warm.", "This khukuri is a good one.", "The dal bhat is ready.", "There is peace in the monastery.", "The load is heavy!", "See you again."
    };

    public NamcheBody body;
    public Renderer[] shown = new Renderer[0];
    public int[] lines = { 0 };                              // what this one says, in order
    public bool sits, keeper;                                // keeper: stands behind a counter and greets on his own
    public Vector3 pathTo;                                   // world place to walk to and back; unused when walks is false
    public bool walks;
    public bool woman;                                       // speaks with the woman's recordings
    public float pace = 0.95f, range = 60f;
    public Texture2D script;                                 // the Nepali lines as a picture, because Unity's text cannot join Nepali letters

    static NamchePlayer player;
    static int talking;                                      // how many are near enough to be moved now
    Vector3 home;
    float check, heading, talkUntil, greetUntil, waitUntil, speed, nextHello, voicePitch;
    int line;
    bool near, outward = true;

    void Start()
    {
        home = transform.position;
        heading = transform.eulerAngles.y;
        voicePitch = Random.Range(0.94f, 1.06f);
        waitUntil = Time.time + Random.Range(0f, 8f);
        body.sit = sits ? 1f : 0f;
        near = true;
        Near(false);
    }

    void Near(bool on)
    {
        if (near == on) return;
        near = on;
        body.enabled = on;
        foreach (Renderer r in shown) r.enabled = on;
    }

    public bool Talking { get { return Time.time < talkUntil; } }

    /// E was pressed next to him.
    public void Talk()
    {
        if (Talking) return;
        Say(lines[line % lines.Length]);
        line++;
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

    void Update()
    {
        if (Time.timeScale == 0f) return;
        if (player == null) { player = FindAnyObjectByType<NamchePlayer>(); if (player == null) return; }
        Vector3 d = player.transform.position - transform.position;
        if (Time.time > check)
        {
            check = Time.time + 0.25f + Random.value * 0.1f;
            Vector3 eye = player.cam != null ? player.cam.transform.position : player.transform.position;
            float far = (eye - transform.position).sqrMagnitude, limit = near ? range * 1.1f : range;
            Near(far < limit * limit);
        }
        if (!near) return;
        float dt = Time.deltaTime, dist = new Vector2(d.x, d.z).magnitude, want = heading, go = 0f;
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
        float off = Mathf.DeltaAngle(transform.eulerAngles.y, want);
        if (sits || keeper) body.look = Mathf.Lerp(body.look, Mathf.Clamp(off, -65f, 65f), 1f - Mathf.Exp(-4f * dt));       // only the head follows
        else
        {
            transform.rotation = Quaternion.Euler(0f, Mathf.MoveTowardsAngle(transform.eulerAngles.y, want, 150f * dt), 0f);
            body.look = Mathf.Lerp(body.look, Mathf.Clamp(off, -50f, 50f), 1f - Mathf.Exp(-5f * dt));
        }
        speed = Mathf.MoveTowards(speed, go, dt * 2f);
        if (speed > 0.01f)
        {
            Vector3 p = transform.position + transform.forward * (speed * dt);
            RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * 0.9f, Vector3.down, out h, 2.4f, NamchePlayer.SolidMask, QueryTriggerInteraction.Ignore)) p.y = Mathf.Lerp(p.y, h.point.y, 1f - Mathf.Exp(-12f * dt));
            transform.position = p;
        }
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
        }

        public void Show(Texture2D picture, int id, string text, float seconds)
        {
            if (picture != null) picture.requestedMipmapLevel = 0;
            nepali.texture = picture;
            nepali.enabled = picture != null;
            nepali.uvRect = new Rect(0f, 1f - (id + 1) * 73f / 1024f, 1f, 73f / 1024f);
            english.text = text;
            until = Time.time + seconds;
        }

        void Update() { all.alpha = NamcheShop.Open ? 0f : Mathf.Clamp01((until - Time.time) * 3f); }
    }
}
