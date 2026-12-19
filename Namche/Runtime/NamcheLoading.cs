using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The opening, in a dark theme: painted scenes that drift slowly behind a night-blue veil while the map loads,
/// the name of the game, a card of special thanks with the team's profiles, a tip and a thin gold progress line.
public class NamcheLoading : MonoBehaviour
{
    [Serializable]
    public class Slide
    {
        public Texture2D back, front;
        public float frontX = 0.7f, frontHeight = 1f, frontDrop;      // place across the screen, size and how far it hangs below the edge
        public bool fromLeft;
    }

    public Slide[] slides;
    public string title = "EVEREST CAMP";
    public string thanksHeader = "SPECIAL THANKS";
    public string[] thanks = { "@a_bn56", "@sugg.aam" };
    public string[] thanksRoles = { "Creator  ·  Instagram", "Creator  ·  Instagram" };
    public string subtitle = "A HIMALAYAN OPEN WORLD";
    public string mapScene = "Namche";
    public float slideSeconds = 6.5f, shortest = 9f;

    /// True while the loading screen covers the game.
    public static bool Active { get; set; }

    static readonly Color Gold = new Color(1f, 0.77f, 0.28f), Ink = new Color(0.02f, 0.02f, 0.035f), Night = new Color(0.016f, 0.02f, 0.035f), Mist = new Color(0.72f, 0.76f, 0.84f);
    static readonly string[] Tips =
    {
        "Press E next to a bike or a car to get on or in.", "Hold Space while riding to slide the back wheel.", "Hit something hard and you will come off the bike.",
        "Press M for the map, and 1 to 6 to travel.", "Running uses stamina. Uphill costs even more.", "Crates break. Barrels roll. Ramps are for jumping.", "The 4x4 climbs where the bike slips."
    };
    Font font;
    RectTransform root, bar, spin;
    CanvasGroup all;
    Text tip, go;
    RawImage[] back = new RawImage[2], front = new RawImage[2];
    CanvasGroup[] side = new CanvasGroup[2];
    int slide = -1, now;
    float slideAt, shown;
    bool failed;
    readonly List<RectTransform> flakes = new List<RectTransform>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { Active = false; }

    void Awake()
    {
        Active = true;
        DontDestroyOnLoad(gameObject);
        font = NamcheUI.TitleFont;
        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 100;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 1f;
        all = gameObject.AddComponent<CanvasGroup>();
        root = (RectTransform)transform;
        Stretch(Picture("Black", root, Color.black));
        for (int i = 0; i < 2; i++)
        {
            GameObject g = new GameObject("Slide", typeof(RectTransform));
            g.transform.SetParent(root, false);
            Stretch((RectTransform)g.transform);
            side[i] = g.AddComponent<CanvasGroup>();
            side[i].alpha = 0f;
            Stretch(Picture("Back", g.transform, Color.white));
            back[i] = g.GetComponentInChildren<RawImage>();
            front[i] = Picture("Front", g.transform, Color.white).GetComponent<RawImage>();
        }
        // the dark veil: deep on the left where the words are, a falling shade at the top and the bottom, and a soft vignette
        Image veil = NamcheUI.Box(root, new Color(Night.r, Night.g, Night.b, 0.93f), Vector2.zero, Vector2.zero, Vector2.zero, NamcheUI.Fade);
        veil.rectTransform.anchorMax = new Vector2(0.62f, 1f);
        NamcheUI.Stretch(Picture("Dim", root, new Color(Night.r, Night.g, Night.b, 0.38f)));
        Image low = NamcheUI.Box(root, new Color(0f, 0f, 0f, 0.9f), Vector2.zero, Vector2.zero, Vector2.zero, NamcheUI.Rise);
        low.rectTransform.anchorMax = new Vector2(1f, 0.42f);
        Image high = NamcheUI.Box(root, new Color(0f, 0f, 0f, 0.7f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero, NamcheUI.Rise);
        high.rectTransform.anchorMin = new Vector2(0f, 0.8f); high.rectTransform.anchorMax = Vector2.one; high.rectTransform.pivot = new Vector2(0.5f, 0.5f); high.rectTransform.localScale = new Vector3(1f, -1f, 1f);
        Image right = NamcheUI.Box(root, new Color(0f, 0f, 0f, 0.55f), Vector2.zero, Vector2.zero, Vector2.zero, NamcheUI.Fade);
        right.rectTransform.anchorMin = new Vector2(0.86f, 0f); right.rectTransform.anchorMax = Vector2.one; right.rectTransform.pivot = new Vector2(0.5f, 0.5f); right.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        NamcheMenu.Snow(root, flakes, 60, 0.45f, 9f);

        // the name
        Label(title, 150, Color.white, new Vector2(0, 1), new Vector2(92, -70), TextAnchor.UpperLeft, 3f);
        NamcheUI.Box(root, Gold, new Vector2(0, 1), new Vector2(98, -262), new Vector2(92, 4));
        NamcheUI.Label(root, "NAMCHE  ·  KHUMBU, NEPAL  ·  3,440 M", 25, Mist, new Vector2(0, 1), new Vector2(210, -249), TextAnchor.UpperLeft);
        NamcheUI.Label(root, subtitle, 21, new Color(Gold.r, Gold.g, Gold.b, 0.85f), new Vector2(0, 1), new Vector2(98, -296), TextAnchor.UpperLeft);

        // special thanks: a dark card with a gold edge and one row for every profile
        float rowH = 92f, cardH = 86f + thanks.Length * rowH, cardY = 150f;
        Image card = NamcheUI.Box(root, new Color(0.03f, 0.035f, 0.055f, 0.78f), Vector2.zero, new Vector2(92, cardY), new Vector2(560, cardH), NamcheUI.Bar);
        card.rectTransform.pivot = Vector2.zero;
        NamcheUI.Box(card.rectTransform, Gold, Vector2.zero, Vector2.zero, new Vector2(5, cardH)).rectTransform.pivot = Vector2.zero;
        NamcheUI.Label(card.rectTransform, thanksHeader, 26, Gold, new Vector2(0, 1), new Vector2(36, -26), TextAnchor.UpperLeft);
        NamcheUI.Box(card.rectTransform, new Color(1f, 1f, 1f, 0.08f), new Vector2(0, 1), new Vector2(36, -66), new Vector2(488, 2)).rectTransform.pivot = new Vector2(0f, 0.5f);
        for (int i = 0; i < thanks.Length; i++)
        {
            float y = -84f - i * rowH;
            string handle = thanks[i];
            Image disc = NamcheUI.Box(card.rectTransform, Gold, new Vector2(0, 1), new Vector2(36, y), new Vector2(64, 64), NamcheUI.Disc);
            disc.rectTransform.pivot = new Vector2(0f, 1f);
            Image inner = NamcheUI.Box(disc.rectTransform, new Color(0.06f, 0.06f, 0.09f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56), NamcheUI.Disc);
            string initial = handle.TrimStart('@').Length > 0 ? handle.TrimStart('@').Substring(0, 1).ToUpperInvariant() : "?";
            NamcheUI.Label(inner.rectTransform, initial, 32, Gold, new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, true, 0f);
            NamcheUI.Label(card.rectTransform, handle, 44, Color.white, new Vector2(0, 1), new Vector2(122, y + 2f), TextAnchor.UpperLeft, true);
            NamcheUI.Label(card.rectTransform, i < thanksRoles.Length ? thanksRoles[i] : "Instagram", 20, Mist, new Vector2(0, 1), new Vector2(124, y - 48f), TextAnchor.UpperLeft);
        }

        // a tip, and the progress
        NamcheUI.Label(root, "TIP", 22, Gold, Vector2.zero, new Vector2(98, 66), TextAnchor.LowerLeft);
        tip = NamcheUI.Label(root, "", 26, new Color(Mist.r, Mist.g, Mist.b, 0.95f), Vector2.zero, new Vector2(150, 64), TextAnchor.LowerLeft);
        go = NamcheUI.Label(root, "LOADING", 26, Mist, new Vector2(1, 0), new Vector2(-92, 62), TextAnchor.LowerRight);
        spin = NamcheUI.Box(root, Gold, new Vector2(1, 0), new Vector2(-330, 76), new Vector2(18, 18), NamcheUI.Diamond).rectTransform;
        RectTransform line = Picture("Line", root, new Color(1, 1, 1, 0.08f));
        line.anchorMin = Vector2.zero; line.anchorMax = new Vector2(1, 0); line.pivot = Vector2.zero; line.sizeDelta = new Vector2(0, 4); line.anchoredPosition = Vector2.zero;
        bar = Picture("Progress", root, Gold);
        bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.zero; bar.anchoredPosition = Vector2.zero; bar.sizeDelta = new Vector2(0, 4);
        Next();
    }

    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

    RectTransform Picture(string name, Transform parent, Color c)
    {
        GameObject g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        RawImage i = g.AddComponent<RawImage>();
        i.color = c;
        i.raycastTarget = false;
        return (RectTransform)g.transform;
    }

    Text Label(string s, int size, Color c, Vector2 corner, Vector2 at, TextAnchor side, float edge)
    {
        GameObject g = new GameObject("Text", typeof(RectTransform));
        g.transform.SetParent(root, false);
        Text t = g.AddComponent<Text>();
        t.font = font; t.fontSize = size; t.text = s; t.color = c; t.alignment = side; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        Outline o = g.AddComponent<Outline>();
        o.effectColor = Ink;
        o.effectDistance = new Vector2(edge, -edge);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = corner;
        r.anchoredPosition = at;
        return t;
    }

    void Next()
    {
        if (slides == null || slides.Length == 0) return;
        slide = (slide + 1) % slides.Length;
        now = 1 - now;
        slideAt = Time.unscaledTime;
        Slide s = slides[slide];
        back[now].texture = s.back;
        back[now].color = new Color(0.5f, 0.53f, 0.62f);                     // the paintings sit back in the dark
        front[now].texture = s.front;
        front[now].color = new Color(0.86f, 0.86f, 0.9f);
        front[now].enabled = s.front != null;
        side[now].transform.SetSiblingIndex(2);                        // above the other slide, below the words
        tip.text = Tips[slide % Tips.Length];
    }

    void Animate()
    {
        if (slides == null || slides.Length == 0) return;
        float t = Time.unscaledTime - slideAt;
        for (int i = 0; i < 2; i++) side[i].alpha = i == now ? Mathf.Clamp01(t / 0.6f) : 1f;
        if (t > slideSeconds) { Next(); t = 0f; }
        Slide s = slides[slide];
        float k = t / slideSeconds, way = s.fromLeft ? -1f : 1f, w = root.rect.width, h = root.rect.height;
        RectTransform b = back[now].rectTransform;                     // the far picture and the near figure drift in opposite directions
        b.localScale = Vector3.one * (1.10f + 0.05f * k);
        b.anchoredPosition = new Vector2(way * w * (0.035f - 0.06f * k), 0);
        float cover = s.back == null ? 1f : (w / h) / ((float)s.back.width / s.back.height);
        back[now].uvRect = cover > 1f ? new Rect(0, (1f - 1f / cover) * 0.5f, 1, 1f / cover) : new Rect((1f - cover) * 0.5f, 0, cover, 1);
        if (s.front == null) return;
        RectTransform f = front[now].rectTransform;
        f.anchorMin = f.anchorMax = new Vector2(s.frontX, 0);
        f.pivot = new Vector2(0.5f, 0);
        float tall = h * s.frontHeight * (1.02f + 0.04f * k);
        f.sizeDelta = new Vector2(tall * s.front.width / s.front.height, tall);
        f.anchoredPosition = new Vector2(way * w * (0.055f - 0.085f * k), -h * s.frontDrop);
    }

    IEnumerator Start()
    {
        yield return null;
        NamcheSounds.MusicTo(0.6f);
        AsyncOperation load = SceneManager.LoadSceneAsync(mapScene);
        if (load == null) { failed = true; go.text = "MAP NOT FOUND"; yield break; }
        load.allowSceneActivation = false;
        while (load.progress < 0.89f) { shown = Mathf.MoveTowards(shown, load.progress * 0.8f, Time.unscaledDeltaTime); yield return null; }
        load.allowSceneActivation = true;
        while (!load.isDone) yield return null;
        for (int i = 0; i < 20; i++) { shown = Mathf.MoveTowards(shown, 0.95f, 0.01f); yield return null; }     // the first frames build the forest and warm up the shaders
        while (Time.unscaledTime < shortest) { shown = Mathf.MoveTowards(shown, 1f, Time.unscaledDeltaTime * 0.3f); yield return null; }
        while (shown < 1f) { shown = Mathf.MoveTowards(shown, 1f, Time.unscaledDeltaTime); yield return null; }
        if (NamcheMenu.Instance != null) NamcheMenu.Instance.OpenMain();
        else { Active = false; NamchePlayer.Lock(true); }
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 1.2f) { all.alpha = 1f - t; yield return null; }
        Destroy(gameObject);
    }

    void Update()
    {
        Animate();
        bar.sizeDelta = new Vector2(root.rect.width * shown, 4);
        spin.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 180f);
        if (!failed) go.text = "LOADING   " + Mathf.RoundToInt(shown * 100f) + " %";
        NamcheMenu.Drift(flakes, Mathf.Min(Time.unscaledDeltaTime, 0.05f));
    }
}
