using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Everything on the screen while you play: round mini map, stamina, speed dial, key hints, place names, and the big map on M.
public class NamcheHud : MonoBehaviour
{
    public NamcheGame game;
    public NamchePlayer player;
    public Texture2D map;
    public Material mapMaterial;
    public Vector2 mapMin = new Vector2(-8128, -8128), mapSize = new Vector2(16256, 16256);

    class Marker { public RectTransform r; public Transform follow; public Vector3 at; public NamcheRide ride; }

    const float Size = 290f, BigW = 1560f, BigH = 860f;
    CanvasGroup all, dial, hintBox, bigMap, cardBox, promptBox, staminaBox;
    Image black, red, life, stamina, healthBar, arrow, bigArrow;
    Image[] segments;
    Text altitude, speed, gear, prompt, key, card, cardSub, hint, fps, north;
    RectTransform disc, staminaFill, healthFill, big;
    Material small, large;
    readonly List<Marker> marks = new List<Marker>(), bigMarks = new List<Marker>();
    float hintUntil, cardUntil, shownStamina = 1f, nextText, bigZoom = 0.42f, staminaSeen, shownZoom;
    Vector2 bigAt;
    bool open, hintAlways, wasRiding;

    void OnDestroy() { NamcheInput.MapUp = false; }
    public bool MapOpen { get { return open; } }

    void Awake()
    {
        GameObject g = new GameObject("Display");
        g.transform.SetParent(transform, false);
        NamcheUI.Screen(g, 10);
        black = NamcheUI.Box(g.transform, Color.clear, Vector2.zero, Vector2.zero, Vector2.zero);
        NamcheUI.Stretch(black.rectTransform);
        red = NamcheUI.Box(g.transform, Color.clear, Vector2.zero, Vector2.zero, Vector2.zero);
        NamcheUI.Stretch(red.rectTransform);
        RectTransform root = NamcheUI.Group("Play", g.transform);
        all = root.gameObject.AddComponent<CanvasGroup>();
        all.alpha = 0f;
        Vector2 low = Vector2.zero, mid = new Vector2(0.5f, 0), centre = new Vector2(0.5f, 0.5f), right = new Vector2(1, 0), left = new Vector2(0, 0.5f);
        Color dark = new Color(0.03f, 0.04f, 0.06f, 0.68f);

        // mini map
        disc = Map("Mini map", root, low, new Vector2(44, 70), new Vector2(Size, Size), out small);
        arrow = NamcheUI.Box(disc, Color.white, centre, Vector2.zero, new Vector2(30, 30), NamcheUI.Arrow);
        arrow.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.8f);
        Image nd = NamcheUI.Box(disc, NamcheUI.Ink, centre, Vector2.zero, new Vector2(30, 30), NamcheUI.Disc);
        north = NamcheUI.Label(nd.transform, "N", 20, NamcheUI.Gold, centre, Vector2.zero, TextAnchor.MiddleCenter, false, 0f);
        altitude = NamcheUI.Label(root, "", 20, NamcheUI.Soft, low, new Vector2(44, 4), TextAnchor.LowerLeft);

        // stamina under the map
        RectTransform st = NamcheUI.Group("Stamina", root);
        staminaBox = st.gameObject.AddComponent<CanvasGroup>();
        NamcheUI.Box(st, dark, low, new Vector2(44, 48), new Vector2(Size, 12), NamcheUI.Bar);
        stamina = NamcheUI.Box(st, NamcheUI.Gold, low, new Vector2(46, 50), new Vector2(Size - 4, 8), NamcheUI.Bar);
        staminaFill = stamina.rectTransform;
        NamcheUI.Box(root, dark, low, new Vector2(44, 33), new Vector2(Size, 12), NamcheUI.Bar);
        life = NamcheUI.Box(root, Color.white, low, new Vector2(46, 35), new Vector2(Size - 4, 8), NamcheUI.Bar);

        // speed dial
        RectTransform d = NamcheUI.Group("Dial", root);
        dial = d.gameObject.AddComponent<CanvasGroup>();
        dial.alpha = 0f;
        Image plate = NamcheUI.Box(d, new Color(0.03f, 0.04f, 0.06f, 0.55f), right, new Vector2(-44, 44), new Vector2(236, 236), NamcheUI.Disc);
        segments = new Image[36];
        for (int i = 0; i < segments.Length; i++)
        {
            float a = Mathf.Lerp(222f, -42f, i / (segments.Length - 1f)) * Mathf.Deg2Rad;
            segments[i] = NamcheUI.Box(plate.transform, Color.white, centre, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 103f, new Vector2(5, i % 5 == 0 ? 19 : 13));
            segments[i].rectTransform.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg - 90f);
        }
        speed = NamcheUI.Label(plate.transform, "0", 84, Color.white, centre, new Vector2(0, 14), TextAnchor.MiddleCenter);
        NamcheUI.Label(plate.transform, "KM/H", 20, NamcheUI.Soft, centre, new Vector2(0, -36), TextAnchor.MiddleCenter);
        gear = NamcheUI.Label(plate.transform, "1", 32, NamcheUI.Gold, centre, new Vector2(0, -74), TextAnchor.MiddleCenter);
        NamcheUI.Box(d, dark, right, new Vector2(-72, 22), new Vector2(180, 10), NamcheUI.Bar);
        healthBar = NamcheUI.Box(d, Color.white, right, new Vector2(-74, 24), new Vector2(176, 6), NamcheUI.Bar);
        healthFill = healthBar.rectTransform;

        // "E  ride the bike"
        RectTransform p = NamcheUI.Group("Prompt", root);
        promptBox = p.gameObject.AddComponent<CanvasGroup>();
        Image back = NamcheUI.Box(p, dark, mid, new Vector2(0, 92), new Vector2(420, 58), NamcheUI.Bar);
        Image cap = NamcheUI.Box(back.transform, Color.white, left, new Vector2(10, 0), new Vector2(40, 40), NamcheUI.Bar);
        key = NamcheUI.Label(cap.transform, "E", 26, NamcheUI.Ink, centre, Vector2.zero, TextAnchor.MiddleCenter, false, 0f);
        prompt = NamcheUI.Label(back.transform, "", 27, Color.white, left, new Vector2(66, 0), TextAnchor.MiddleLeft);

        // place name
        RectTransform cb = NamcheUI.Group("Place", g.transform);
        cardBox = cb.gameObject.AddComponent<CanvasGroup>();
        cardBox.alpha = 0f;
        card = NamcheUI.Label(cb, "", 92, Color.white, centre, new Vector2(0, 200), TextAnchor.MiddleCenter, true, 4f);
        NamcheUI.Box(cb, NamcheUI.Gold, centre, new Vector2(0, 136), new Vector2(120, 4));
        cardSub = NamcheUI.Label(cb, "", 28, NamcheUI.Soft, centre, new Vector2(0, 108), TextAnchor.MiddleCenter);

        // keys
        RectTransform hb = NamcheUI.Group("Keys", root);
        hintBox = hb.gameObject.AddComponent<CanvasGroup>();
        hint = NamcheUI.Label(hb, "", 23, new Color(1, 1, 1, 0.9f), new Vector2(0, 1), new Vector2(46, -40), TextAnchor.UpperLeft);
        hint.lineSpacing = 1.25f;
        fps = NamcheUI.Label(root, "", 20, NamcheUI.Soft, Vector2.one, new Vector2(-30, -22), TextAnchor.UpperRight);

        // big map
        RectTransform bm = NamcheUI.Group("Big map", g.transform);
        bigMap = bm.gameObject.AddComponent<CanvasGroup>();
        bigMap.alpha = 0f;
        NamcheUI.Stretch(NamcheUI.Box(bm, new Color(0.02f, 0.03f, 0.05f, 0.88f), Vector2.zero, Vector2.zero, Vector2.zero).rectTransform);
        big = Map("Map", bm, centre, new Vector2(0, -14), new Vector2(BigW, BigH), out large);
        if (large != null) { large.SetFloat("_Round", 0f); large.SetFloat("_Wide", BigW / BigH); }
        NamcheUI.Label(bm, "KHUMBU", 54, Color.white, new Vector2(0, 1), new Vector2(180, -18), TextAnchor.UpperLeft, true);
        NamcheUI.Label(bm, "M  close     W A S D  move     Q / Z  zoom     1 - 8  travel", 23, NamcheUI.Soft, Vector2.one, new Vector2(-180, -40), TextAnchor.UpperRight);
        bigArrow = NamcheUI.Box(big, Color.white, centre, Vector2.zero, new Vector2(40, 40), NamcheUI.Arrow);
        bigArrow.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.8f);
    }

    RectTransform Map(string name, Transform parent, Vector2 corner, Vector2 at, Vector2 size, out Material mine)
    {
        GameObject g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        RectTransform r = (RectTransform)g.transform;
        r.anchorMin = r.anchorMax = r.pivot = corner;
        r.anchoredPosition = at;
        r.sizeDelta = size;
        RawImage i = g.AddComponent<RawImage>();
        i.texture = map;
        i.raycastTarget = false;
        mine = mapMaterial != null ? new Material(mapMaterial) : null;
        if (mine != null) i.material = mine;
        return r;
    }

    Marker Mark(RectTransform on, Color c, float size, Sprite s, string name, bool under = false)
    {
        Vector2 centre = new Vector2(0.5f, 0.5f);
        Image edge = NamcheUI.Box(on, NamcheUI.Ink, centre, Vector2.zero, new Vector2(size + 6, size + 6), s);
        NamcheUI.Box(edge.transform, c, centre, Vector2.zero, new Vector2(size, size), s);
        if (name != null) NamcheUI.Label(edge.transform, name, 25, Color.white, centre, new Vector2(0, under ? -34 : 34), TextAnchor.MiddleCenter);
        return new Marker { r = edge.rectTransform };
    }

    void Start()
    {
        foreach (NamcheRide r in NamcheRide.All)
        {
            Color c = r.isCar ? new Color(0.35f, 0.78f, 1f) : new Color(1f, 0.42f, 0.28f);
            Marker a = Mark(disc, c, r.isCar ? 15 : 12, NamcheUI.Disc, null), b = Mark(big, c, 13, NamcheUI.Disc, null);
            a.follow = b.follow = r.transform;
            a.ride = b.ride = r;
            marks.Add(a);
            bigMarks.Add(b);
        }
        if (game != null)
            for (int i = 0; i < game.places.Length; i++)
            {
                Marker a = Mark(disc, NamcheUI.Gold, 15, NamcheUI.Diamond, null), b = Mark(big, NamcheUI.Gold, 24, NamcheUI.Diamond, (i + 1) + "  " + game.places[i].name, i == 2);
                a.at = b.at = game.places[i].at;
                marks.Add(a);
                bigMarks.Add(b);
            }
        // gompas, ruins, herders' huts and hamlets out in the valleys: small marks on the big map only
        NamcheTown town = NamcheTown.Main;
        if (town != null)
            foreach (NamcheTown.Spot sp in town.spots)
            {
                Color c = sp.kind == "gompa" ? new Color(0.95f, 0.45f, 0.30f) : sp.kind == "ruin" ? new Color(0.70f, 0.66f, 0.60f) : sp.kind == "kharka" ? new Color(0.55f, 0.85f, 0.45f) : sp.kind == "hamlet" ? new Color(0.95f, 0.85f, 0.55f) : Color.clear;
                if (c.a == 0f) continue;
                Marker b = Mark(big, c, 9, NamcheUI.Disc, null);
                b.at = sp.at;
                bigMarks.Add(b);
            }
        arrow.transform.SetAsLastSibling();
        bigArrow.transform.SetAsLastSibling();
    }

    public void Black(float a) { black.color = new Color(0, 0, 0, a); }
    public void Card(string name, string below) { card.text = name.ToUpperInvariant(); cardSub.text = below; cardUntil = Time.unscaledTime + 4.5f; }
    public void Hints() { hintAlways = !(hintAlways || Time.unscaledTime < hintUntil); hintUntil = 0f; }
    public void HintsFor(float seconds) { hintUntil = Time.unscaledTime + seconds; }
    public void CloseMap() { if (open) ToggleMap(); }

    public void ToggleMap()
    {
        open = !open;
        NamcheInput.MapUp = open;
        bigAt = UV(player.transform.position);
        bigZoom = 0.42f;
        NamcheSounds.UI(open ? "UI_Select" : "UI_Back", 0.6f);
    }

    Vector2 UV(Vector3 p) { return new Vector2((p.x - mapMin.x) / mapSize.x, (p.z - mapMin.y) / mapSize.y); }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool playing = !NamcheLoading.Active && Time.timeScale > 0f;
        all.alpha = Mathf.MoveTowards(all.alpha, playing && !open ? 1f : 0f, dt * 3f);
        bigMap.alpha = Mathf.MoveTowards(bigMap.alpha, open && playing ? 1f : 0f, dt * 6f);
        cardBox.alpha = Mathf.MoveTowards(cardBox.alpha, Time.unscaledTime < cardUntil && playing ? 1f : 0f, dt * 1.6f);
        if (player == null || player.cam == null) return;
        bool ride = player.riding != null;
        Vector3 here = player.Down ? player.body.ragdoll.Hips.position : player.transform.position;
        float heading = (ride ? player.riding.transform : player.transform).eulerAngles.y;
        if (all.alpha > 0f) SmallMap(here, heading, ride, dt);
        if (open) BigMap(here, heading, dt);
        Bars(ride, dt);
        if (ride && !wasRiding) HintsFor(12f);
        wasRiding = ride;
        hintBox.alpha = Mathf.MoveTowards(hintBox.alpha, hintAlways || Time.unscaledTime < hintUntil ? 1f : 0f, dt * 2f);
        if (Time.unscaledTime < nextText) return;                     // text is costly to rebuild, so only ten times a second
        nextText = Time.unscaledTime + 0.1f;
        Words(here, ride);
    }

    void SmallMap(Vector3 here, float heading, bool ride, float dt)
    {
        float turn = player.cam.transform.eulerAngles.y, a = turn * Mathf.Deg2Rad;
        float shows = (ride ? Mathf.Lerp(420f, 1000f, player.riding.Speed / 28f) : 230f) / mapSize.x;
        shownZoom = shownZoom <= 0f ? shows : Mathf.Lerp(shownZoom, shows, 1f - Mathf.Exp(-2f * dt));
        Vector2 c = UV(here);
        if (small != null)
        {
            small.SetVector("_Center", c);
            small.SetFloat("_Zoom", shownZoom);
            small.SetFloat("_Angle", a);
        }
        arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, turn - heading);
        ((RectTransform)north.transform.parent).anchoredPosition = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * (Size * 0.485f);
        foreach (Marker m in marks)
        {
            Vector2 q = (UV(m.follow != null ? m.follow.position : m.at) - c) / shownZoom * Size;
            q = new Vector2(q.x * Mathf.Cos(a) - q.y * Mathf.Sin(a), q.x * Mathf.Sin(a) + q.y * Mathf.Cos(a));
            bool far = q.magnitude > Size * 0.43f, keep = m.ride == null || m.ride == player.Last;   // places and your own vehicle stay on the rim
            bool show = (!far || keep) && !(ride && m.ride == player.riding);
            if (m.r.gameObject.activeSelf != show) m.r.gameObject.SetActive(show);
            if (!show) continue;
            m.r.anchoredPosition = far ? q.normalized * (Size * 0.445f) : q;
            m.r.localScale = Vector3.one * (far ? 0.62f : 1f);
        }
    }

    void BigMap(Vector3 here, float heading, float dt)
    {
        bigAt += NamcheInput.Stick * (bigZoom * dt * 0.55f);
        bigZoom = Mathf.Clamp(bigZoom * Mathf.Exp(-NamcheInput.Zoom * dt * 1.6f - NamcheInput.Scroll * 0.14f), 0.018f, 0.62f);
        float w = bigZoom * BigW / BigH * 0.5f, h = bigZoom * 0.5f;
        bigAt.x = Mathf.Clamp(bigAt.x, Mathf.Min(0.5f, w), Mathf.Max(0.5f, 1f - w));
        bigAt.y = Mathf.Clamp(bigAt.y, h, 1f - h);
        if (large != null) { large.SetVector("_Center", bigAt); large.SetFloat("_Zoom", bigZoom); }
        foreach (Marker m in bigMarks) BigPlace(m.r, m.follow != null ? m.follow.position : m.at);
        BigPlace(bigArrow.rectTransform, here);
        bigArrow.rectTransform.localRotation = Quaternion.Euler(0, 0, -heading);
    }

    void BigPlace(RectTransform r, Vector3 p)
    {
        Vector2 q = (UV(p) - bigAt) / bigZoom * BigH;
        bool show = Mathf.Abs(q.x) < BigW * 0.49f && Mathf.Abs(q.y) < BigH * 0.48f;
        if (r.gameObject.activeSelf != show) r.gameObject.SetActive(show);
        r.anchoredPosition = q;
    }

    void Bars(bool ride, float dt)
    {
        shownStamina = Mathf.Lerp(shownStamina, player.Stamina, 1f - Mathf.Exp(-10f * dt));
        if (player.Stamina < 0.985f) staminaSeen = Time.unscaledTime;
        staminaBox.alpha = Mathf.MoveTowards(staminaBox.alpha, Time.unscaledTime < staminaSeen + 2.5f ? 1f : 0.45f, dt * 2f);
        staminaFill.sizeDelta = new Vector2(Mathf.Max(10f, (Size - 4f) * shownStamina), 8f);
        stamina.color = player.Tired ? Color.Lerp(NamcheUI.Bad, NamcheUI.Gold, 0.4f + 0.4f * Mathf.Sin(Time.unscaledTime * 9f)) : Color.Lerp(NamcheUI.Bad, NamcheUI.Gold, player.Stamina * 3f);
        float hp = player.Health;
        life.rectTransform.sizeDelta = new Vector2(hp <= 0f ? 0f : Mathf.Max(10f, (Size - 4f) * hp), 8f);
        life.color = Color.Lerp(NamcheUI.Bad, new Color(0.55f, 0.86f, 0.50f), (hp - 0.15f) * 2f);
        red.color = new Color(0.5f, 0.02f, 0.01f, Mathf.Clamp01(1f - (Time.time - player.hurtAt) / 0.9f) * 0.2f + Mathf.Clamp01(0.3f - hp) * 0.4f);
        dial.alpha = Mathf.MoveTowards(dial.alpha, ride && !player.Moving ? 1f : 0f, dt * 3f);
        if (dial.alpha <= 0f || !ride) return;
        float rev = player.riding.Revs, health = player.riding.Health;
        for (int i = 0; i < segments.Length; i++)
        {
            float k = i / (segments.Length - 1f);
            segments[i].color = k <= rev ? (k > 0.8f ? NamcheUI.Bad : Color.Lerp(Color.white, NamcheUI.Gold, k)) : new Color(1, 1, 1, 0.16f);
        }
        healthFill.sizeDelta = new Vector2(Mathf.Max(8f, 176f * health), 6f);
        healthBar.color = Color.Lerp(NamcheUI.Bad, Color.white, (health - 0.2f) * 2f);
    }

    void Words(Vector3 here, bool ride)
    {
        Put(altitude, NamcheGame.Height(here) + (NamcheSky.Main != null ? "     " + NamcheSky.Clock : "") + (NamcheWeather.Main != null ? "   " + NamcheWeather.Main.Name.ToUpperInvariant() : ""));
        if (ride)
        {
            int g = player.riding.Gear;
            Put(speed, Mathf.RoundToInt(player.riding.Speed * 3.6f).ToString());
            Put(gear, g < 0 ? "R" : player.riding.Speed < 0.4f ? "N" : g.ToString());
        }
        int cut = player.prompt.IndexOf("  ");
        promptBox.alpha = cut > 0 ? 1f : 0f;
        if (cut > 0)
        {
            bool wide = cut > 1;
            Put(key, player.prompt.Substring(0, cut));
            Put(prompt, player.prompt.Substring(cut + 2));
            ((RectTransform)key.transform.parent).sizeDelta = new Vector2(wide ? 88 : 40, 40);
            prompt.rectTransform.anchoredPosition = new Vector2(wide ? 112 : 66, 0);
            ((RectTransform)prompt.transform.parent).sizeDelta = new Vector2(prompt.preferredWidth + (wide ? 136 : 90), 58);
        }
        Put(fps, NamcheSettings.ShowFps && game != null ? Mathf.RoundToInt(game.fps) + " FPS   " + game.level : "");
        if (hintBox.alpha <= 0f) return;
        Put(hint, !ride ? "W A S D   walk\nSHIFT   run\nSPACE   jump\nE   get on, open, use\nCLICK   fists: mukka, ghussa, kuhino, laat\nRIGHT CLICK   block\nSPACE AT A WALL   climb over\nX   weapon\nM   map\n1 - 8   travel\nT   hold: time runs fast\nY   next weather\nESC   menu"
            : player.riding.isCar ? "W S   gas and brake\nA D   steer\nSPACE   handbrake\nF   lights\nB   horn\nR   repair\nE   get out"
            : "W S   gas and brake\nA D   steer\nSHIFT / CTRL   lean back / forward\nSPACE   slide the back wheel\nF   headlight\nR   repair\nE   get off");
    }

    static void Put(Text t, string s) { if (t.text != s) t.text = s; }
}
