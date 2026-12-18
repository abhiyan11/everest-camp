using UnityEngine;
using UnityEngine.UI;

/// Small helpers that draw the menu and the screen display in one style.
public static class NamcheUI
{
    public static readonly Color Gold = new Color(1f, 0.76f, 0.30f), Ink = new Color(0.03f, 0.04f, 0.06f), Soft = new Color(1f, 1f, 1f, 0.72f), Bad = new Color(0.95f, 0.28f, 0.2f);
    static Font text, title;
    static Sprite disc, arrow, fade, bar, diamond, rise, sunset;

    public static Font TextFont { get { if (text == null) text = Make("Bahnschrift", "Segoe UI", "Arial"); return text; } }
    public static Font TitleFont { get { if (title == null) title = Make("Impact", "Bahnschrift", "Arial Black"); return title; } }
    static Font Make(params string[] names)
    {
        Font f = Font.CreateDynamicFontFromOSFont(names, 48);
        return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    static Sprite Draw(int w, int h, System.Func<float, float, float> alpha, Vector4 border)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.hideFlags = HideFlags.HideAndDontSave;
        Color32[] c = new Color32[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)) * 255f));
        t.SetPixels32(c);
        t.Apply(false, true);
        Sprite s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        s.hideFlags = HideFlags.HideAndDontSave;
        return s;
    }

    public static Sprite Disc { get { if (disc == null) disc = Draw(64, 64, (x, y) => 31f - new Vector2(x - 32f, y - 32f).magnitude, Vector4.zero); return disc; } }
    public static Sprite Diamond { get { if (diamond == null) diamond = Draw(48, 48, (x, y) => 22f - Mathf.Abs(x - 24f) - Mathf.Abs(y - 24f), Vector4.zero); return diamond; } }
    /// A navigation arrow that points up.
    public static Sprite Arrow { get { if (arrow == null) arrow = Draw(64, 64, (x, y) => { float u = Mathf.Abs(x - 32f), top = 60f - y; return Mathf.Min(top * 0.42f - u, (y - 6f) - (24f - u) * 0.55f + 4f) * 0.8f; }, Vector4.zero); return arrow; } }
    /// Solid on the left, clear on the right.
    public static Sprite Fade { get { if (fade == null) fade = Draw(128, 4, (x, y) => { float k = 1f - x / 128f; return k * k * (3f - 2f * k); }, Vector4.zero); return fade; } }
    public static Sprite Bar { get { if (bar == null) bar = Draw(16, 16, (x, y) => 5f - new Vector2(Mathf.Max(0f, Mathf.Abs(x - 8f) - 3f), Mathf.Max(0f, Mathf.Abs(y - 8f) - 3f)).magnitude, new Vector4(6, 6, 6, 6)); return bar; } }

    /// Solid at the bottom, clear at the top.
    public static Sprite Rise { get { if (rise == null) rise = Draw(4, 128, (x, y) => { float k = 1f - y / 128f; return k * k * (3f - 2f * k); }, Vector4.zero); return rise; } }

    /// A round evening-sky gradient: yellow, orange, pink, violet.
    public static Sprite Sunset
    {
        get
        {
            if (sunset != null) return sunset;
            const int N = 128;
            Color[] step = { new Color(1f, 0.80f, 0.30f), new Color(0.98f, 0.45f, 0.20f), new Color(0.88f, 0.17f, 0.45f), new Color(0.50f, 0.20f, 0.75f) };
            Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.HideAndDontSave;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float k = (x * 0.45f + y * 0.9f) / (N * 1.35f) * 3f;
                    int i = Mathf.Min(2, (int)k);
                    Color c = Color.Lerp(step[i], step[i + 1], k - i);
                    c.a = Mathf.Clamp01(63f - new Vector2(x - 63.5f, y - 63.5f).magnitude);
                    t.SetPixel(x, y, c);
                }
            t.Apply(false, true);
            sunset = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sunset.hideFlags = HideFlags.HideAndDontSave;
            return sunset;
        }
    }

    public static Canvas Screen(GameObject g, int order)
    {
        Canvas c = g.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        CanvasScaler s = g.AddComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080);
        s.matchWidthOrHeight = 1f;
        return c;
    }

    public static RectTransform Group(string name, Transform parent)
    {
        GameObject g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        RectTransform r = (RectTransform)g.transform;
        Stretch(r);
        return r;
    }

    public static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

    public static Image Box(Transform parent, Color c, Vector2 corner, Vector2 at, Vector2 size, Sprite s = null)
    {
        GameObject g = new GameObject("Box", typeof(RectTransform));
        g.transform.SetParent(parent, false);
        Image i = g.AddComponent<Image>();
        i.sprite = s;
        if (s != null && s.border != Vector4.zero) i.type = Image.Type.Sliced;
        i.color = c;
        i.raycastTarget = false;
        RectTransform r = i.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = corner;
        r.anchoredPosition = at;
        r.sizeDelta = size;
        return i;
    }

    public static Text Label(Transform parent, string s, int size, Color c, Vector2 corner, Vector2 at, TextAnchor side, bool big = false, float shadow = 2f)
    {
        GameObject g = new GameObject("Text", typeof(RectTransform));
        g.transform.SetParent(parent, false);
        Text t = g.AddComponent<Text>();
        t.font = big ? TitleFont : TextFont;
        t.fontSize = size;
        t.text = s;
        t.color = c;
        t.alignment = side;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        if (shadow > 0f) { Shadow o = g.AddComponent<Shadow>(); o.effectColor = new Color(0, 0, 0, 0.6f); o.effectDistance = new Vector2(shadow, -shadow); }
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = corner;
        r.anchoredPosition = at;
        r.sizeDelta = new Vector2(10, size * 1.2f);
        return t;
    }
}
