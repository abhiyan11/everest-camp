using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The opening, made like a film title: full-screen paintings of the valley drift slowly between black bars while the map loads.
/// The name rises out of the dark, settles at the top, and each picture gets a caption: the place and a line about it.
/// A thin line and a turning diamond show the progress; the special thanks sit in the lower bar.
public class NamcheLoading : MonoBehaviour
{
    [Serializable]
    public class Slide
    {
        public Texture2D back, front;                                   // front is kept so older scenes still load; it is no longer drawn
        public float frontX = 0.7f, frontHeight = 1f, frontDrop;
        public bool fromLeft;
        public string place, lore;
    }

    public Slide[] slides;
    public string title = "EVEREST CAMP";
    public string thanksHeader = "SPECIAL THANKS";
    public string[] thanks = { "@a_bn56", "@sugg.aam", "@avinesh_7371" };
    public string[] thanksRoles = { "Creator  ·  Instagram", "Creator  ·  Instagram", "Creator  ·  Instagram" };
    public string subtitle = "A HIMALAYAN OPEN WORLD";
    public string mapScene = "Namche";
    public float slideSeconds = 7.5f, shortest = 10f;

    /// True while the loading screen covers the game.
    public static bool Active { get; set; }

    static readonly Color Gold = new Color(0.93f, 0.76f, 0.42f), Mist = new Color(0.80f, 0.83f, 0.88f), Dim = new Color(0.80f, 0.83f, 0.88f, 0.55f);

    // used when a scene made by an older version has no captions
    static readonly string[,] Captions =
    {
        { "Namche Bazaar", "A horseshoe of stone houses at 3,440 m. Traders have climbed to its Saturday market for generations." },
        { "The High Pastures", "In summer the herders take their yaks up to the kharkas, the grazing grounds above the tree line." },
        { "The Khumbu Valley", "The Dudh Koshi, the milk river, carries glacier water from Everest down through the gorges." },
        { "The Dudh Koshi", "Swinging bridges hung with prayer flags carry porters, trekkers and yak trains across the river." },
        { "The Gompa", "Monks chant at dawn and at dusk. Walk around a gompa, a chorten or a prayer wheel clockwise." },
        { "The Ridge Shrine", "Keep the mani stones on your right as you pass. Each carved stone is a prayer: Om Mani Padme Hum." },
        { "The Lake", "Nepal calls the mountain Sagarmatha, forehead of the sky. To the Sherpa it is Chomolungma." },
    };

    static readonly string[] Tips =
    {
        "Press E next to a bike, a car or a yak train to get on.", "Hold Space while riding to slide the back wheel.", "Press M for the map, and 1 to 8 to travel.",
        "Running uses stamina. Uphill costs even more.", "Stand at the airstrip gate and press E to board the morning flight.", "The 4x4 climbs where the bike slips.",
        "Press Y to change the weather, and hold T to run the clock.",
    };

    RectTransform root, bar, spin, titleBlock, barTop, barLow;
    CanvasGroup all, titleGroup, caption;
    Text go, tipText, placeText, loreText, countText;
    Image glow;
    RawImage grainImage;
    readonly RawImage[] back = new RawImage[2];
    readonly CanvasGroup[] side = new CanvasGroup[2];
    int slide = -1, now;
    float slideAt, shown, born;
    bool failed;
    readonly List<RectTransform> flakes = new List<RectTransform>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { Active = false; }

    void Awake()
    {
        Active = true;
        born = Time.unscaledTime;
        thanks = NamcheUI.WithThanks(thanks);
        DontDestroyOnLoad(gameObject);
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
            RectTransform b = Picture("Painting", g.transform, Color.white);
            Stretch(b);
            back[i] = b.GetComponent<RawImage>();
        }

        // the grade: a cool wash, a heavy floor for the words, a soft roof and dark corners
        NamcheUI.Stretch(Picture("Wash", root, new Color(0.03f, 0.05f, 0.09f, 0.28f)));
        Image floor = NamcheUI.Box(root, new Color(0f, 0f, 0f, 0.92f), Vector2.zero, Vector2.zero, Vector2.zero, NamcheUI.Rise);
        floor.rectTransform.anchorMax = new Vector2(1f, 0.48f);
        Image roof = NamcheUI.Box(root, new Color(0f, 0f, 0f, 0.6f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero, NamcheUI.Rise);
        roof.rectTransform.anchorMin = new Vector2(0f, 0.72f); roof.rectTransform.anchorMax = Vector2.one; roof.rectTransform.pivot = new Vector2(0.5f, 0.5f); roof.rectTransform.localScale = new Vector3(1f, -1f, 1f);
        foreach (float x in new[] { 0f, 1f })
        {
            Image edge = NamcheUI.Box(root, new Color(0f, 0f, 0f, 0.55f), Vector2.zero, Vector2.zero, Vector2.zero, NamcheUI.Fade);
            edge.rectTransform.anchorMin = new Vector2(x == 0f ? 0f : 0.82f, 0f); edge.rectTransform.anchorMax = new Vector2(x == 0f ? 0.18f : 1f, 1f);
            edge.rectTransform.pivot = new Vector2(0.5f, 0.5f); edge.rectTransform.localScale = new Vector3(x == 0f ? 1f : -1f, 1f, 1f);
            edge.rectTransform.offsetMin = edge.rectTransform.offsetMax = Vector2.zero;
        }
        NamcheMenu.Snow(root, flakes, 36, 0.32f, 5f);

        // film grain over everything but the words
        GameObject gr = new GameObject("Grain", typeof(RectTransform));
        gr.transform.SetParent(root, false);
        Stretch((RectTransform)gr.transform);
        grainImage = gr.AddComponent<RawImage>();
        grainImage.texture = NamcheUI.Grain;
        grainImage.color = new Color(1f, 1f, 1f, 0.045f);
        grainImage.raycastTarget = false;

        // the black bars
        barTop = Picture("Bar", root, Color.black);
        barTop.anchorMin = new Vector2(0, 1); barTop.anchorMax = Vector2.one; barTop.pivot = new Vector2(0.5f, 1f);
        barLow = Picture("Bar", root, Color.black);
        barLow.anchorMin = Vector2.zero; barLow.anchorMax = new Vector2(1, 0); barLow.pivot = new Vector2(0.5f, 0f);

        // the name: rises out of the dark in the middle, then settles at the top
        titleBlock = NamcheUI.Group("Title", root);
        titleBlock.anchorMin = titleBlock.anchorMax = titleBlock.pivot = new Vector2(0.5f, 0.5f);
        titleBlock.sizeDelta = new Vector2(1400, 300);
        titleGroup = titleBlock.gameObject.AddComponent<CanvasGroup>();
        glow = NamcheUI.Box(titleBlock, new Color(Gold.r, Gold.g, Gold.b, 0.10f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1500, 420), NamcheUI.Glow);
        NamcheUI.Write(titleBlock, "सगरमाथा", NamcheUI.NepaliFont, 30, Gold, new Vector2(0.5f, 0.5f), new Vector2(0, 112), TextAnchor.MiddleCenter);
        NamcheUI.Write(titleBlock, NamcheUI.Spaced(title.ToUpperInvariant()), NamcheUI.TitleFont, 118, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 22), TextAnchor.MiddleCenter, 3f);
        foreach (float s in new[] { -1f, 1f })
        {
            Image rule = NamcheUI.Box(titleBlock, new Color(Gold.r, Gold.g, Gold.b, 0.8f), new Vector2(0.5f, 0.5f), new Vector2(s * 300f, -58), new Vector2(200, 1.5f));
            rule.rectTransform.pivot = new Vector2(s < 0 ? 1f : 0f, 0.5f);
            rule.rectTransform.anchoredPosition = new Vector2(s * 170f, -58);
        }
        NamcheUI.Box(titleBlock, Gold, new Vector2(0.5f, 0.5f), new Vector2(0, -58), new Vector2(11, 11), NamcheUI.Diamond);
        NamcheUI.Write(titleBlock, NamcheUI.Spaced(subtitle.ToUpperInvariant()), NamcheUI.LightFont, 20, Mist, new Vector2(0.5f, 0.5f), new Vector2(0, -96), TextAnchor.MiddleCenter);

        // the caption for the picture, low on the left
        RectTransform cap = NamcheUI.Group("Caption", root);
        caption = cap.gameObject.AddComponent<CanvasGroup>();
        countText = NamcheUI.Write(cap, "", NamcheUI.LightFont, 19, Gold, Vector2.zero, new Vector2(120, 330), TextAnchor.LowerLeft);
        placeText = NamcheUI.Write(cap, "", NamcheUI.TitleFont, 64, Color.white, Vector2.zero, new Vector2(116, 250), TextAnchor.LowerLeft, 2f);
        NamcheUI.Box(cap, Gold, Vector2.zero, new Vector2(120, 232), new Vector2(56, 2)).rectTransform.pivot = Vector2.zero;
        loreText = NamcheUI.Write(cap, "", NamcheUI.TextFont, 25, new Color(Mist.r, Mist.g, Mist.b, 0.92f), Vector2.zero, new Vector2(120, 210), TextAnchor.UpperLeft);
        loreText.horizontalOverflow = HorizontalWrapMode.Wrap;
        loreText.lineSpacing = 1.25f;
        loreText.rectTransform.pivot = new Vector2(0f, 1f);
        loreText.rectTransform.sizeDelta = new Vector2(820, 120);

        // the progress, low on the right
        tipText = NamcheUI.Write(root, "", NamcheUI.TextFont, 21, Dim, new Vector2(1, 0), new Vector2(-120, 190), TextAnchor.LowerRight);
        go = NamcheUI.Write(root, "", NamcheUI.LightFont, 20, Mist, new Vector2(1, 0), new Vector2(-150, 140), TextAnchor.LowerRight);
        spin = NamcheUI.Box(root, Gold, new Vector2(1, 0), new Vector2(-128, 151), new Vector2(13, 13), NamcheUI.Diamond).rectTransform;
        RectTransform track = Picture("Track", root, new Color(1, 1, 1, 0.12f));
        track.anchorMin = track.anchorMax = track.pivot = new Vector2(1, 0);
        track.sizeDelta = new Vector2(440, 1.5f);
        track.anchoredPosition = new Vector2(-120, 124);
        bar = Picture("Progress", track, Gold);
        bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0, 0.5f);
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(0, 2.5f);

        // the special thanks, in the lower bar
        string names = string.Join("     ·     ", thanks);
        NamcheUI.Write(barLow, NamcheUI.Spaced(thanksHeader.ToUpperInvariant()) + "          " + names, NamcheUI.LightFont, 19, new Color(Mist.r, Mist.g, Mist.b, 0.7f), new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter);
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

    void Next()
    {
        if (slides == null || slides.Length == 0)
        {
            placeText.text = Captions[0, 0];
            loreText.text = Captions[0, 1];
            tipText.text = Tips[0];
            return;
        }
        slide = (slide + 1) % slides.Length;
        now = 1 - now;
        slideAt = Time.unscaledTime;
        Slide s = slides[slide];
        back[now].texture = s.back;
        back[now].color = new Color(0.86f, 0.87f, 0.92f);
        side[now].transform.SetSiblingIndex(2);                        // above the other picture, below the grade and the words
        int k = slide % Captions.GetLength(0);
        placeText.text = string.IsNullOrEmpty(s.place) ? Captions[k, 0] : s.place;
        loreText.text = string.IsNullOrEmpty(s.lore) ? Captions[k, 1] : s.lore;
        countText.text = NamcheUI.Spaced((slide + 1).ToString("00") + " / " + slides.Length.ToString("00"));
        tipText.text = Tips[slide % Tips.Length];
    }

    static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

    void Animate()
    {
        float life = Time.unscaledTime - born, h = root.rect.height, w = root.rect.width;
        float bars = Mathf.Round(h * 0.085f * Ease(life / 1.6f));
        barTop.sizeDelta = barLow.sizeDelta = new Vector2(0, bars);

        // the name: fade in over the black, hold, then rise and shrink to the top
        float rise = Ease((life - 3.2f) / 1.8f);
        titleGroup.alpha = Ease((life - 0.4f) / 2.2f);
        titleBlock.localScale = Vector3.one * Mathf.Lerp(Mathf.Lerp(1.06f, 1f, Ease(life / 3f)), 0.62f, rise);
        titleBlock.anchoredPosition = new Vector2(0f, Mathf.Lerp(40f, h * 0.5f - bars - 150f, rise));
        glow.color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Lerp(0.12f, 0.04f, rise) * (0.85f + 0.15f * Mathf.Sin(life * 0.9f)));
        caption.alpha = Ease((life - 4.2f) / 1.2f) * Mathf.Clamp01(Mathf.Min((Time.unscaledTime - slideAt) / 1.1f, (slideSeconds - (Time.unscaledTime - slideAt)) / 0.7f));
        grainImage.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, w / 256f, h / 256f);

        if (slides == null || slides.Length == 0) return;
        float t = Time.unscaledTime - slideAt;
        for (int i = 0; i < 2; i++) side[i].alpha = i == now ? Ease(t / 1.6f) * Ease(life / 2.4f) : 1f;
        if (t > slideSeconds) { Next(); t = 0f; }
        Slide s = slides[slide];
        float k = t / (slideSeconds + 1.6f), way = s.fromLeft ? -1f : 1f;
        RectTransform b = back[now].rectTransform;                     // a slow push in, with a drift to one side
        b.localScale = Vector3.one * (1.06f + 0.07f * k);
        b.anchoredPosition = new Vector2(way * w * (0.02f - 0.04f * k), h * 0.01f * k);
        float cover = s.back == null ? 1f : (w / h) / ((float)s.back.width / s.back.height);
        back[now].uvRect = cover > 1f ? new Rect(0, (1f - 1f / cover) * 0.5f, 1, 1f / cover) : new Rect((1f - cover) * 0.5f, 0, cover, 1);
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
        while (Time.unscaledTime < born + shortest) { shown = Mathf.MoveTowards(shown, 1f, Time.unscaledDeltaTime * 0.3f); yield return null; }
        while (shown < 1f) { shown = Mathf.MoveTowards(shown, 1f, Time.unscaledDeltaTime); yield return null; }
        if (NamcheMenu.Instance != null) NamcheMenu.Instance.OpenMain();
        else { Active = false; NamchePlayer.Lock(true); }
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 1.6f) { all.alpha = 1f - Ease(t); yield return null; }
        Destroy(gameObject);
    }

    void Update()
    {
        Animate();
        bar.sizeDelta = new Vector2(440f * shown, 2.5f);
        spin.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 90f);
        if (!failed) go.text = NamcheUI.Spaced("LOADING") + "     " + Mathf.RoundToInt(shown * 100f) + "%";
        NamcheMenu.Drift(flakes, Mathf.Min(Time.unscaledDeltaTime, 0.05f));
    }
}
