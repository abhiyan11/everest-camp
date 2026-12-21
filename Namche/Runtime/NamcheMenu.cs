using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// The start menu, over slow camera flights through the real map, and the pause menu. Works with mouse, keyboard and gamepad.
public class NamcheMenu : MonoBehaviour
{
    [Serializable] public class Shot { public Vector3 from, to; public Vector2 lookFrom, lookTo; public float view = 42f; }

    public NamcheGame game;
    public NamcheHud hud;
    public Shot[] shots = new Shot[0];
    public string title = "EVEREST CAMP";
    public string[] thanks = { "@a_bn56", "@sugg.aam", "@avinesh_7371" };

    [Tooltip("One picture for every place, in the same order, and one of the whole valley last.")]
    public Texture2D[] pictures = new Texture2D[0];

    class Item
    {
        public string name, note;
        public Func<string> value; public Action go; public Action<int> change;
        public Text label, shown; public RectTransform row; public float lit;
        public Rect box;                                             // where it sits on a 1920 x 1080 screen, from the top left
        public Texture2D picture; public RawImage shot; public Image edge; public CanvasGroup seen;
    }

    public static NamcheMenu Instance { get; private set; }
    public bool Open { get { return open; } }

    static readonly string[] Lines = { "THE MOUNTAIN IS WAITING", "WALK THE OLD TRAILS", "FIND THE HIDDEN GOMPA", "FOLLOW THE MILK RIVER", "CATCH THE MORNING FLIGHT", "RIDE THE HIGH PASTURES", "REST BY THE LAKE", "YOUR MOUNTAIN. YOUR WAY." };
    GameObject root, lockup, splash;
    CanvasGroup group, splashGroup;
    RectTransform sheet, list, splashTitle, splashLine, splashLine2;
    Text heading, about, foot, press, line, nepali;
    Image shade, top, bottom, flash, halo;
    Volume blur;
    DepthOfField blurDof;
    readonly List<Item> items = new List<Item>();
    readonly List<RectTransform> flakes = new List<RectTransform>();
    string page = "";
    int at, shot = -1;
    bool open, main, starting, cards, slammed;
    float shotAt, openedAt, shownAt, black = 1f, lit;
    Vector2 lastPointer;

    void Awake() { Instance = this; thanks = NamcheUI.WithThanks(thanks); }

    /// A soft blur of the film behind the cards, made at run time so the saved look is never changed.
    void MakeBlur()
    {
        if (blur != null) return;
        GameObject g = new GameObject("Menu blur");
        g.transform.SetParent(transform, false);
        blur = g.AddComponent<Volume>();
        blur.isGlobal = true;
        blur.priority = 50f;
        blur.weight = 0f;
        VolumeProfile p = ScriptableObject.CreateInstance<VolumeProfile>();
        p.hideFlags = HideFlags.DontSave;
        blurDof = p.Add<DepthOfField>(true);
        blurDof.mode.value = DepthOfFieldMode.Gaussian;
        blurDof.gaussianStart.value = 0f;
        blurDof.gaussianEnd.value = 6f;
        blurDof.gaussianMaxRadius.value = 1.5f;
        blurDof.highQualitySampling.value = true;
        blur.profile = p;
    }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Make()
    {
        if (root != null) return;
        MakeBlur();
        root = new GameObject("Menu");
        root.transform.SetParent(transform, false);
        NamcheUI.Screen(root, 60);
        group = root.AddComponent<CanvasGroup>();
        shade = NamcheUI.Box(root.transform, Color.clear, Vector2.zero, Vector2.zero, Vector2.zero);
        NamcheUI.Stretch(shade.rectTransform);
        Snow(root.transform, flakes, 46, 0.5f, 7f);
        top = NamcheUI.Box(root.transform, Color.black, new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
        bottom = NamcheUI.Box(root.transform, Color.black, new Vector2(0.5f, 0), Vector2.zero, Vector2.zero);
        top.rectTransform.anchorMin = new Vector2(0, 1);
        top.rectTransform.anchorMax = Vector2.one;
        bottom.rectTransform.anchorMin = Vector2.zero;
        bottom.rectTransform.anchorMax = new Vector2(1, 0);

        Vector2 ul = new Vector2(0, 1), mid = new Vector2(0.5f, 0.5f), low = new Vector2(0.5f, 0);
        sheet = NamcheUI.Group("Page", root.transform);
        sheet.anchorMin = sheet.anchorMax = sheet.pivot = ul;
        sheet.sizeDelta = new Vector2(1920, 1080);
        lockup = NamcheUI.Group("Title", sheet).gameObject;
        NamcheUI.Write(lockup.transform, "सगरमाथा", NamcheUI.NepaliFont, 24, NamcheUI.Gold, ul, new Vector2(114, -74), TextAnchor.UpperLeft);
        NamcheUI.Write(lockup.transform, NamcheUI.Spaced(title.ToUpperInvariant()), NamcheUI.TitleFont, 80, Color.white, ul, new Vector2(108, -104), TextAnchor.UpperLeft, 3f);
        NamcheUI.Box(lockup.transform, NamcheUI.Gold, ul, new Vector2(114, -212), new Vector2(56, 2));
        NamcheUI.Write(lockup.transform, NamcheUI.Spaced("KHUMBU  ·  NEPAL"), NamcheUI.LightFont, 20, NamcheUI.Soft, ul, new Vector2(188, -201), TextAnchor.UpperLeft);
        heading = NamcheUI.Label(sheet, "", 96, Color.white, ul, new Vector2(108, -84), TextAnchor.UpperLeft, true, 4f);
        list = NamcheUI.Group("List", sheet);
        about = NamcheUI.Label(sheet, "", 30, new Color(1, 1, 1, 0.92f), ul, new Vector2(112, -250), TextAnchor.UpperLeft);
        about.lineSpacing = 1.3f;
        foot = NamcheUI.Label(sheet, "", 22, NamcheUI.Soft, ul, new Vector2(112, -1000), TextAnchor.UpperLeft);

        // the first screen: the name comes slowly out of the dark over the flight, then one line changes with every view
        splash = NamcheUI.Group("Start screen", root.transform).gameObject;
        splashGroup = splash.AddComponent<CanvasGroup>();
        Image fog = NamcheUI.Box(splash.transform, new Color(0.01f, 0.015f, 0.03f, 0.85f), Vector2.zero, Vector2.zero, Vector2.zero, NamcheUI.Rise);
        fog.rectTransform.anchorMax = new Vector2(1, 0.7f);
        halo = NamcheUI.Box(splash.transform, new Color(NamcheUI.Gold.r, NamcheUI.Gold.g, NamcheUI.Gold.b, 0f), mid, new Vector2(0, 40), new Vector2(1700, 520), NamcheUI.Glow);
        nepali = NamcheUI.Write(splash.transform, "सगरमाथा", NamcheUI.NepaliFont, 34, NamcheUI.Gold, mid, new Vector2(0, 168), TextAnchor.MiddleCenter);
        splashTitle = NamcheUI.Write(splash.transform, NamcheUI.Spaced(title.ToUpperInvariant()), NamcheUI.TitleFont, 150, Color.white, mid, new Vector2(0, 60), TextAnchor.MiddleCenter, 4f).rectTransform;
        splashLine = NamcheUI.Box(splash.transform, NamcheUI.Gold, mid, new Vector2(-24, -48), new Vector2(0, 1.5f)).rectTransform;
        splashLine.pivot = new Vector2(1f, 0.5f);
        splashLine2 = NamcheUI.Box(splash.transform, NamcheUI.Gold, mid, new Vector2(24, -48), new Vector2(0, 1.5f)).rectTransform;
        splashLine2.pivot = new Vector2(0f, 0.5f);
        NamcheUI.Box(splash.transform, NamcheUI.Gold, mid, new Vector2(0, -48), new Vector2(12, 12), NamcheUI.Diamond);
        line = NamcheUI.Write(splash.transform, "", NamcheUI.LightFont, 30, Color.white, mid, new Vector2(0, -104), TextAnchor.MiddleCenter, 2f);
        press = NamcheUI.Write(splash.transform, NamcheUI.Spaced("PRESS ANY KEY"), NamcheUI.LightFont, 24, NamcheUI.Gold, low, new Vector2(0, 200), TextAnchor.MiddleCenter, 2f);
        NamcheUI.Write(splash.transform, NamcheUI.Spaced("SPECIAL THANKS") + "          " + string.Join("     ·     ", thanks), NamcheUI.LightFont, 20, new Color(1, 1, 1, 0.66f), low, new Vector2(0, 42), TextAnchor.MiddleCenter);
        flash = NamcheUI.Box(root.transform, Color.clear, Vector2.zero, Vector2.zero, Vector2.zero);
        NamcheUI.Stretch(flash.rectTransform);
    }

    /// Soft snow in front of a picture.
    public static void Snow(Transform on, List<RectTransform> into, int count, float bright, float big)
    {
        for (int i = 0; i < count; i++)
            into.Add(NamcheUI.Box(on, new Color(1, 1, 1, UnityEngine.Random.Range(0.12f, bright)), new Vector2(0.5f, 0.5f), new Vector2(UnityEngine.Random.Range(-1000f, 1000f), UnityEngine.Random.Range(-560f, 560f)), Vector2.one * UnityEngine.Random.Range(2.5f, big), NamcheUI.Disc).rectTransform);
    }

    public static void Drift(List<RectTransform> flakes, float dt)
    {
        foreach (RectTransform f in flakes)
        {
            float s = f.sizeDelta.x;
            Vector2 p = f.anchoredPosition + new Vector2(38f + s * 10f, -16f - s * 8f + Mathf.Sin(Time.unscaledTime * 0.8f + s * 9f) * 18f) * dt;
            if (p.x > 1000f) p.x -= 2000f;
            if (p.y < -560f) p.y += 1120f;
            f.anchoredPosition = p;
        }
    }

    // ------------------------------------------------------------------ opening and closing
    void Begin(bool first)
    {
        Make();
        main = first;
        open = true;
        starting = false;
        openedAt = Time.unscaledTime;
        root.SetActive(true);
        group.alpha = 0f;
        Show(first ? "title" : "pause");
    }

    public void OpenMain()
    {
        Begin(true);
        Cut();
        NamcheSounds.MusicTo(0.55f);
        NamchePlayer.Lock(false);
    }

    public void OpenPause()
    {
        Begin(false);
        Time.timeScale = 0f;
        AudioListener.pause = true;
        NamcheSounds.MusicTo(0.35f);
        NamcheSounds.UI("UI_Select", 0.7f);
        if (!NamcheInput.Scripted) NamchePlayer.Lock(false);
    }

    public void Close()
    {
        if (!open || main) return;
        open = false;
        NamcheInput.Swallow();
        root.SetActive(false);
        if (blur != null) blur.weight = 0f;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        NamcheSounds.MusicTo(0f);
        NamcheSettings.Save();
        if (!NamcheInput.Scripted) NamchePlayer.Lock(true);
    }

    System.Collections.IEnumerator Play(int place)
    {
        starting = true;
        NamcheSounds.UI("UI_Start", 0.9f);
        NamcheSounds.MusicTo(0f);
        NamcheSettings.Save();
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.9f) { hud.Black(t); group.alpha = 1f - t; yield return null; }
        hud.Black(1f);
        root.SetActive(false);
        if (blur != null) blur.weight = 0f;
        open = main = false;
        NamcheGame.Place p = game.places.Length > place ? game.places[place] : null;
        if (p != null && place > 0) game.player.Travel(p.at, p.heading);
        NamcheLoading.Active = false;
        NamcheInput.Swallow();
        if (!NamcheInput.Scripted) NamchePlayer.Lock(true);
        yield return new WaitForSecondsRealtime(0.6f);
        if (p != null) hud.Card(p.name, NamcheGame.Height(p.at));
        hud.HintsFor(22f);
        for (float t = 1f; t > 0f; t -= Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 1.4f) { hud.Black(t); yield return null; }
        hud.Black(0f);
        starting = false;
    }

    // ------------------------------------------------------------------ pages
    void Show(string name)
    {
        page = name;
        at = 0;
        shownAt = Time.unscaledTime;
        items.Clear();
        foreach (Transform t in list) Destroy(t.gameObject);
        bool hub = name == "main" || name == "pause";
        cards = hub || name == "places" || name == "our instagram";
        splash.SetActive(name == "title");
        slammed = false;
        lockup.SetActive(name == "main");
        heading.text = hub || name == "title" ? (name == "pause" ? "PAUSED" : "") : name.ToUpperInvariant();
        about.text = "";
        about.rectTransform.anchoredPosition = new Vector2(112, -250);
        foot.text = name == "title" ? "" : "ARROWS   choose        ENTER   select" + (name == "main" ? "" : "        ESC   back");
        NamcheGame.Place[] places = game.places;
        if (name == "title") Add("", () => Show("main"));
        else if (hub)
        {
            if (main) Card("PLAY", places.Length > 0 ? places[0].name + "   " + NamcheGame.Height(places[0].at) : "", 0, new Rect(112, 262, 820, 610), () => StartCoroutine(Play(0)));
            else Card("CONTINUE", "Back to the mountain", 4, new Rect(112, 262, 820, 610), Close);
            Card(main ? "WORLD" : "TRAVEL", places.Length + " places to explore", 6, new Rect(952, 262, 418, 295), () => Show("places"));
            Card("INSTAGRAM", string.Join("   ", thanks), 1, new Rect(1390, 262, 418, 295), () => Show("our instagram"));
            Card("SETTINGS", "Graphics, FPS, sound", 3, new Rect(952, 577, 418, 295), () => Show("settings"));
            Card("CONTROLS", "Keyboard and gamepad", 2, new Rect(1390, 577, 418, 295), () => Show("controls"));
            Row("QUIT", new Rect(112, 902, 300, 62), Quit);
        }
        else if (name == "places")
        {
            int columns = places.Length > 6 ? 4 : 3;
            float step = 1716f / columns;
            for (int i = 0; i < places.Length; i++)
            {
                int k = i;
                Card(places[i].name.ToUpperInvariant(), NamcheGame.Height(places[i].at), i < 6 ? i : i + 1, new Rect(112 + i % columns * step, 250 + i / columns * 330, step - 20, 310), () => { if (main) StartCoroutine(Play(k)); else { Close(); game.Travel(k); } });
            }
            Row("BACK", new Rect(112, 922, 300, 62), Home);
        }
        else if (name == "our instagram")
        {
            int n = Mathf.Max(1, thanks.Length);
            float step = Mathf.Min(640f, 1716f / n), wide = step - 30f;
            for (int i = 0; i < thanks.Length; i++) Profile(thanks[i], new Rect(112 + i * step, 250, wide, 470));
            about.rectTransform.anchoredPosition = new Vector2(112, -752);
            about.text = "<size=23>Made with: plants, rocks and sky from Poly Haven (CC0).  Heights: SRTM, NASA / USGS, via AWS Terrain Tiles.\nClimber based on Blender Studio's Human Base Meshes.  Music and sounds made for this game." + (GameObject.Find("Heritage houses") != null ? "\n\"Traditional House.\" by Bhuwan Khadka on Sketchfab, CC BY 4.0, placed and scaled for this valley." : "") + "</size>";
            Row("BACK", new Rect(112, 884, 300, 62), Home);
        }
        else if (name == "settings")
        {
            string[] q = { "Automatic", "Low", "Medium", "High", "Ultra" };
            Option("GRAPHICS", () => q[NamcheSettings.Quality], d => { NamcheSettings.Quality = (NamcheSettings.Quality + d + 5) % 5; game.UseSettings(); });
            Option("FPS LIMIT", () => NamcheSettings.Fps + " FPS", d => { NamcheSettings.Fps = NamcheSettings.NextFps(d); game.UseFps(); });
            Option("SHOW FPS", () => NamcheSettings.ShowFps ? "On" : "Off", d => NamcheSettings.ShowFps = !NamcheSettings.ShowFps);
            Option("FULL SCREEN", () => NamcheSettings.Full ? "On" : "Off", d => FullScreen(!NamcheSettings.Full));
            Option("MAIN VOLUME", () => Mathf.RoundToInt(NamcheSettings.Master * 100) + " %", d => { NamcheSettings.Master = Mathf.Clamp01(Mathf.Round(NamcheSettings.Master * 10 + d) / 10); AudioListener.volume = NamcheSettings.Master; });
            Option("MUSIC", () => Mathf.RoundToInt(NamcheSettings.Music * 100) + " %", d => NamcheSettings.Music = Mathf.Clamp01(Mathf.Round(NamcheSettings.Music * 10 + d) / 10));
            Option("DAY LENGTH", () => Mathf.RoundToInt(NamcheSettings.DayMinutes) + " MIN", d => { float[] k = { 6f, 12f, 24f, 48f, 96f }; int i = Mathf.Max(0, System.Array.IndexOf(k, NamcheSettings.DayMinutes)); NamcheSettings.DayMinutes = k[(i + d + k.Length) % k.Length]; if (NamcheSky.Main != null) NamcheSky.Main.dayMinutes = NamcheSettings.DayMinutes; });
            Option("WEATHER", () => NamcheSettings.Weather ? "Changes" : "Always clear", d => NamcheSettings.Weather = !NamcheSettings.Weather);
            Option("MOUSE SPEED", () => NamcheSettings.Mouse.ToString("F1", System.Globalization.CultureInfo.InvariantCulture), d => NamcheSettings.Mouse = Mathf.Clamp(Mathf.Round(NamcheSettings.Mouse * 10 + d) / 10, 0.2f, 3f));
            Row("BACK", new Rect(112, 250 + items.Count * 78, 900, 68), Home);
        }
        else
        {
            about.text = "<color=#FFC24D>ON FOOT</color>\nW A S D  walk      SHIFT  run      SPACE  jump      E  get on or in, open doors, use\nX  next weapon      LEFT MOUSE  shoot      RIGHT MOUSE  aim      R  reload\nBARE HANDS   LEFT MOUSE  mukka, ghussa, kuhino, laat (in the air: udne laat)      RIGHT MOUSE  block      SPACE at a wall  climb over\n<color=#FFC24D>VEHICLES</color>\nW S  gas and brake      A D  steer      SPACE  handbrake      E  get out, or jump out at speed (it hurts)\nF  lights      B  horn      R  repair\n<color=#FFC24D>WORLD</color>\nM  map      1 - 8  travel      H  show keys      G  quality\n<color=#FFC24D>GAMEPAD</color>\nsticks  move and look      triggers  gas and brake      Y  get on";
            Row("BACK", new Rect(112, 800, 300, 62), Home);
        }
    }

    RectTransform Plate(Item it)
    {
        GameObject g = new GameObject(it.name, typeof(RectTransform));
        g.transform.SetParent(list, false);
        it.row = (RectTransform)g.transform;
        it.row.anchorMin = it.row.anchorMax = new Vector2(0, 1);
        it.row.pivot = new Vector2(0.5f, 0.5f);
        it.row.anchoredPosition = new Vector2(it.box.center.x, -it.box.center.y);
        it.row.sizeDelta = it.box.size;
        it.seen = g.AddComponent<CanvasGroup>();
        it.seen.alpha = 0f;
        items.Add(it);
        return it.row;
    }

    /// A big picture with a name on it.
    void Card(string name, string note, int picture, Rect box, Action go)
    {
        Item it = new Item { name = name, note = note, box = box, go = go };
        RectTransform r = Plate(it);
        Vector2 ll = Vector2.zero;
        it.edge = NamcheUI.Box(r, NamcheUI.Gold, new Vector2(0.5f, 0.5f), Vector2.zero, box.size + Vector2.one * 10f);
        NamcheUI.Box(r, NamcheUI.Ink, new Vector2(0.5f, 0.5f), Vector2.zero, box.size);
        if (picture < pictures.Length && pictures[picture] != null)
        {
            GameObject g = new GameObject("Picture", typeof(RectTransform));
            g.transform.SetParent(r, false);
            it.shot = g.AddComponent<RawImage>();
            it.shot.texture = it.picture = pictures[picture];
            it.shot.raycastTarget = false;
            NamcheUI.Stretch(it.shot.rectTransform);
        }
        bool big = box.height > 400f;
        Image dark = NamcheUI.Box(r, new Color(0.01f, 0.02f, 0.04f, 0.92f), ll, Vector2.zero, new Vector2(box.width, box.height * 0.62f), NamcheUI.Rise);
        it.label = NamcheUI.Label(r, name, big ? 130 : 52, Color.white, ll, new Vector2(big ? 36 : 24, big ? 78 : 56), TextAnchor.LowerLeft, true, 3f);
        NamcheUI.Label(r, note, big ? 30 : 23, NamcheUI.Soft, ll, new Vector2(big ? 40 : 26, big ? 34 : 20), TextAnchor.LowerLeft);
    }

    /// An Instagram name; ENTER or a click opens the page in the browser.
    void Profile(string who, Rect box)
    {
        Item it = new Item { name = who, box = box };
        it.go = () => { if (!NamcheInput.Scripted) Application.OpenURL("https://www.instagram.com/" + who.TrimStart('@') + "/"); };
        RectTransform r = Plate(it);
        Vector2 c = new Vector2(0.5f, 0.5f);
        it.edge = NamcheUI.Box(r, NamcheUI.Gold, c, Vector2.zero, box.size + Vector2.one * 8f);
        NamcheUI.Box(r, new Color(0.06f, 0.07f, 0.10f, 1f), c, Vector2.zero, box.size);
        NamcheUI.Box(r, Color.white, c, new Vector2(0, 92), new Vector2(196, 196), NamcheUI.Sunset);
        NamcheUI.Box(r, new Color(0.06f, 0.07f, 0.10f, 1f), c, new Vector2(0, 92), new Vector2(176, 176), NamcheUI.Disc);
        NamcheUI.Box(r, Color.white, c, new Vector2(0, 92), new Vector2(160, 160), NamcheUI.Sunset);
        NamcheUI.Label(r, who.TrimStart('@').Substring(0, 1).ToUpperInvariant(), 96, Color.white, c, new Vector2(0, 92), TextAnchor.MiddleCenter, true);
        it.label = NamcheUI.Label(r, who, 62, Color.white, c, new Vector2(0, -66), TextAnchor.MiddleCenter);
        Image pill = NamcheUI.Box(r, Color.white, c, new Vector2(0, -158), new Vector2(340, 62), NamcheUI.Bar);
        NamcheUI.Label(pill.transform, "FOLLOW US", 28, NamcheUI.Ink, c, Vector2.zero, TextAnchor.MiddleCenter, false, 0f);
    }

    /// One line, with or without a value.
    Item Row(string name, Rect box, Action go)
    {
        Item it = new Item { name = name, box = box, go = go };
        RectTransform r = Plate(it);
        NamcheUI.Stretch(NamcheUI.Box(r, new Color(0.03f, 0.04f, 0.06f, 0.72f), Vector2.zero, Vector2.zero, Vector2.zero).rectTransform);
        it.edge = NamcheUI.Box(r, NamcheUI.Gold, new Vector2(0, 0.5f), Vector2.zero, box.size);
        it.label = NamcheUI.Label(r, name, 34, Color.white, new Vector2(0, 0.5f), new Vector2(26, 0), TextAnchor.MiddleLeft, false, 0f);
        return it;
    }

    void Add(string name, Action go) { items.Add(new Item { name = name, go = go }); }
    void Option(string name, Func<string> value, Action<int> change)
    {
        Item it = Row(name, new Rect(112, 250 + items.Count * 78, 900, 68), () => change(1));
        it.value = value;
        it.change = change;
        it.shown = NamcheUI.Label(it.row, value(), 32, Color.white, new Vector2(1, 0.5f), new Vector2(-30, 0), TextAnchor.MiddleRight, false, 0f);
    }
    void Home() { NamcheSettings.Save(); NamcheSounds.UI("UI_Back", 0.8f); Show(main ? "main" : "pause"); }

    static void FullScreen(bool on)
    {
        NamcheSettings.Full = on;
        if (on) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        else Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
    }

    public static void Quit()
    {
        NamcheSettings.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------ every frame
    void Update()
    {
        if (!open) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), now = Time.unscaledTime;
        bool first = page == "title";
        if (!starting) group.alpha = Mathf.MoveTowards(group.alpha, 1f, dt * (main ? 1.6f : 6f));
        sheet.localScale = Vector3.one * Mathf.Min(1f, ((RectTransform)root.transform).rect.width / 1920f);       // narrower screens still show every card
        top.rectTransform.sizeDelta = bottom.rectTransform.sizeDelta = new Vector2(0, Mathf.MoveTowards(top.rectTransform.sizeDelta.y, first ? 84f : 0f, dt * 220f));
        Drift(flakes, dt);
        if (main) Fly();
        lit = Mathf.MoveTowards(lit, first ? 0f : 0.5f, dt * 2f);                   // the film goes dark and soft behind the cards
        if (blur != null) blur.weight = Mathf.MoveTowards(blur.weight, first || starting ? 0f : 1f, dt * 2.5f);        shade.color = main ? new Color(0.01f, 0.015f, 0.03f, Mathf.Max(black, lit)) : new Color(0.01f, 0.015f, 0.03f, 0.72f);
        flash.color = new Color(1, 1, 1, Mathf.MoveTowards(flash.color.a, 0f, dt * 1.8f));
        if (first) Splash(now - shownAt);
        if (!starting) Choose();
        for (int i = 0; i < items.Count; i++)
        {
            Item it = items[i];
            if (it.row == null) continue;
            it.lit = Mathf.Lerp(it.lit, i == at ? 1f : 0f, 1f - Mathf.Exp(-14f * dt));
            float k = Mathf.Clamp01((now - shownAt - i * 0.045f) / 0.32f);
            k = 1f - (1f - k) * (1f - k) * (1f - k);
            it.seen.alpha = k;
            it.row.anchoredPosition = new Vector2(it.box.center.x + (1f - k) * 90f, -it.box.center.y);
            if (it.picture != null || it.value == null && cards && it.box.height > 100f)
            {
                it.row.localScale = Vector3.one * (1f + 0.022f * it.lit);
                it.edge.color = new Color(NamcheUI.Gold.r, NamcheUI.Gold.g, NamcheUI.Gold.b, it.lit);
                if (it.shot != null)                                                 // fills the card, and slowly moves closer while it is chosen
                {
                    float wide = it.box.width / it.box.height, real = (float)it.picture.width / it.picture.height, w = 1f, h = 1f;
                    if (wide < real) w = wide / real; else h = real / wide;
                    float near = 1f - it.lit * (0.07f + 0.03f * Mathf.Sin(now * 0.5f));
                    it.shot.uvRect = new Rect(0.5f - w * near * 0.5f, 0.5f - h * near * 0.5f, w * near, h * near);
                    it.shot.color = Color.Lerp(new Color(0.70f, 0.72f, 0.76f), Color.white, it.lit);
                }
            }
            else
            {
                it.edge.rectTransform.sizeDelta = new Vector2(it.box.width * it.lit, it.box.height);
                it.label.color = Color.Lerp(Color.white, NamcheUI.Ink, it.lit);
                if (it.shown != null) it.shown.color = it.label.color;
            }
            if (it.shown == null) continue;
            string s = i == at ? "<    " + it.value() + "    >" : it.value();
            if (it.shown.text != s) it.shown.text = s;
        }
    }

    static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

    /// The name comes out of the dark and settles, a low note sounds, the rules draw out, then it waits for a key.
    void Splash(float t)
    {
        float k = Ease((t - 0.3f) / 2.2f);
        splashTitle.localScale = Vector3.one * (Mathf.Lerp(1.08f, 1f, k) - 0.004f * Mathf.Sin(t * 0.4f));
        splashTitle.GetComponent<Text>().color = new Color(1, 1, 1, k);
        nepali.color = new Color(NamcheUI.Gold.r, NamcheUI.Gold.g, NamcheUI.Gold.b, Ease((t - 1.2f) / 1.5f));
        halo.color = new Color(NamcheUI.Gold.r, NamcheUI.Gold.g, NamcheUI.Gold.b, 0.1f * k * (0.85f + 0.15f * Mathf.Sin(t * 0.8f)));
        if (k >= 0.92f && !slammed) { slammed = true; NamcheSounds.UI("UI_Boom", 0.45f); }
        float rule = Mathf.Lerp(0f, 300f, 1f - Mathf.Exp(-3f * Mathf.Max(0f, t - 1.6f)));
        splashLine.sizeDelta = splashLine2.sizeDelta = new Vector2(rule, 1.5f);
        float since = Time.unscaledTime - shotAt, a = Ease((t - 2.2f) / 1f) * Ease(since * 1.5f) * Ease((5.2f - since) * 2f);
        string s = NamcheUI.Spaced(Lines[Mathf.Max(0, shot) % Lines.Length]);
        if (line.text != s) line.text = s;
        line.color = new Color(1, 1, 1, a * 0.9f);
        line.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(-92f, -104f, Ease(since * 0.8f)));
        press.color = new Color(NamcheUI.Gold.r, NamcheUI.Gold.g, NamcheUI.Gold.b, Ease((t - 3f) / 1f) * (0.55f + 0.35f * Mathf.Sin(t * 2.2f)));
    }

    /// The nearest card in the direction of the key.
    int Toward(int x, int y)
    {
        int best = -1;
        float least = float.MaxValue;
        Vector2 from = items[at].box.center;
        for (int i = 0; i < items.Count; i++)
        {
            if (i == at) continue;
            Vector2 d = items[i].box.center - from;
            float along = x != 0 ? d.x * x : d.y * y, off = x != 0 ? Mathf.Abs(d.y) : Mathf.Abs(d.x);
            if (along < 30f) continue;
            float cost = along + off * 2f;
            if (cost < least) { least = cost; best = i; }
        }
        if (best < 0 && y != 0 && !cards) best = y > 0 ? 0 : items.Count - 1;         // a list starts again at the other end
        return best < 0 ? at : best;
    }

    void Choose()
    {
        if (Time.unscaledTime < openedAt + 0.25f) return;
        if (NamcheInput.Scripted && main && Time.unscaledTime > shownAt + 3f) { items[0].go(); return; }   // the tests press START by themselves
        if (page == "title")
        {
            if (Time.unscaledTime > shownAt + 1f && NamcheInput.Any) { NamcheSounds.UI("UI_Start", 0.9f); flash.color = new Color(1, 1, 1, 0.1f); items[0].go(); }
            return;
        }
        int was = at, y = NamcheInput.StepY, x = NamcheInput.StepX, over = -1;
        if (y != 0) at = Toward(0, y);
        else if (x != 0 && items[at].change == null) at = Toward(x, 0);
        Vector2 p = NamcheInput.Pointer;
        for (int i = 0; i < items.Count; i++) if (RectTransformUtility.RectangleContainsScreenPoint(items[i].row, p, null)) over = i;
        if (over >= 0 && (p - lastPointer).sqrMagnitude > 1f) at = over;
        lastPointer = p;
        if (at != was) NamcheSounds.UI("UI_Move", 0.6f);
        if (over >= 0 && NamcheInput.Click) at = over;                              // a click always takes the line under the pointer
        Item it = items[at];
        if (x != 0 && it.change != null) { it.change(x); NamcheSounds.UI("UI_Move", 0.9f); return; }
        if (NamcheInput.Back)
        {
            if (page != "main" && page != "pause") Home();
            else if (main) Show("title");
            else { NamcheSounds.UI("UI_Back", 0.8f); Close(); }
        }
        else if (NamcheInput.Enter || (NamcheInput.Click && over >= 0))
        {
            if (it.name != "BACK") NamcheSounds.UI("UI_Select", 0.7f);
            it.go();
        }
    }

    void Cut()
    {
        if (shots.Length == 0) return;
        shot = (shot + 1) % shots.Length;
        shotAt = Time.unscaledTime;
    }

    /// The camera glides through the map from one view to the next.
    void Fly()
    {
        Camera cam = game.player.cam;
        if (cam == null || shots.Length == 0) { black = 0f; return; }
        float Long = page == "title" ? 5.2f : 11f;                                  // quick cuts first, calm flights behind the menu
        float t = Time.unscaledTime - shotAt;
        if (t > Long && !starting) { Cut(); t = 0f; }
        float blink = page == "title" ? 0.28f : 0.7f;
        black = Mathf.Max(Mathf.Clamp01(1f - t / blink), Mathf.Clamp01((t - Long + blink) / blink));
        Shot s = shots[shot];
        float k = Mathf.Clamp01(t / Long);
        Vector2 look = Vector2.Lerp(s.lookFrom, s.lookTo, k);
        cam.transform.SetPositionAndRotation(Vector3.Lerp(s.from, s.to, k), Quaternion.Euler(look.y, look.x, 0));
        cam.fieldOfView = s.view;
    }
}
