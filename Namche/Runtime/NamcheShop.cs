using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// The counter of a shop: a list of things to buy, for the mouse, the keyboard or a gamepad. The game waits while it is open.
[DefaultExecutionOrder(-50)]
public class NamcheShop : MonoBehaviour
{
    public static bool Open { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Forget() { Open = false; me = null; }

    class Item { public string name, note; public Func<string> price; public Action buy, look; public Text label, cost; public Image back; }

    public static readonly string[] JacketNames = { "Summit red", "Glacier blue", "Monastery maroon", "Marigold", "Pine green", "Yak black", "Snow white", "Rhododendron pink", "Snow camouflage", "Forest camouflage", "Desert camouflage" };
    static readonly Color[] JacketColors = { Color.white, new Color(0.10f, 0.34f, 0.80f), new Color(0.44f, 0.08f, 0.13f), new Color(1f, 0.62f, 0.07f), new Color(0.10f, 0.40f, 0.22f), new Color(0.13f, 0.13f, 0.15f), new Color(1f, 1f, 1f), new Color(0.95f, 0.22f, 0.45f), new Color(1.1f, 1.13f, 1.2f), new Color(0.48f, 0.58f, 0.32f), new Color(0.92f, 0.74f, 0.50f) };
    static readonly int[] JacketPrices = { 0, 600, 700, 650, 600, 800, 750, 700, 1200, 1200, 1100 };

    static NamcheShop me;
    NamchePlayer player;
    NamcheArms arms;
    GameObject screen;
    Transform list;
    Text title, below, purse;
    readonly List<Item> items = new List<Item>();
    int at;
    Vector2 lastPointer;

    void Awake() { me = this; player = GetComponent<NamchePlayer>(); arms = GetComponent<NamcheArms>(); }
    void Start() { Wear(NamchePurse.Jacket); }
    void OnDestroy() { if (Open) { Open = false; Time.timeScale = 1f; } arms.jacket.SetTexture("_BaseMap", arms.jacketFirst); arms.jacket.SetColor("_BaseColor", Color.white); }

    public static void Show(string kind, NamchePlayer p) { if (me != null && !Open) me.Begin(kind); }

    void Wear(int n)
    {
        if (arms == null || arms.jacket == null) return;
        n = Mathf.Clamp(n, 0, JacketColors.Length - 1);
        arms.jacket.SetTexture("_BaseMap", n == 0 ? arms.jacketFirst : n < 8 ? arms.jacketPlain : arms.jacketCamo);
        arms.jacket.SetColor("_BaseColor", JacketColors[n]);
    }

    void Begin(string kind)
    {
        Open = true;
        Time.timeScale = 0f;
        NamchePlayer.Lock(false);
        NamcheSounds.UI("UI_Start", 0.4f);
        if (screen == null) Make();
        foreach (Transform t in list) Destroy(t.gameObject);
        items.Clear();
        at = 0;
        below.text = "";
        if (kind == "ClothShop")
        {
            title.text = "HIMAL CLOTH HOUSE";
            for (int i = 0; i < JacketNames.Length; i++)
            {
                int n = i;
                Add(JacketNames[n], n < 8 ? "Down jacket, sewn in Namche" : "Down jacket with a hunter's pattern", () => NamchePurse.Jacket == n ? "wearing" : (NamchePurse.Jackets >> n & 1) == 1 ? "wear" : "Rs " + JacketPrices[n],
                    () => { if ((NamchePurse.Jackets >> n & 1) == 0) { if (!Pay(JacketPrices[n])) return; NamchePurse.Jackets |= 1 << n; } NamchePurse.Jacket = n; below.text = "It suits you."; NamcheSounds.Any("Cloth", 2, player.transform.position, 1f); }, () => Wear(n));
            }
        }
        else if (kind == "ArmsShop")
        {
            title.text = "KHUKURI & ARMS";
            for (int i = NamcheArms.All.Length - 1; i >= 0; i--)
            {
                int n = i;
                NamcheArms.Weapon w = NamcheArms.All[n];
                Add(w.name, w.note, () => (NamchePurse.Guns >> n & 1) == 1 ? "owned" : "Rs " + w.price, () =>
                {
                    if ((NamchePurse.Guns >> n & 1) == 1) { below.text = "You already have it. Press X in the game to take it in your hand."; return; }
                    if (!Pay(w.price)) return;
                    NamchePurse.Guns |= 1 << n;
                    if (!w.blade) NamchePurse.Ammo[n] += w.pack;
                    arms.Take(n);
                    NamcheSounds.UI("Gun_Reload", 0.7f);
                    below.text = !w.blade ? "Yours, with " + w.pack + " " + w.rounds + "." : "Yours. Keep it sharp.";
                });
            }
            for (int i = 0; i < NamcheArms.All.Length; i++)
            {
                int n = i;
                NamcheArms.Weapon w = NamcheArms.All[n];
                if (w.blade) continue;
                Add(char.ToUpperInvariant(w.rounds[0]) + w.rounds.Substring(1) + " x " + w.pack, "For the " + w.name, () => "Rs " + w.packPrice, () => { if (!Pay(w.packPrice)) return; NamchePurse.Ammo[n] += w.pack; below.text = "You have " + NamchePurse.Ammo[n] + " " + w.rounds + "."; });
            }
        }
        else
        {
            title.text = "SHERPA TEA HOUSE";
            Add("Butter tea", "Warms you up. Brings back your breath", () => "Rs 40", () => { if (Pay(40)) { player.Rest(0.15f, 1f); below.text = "Hot and salty."; } });
            Add("Steamed momo", "Dumplings with chilli. Heals half your wounds", () => "Rs 120", () => { if (Pay(120)) { player.Rest(0.5f, 0.6f); below.text = "Delicious."; } });
            Add("Dal bhat", "Power for 24 hours. Heals everything", () => "Rs 220", () => { if (Pay(220)) { player.Rest(1f, 1f); below.text = "You feel like new."; } });
        }
        Add("Leave", "", () => "Esc", Close);
        screen.SetActive(true);
        Refresh();
    }

    bool Pay(int rs)
    {
        if (NamchePurse.Money < rs) { below.text = "Not enough money. Hit the targets or search the chests in the houses."; NamcheSounds.UI("UI_Back", 0.6f); return false; }
        NamchePurse.Money -= rs;
        NamcheSounds.UI("Coins", 0.8f);
        return true;
    }

    void Add(string name, string note, Func<string> price, Action buy, Action look = null)
    {
        Item i = new Item { name = name, note = note, price = price, buy = buy, look = look };
        Vector2 tl = new Vector2(0, 1);
        float y = -items.Count * 58f;
        i.back = NamcheUI.Box(list, Color.clear, tl, new Vector2(0, y), new Vector2(680, 54), NamcheUI.Bar);
        i.label = NamcheUI.Label(i.back.transform, name, 27, Color.white, new Vector2(0, 0.5f), new Vector2(22, note == "" ? 0 : 10), TextAnchor.MiddleLeft);
        if (note != "") NamcheUI.Label(i.back.transform, note, 16, NamcheUI.Soft, new Vector2(0, 0.5f), new Vector2(22, -15), TextAnchor.MiddleLeft, false, 1f);
        i.cost = NamcheUI.Label(i.back.transform, "", 25, NamcheUI.Gold, new Vector2(1, 0.5f), new Vector2(-22, 0), TextAnchor.MiddleRight);
        items.Add(i);
    }

    void Make()
    {
        screen = new GameObject("Shop");
        NamcheUI.Screen(screen, 40);
        NamcheUI.Stretch(NamcheUI.Box(screen.transform, new Color(0, 0, 0, 0.62f), Vector2.zero, Vector2.zero, Vector2.zero, NamcheUI.Fade).rectTransform);
        Vector2 tl = new Vector2(0, 1);
        title = NamcheUI.Label(screen.transform, "", 62, NamcheUI.Gold, tl, new Vector2(100, -70), TextAnchor.MiddleLeft, true);
        purse = NamcheUI.Label(screen.transform, "", 30, Color.white, tl, new Vector2(102, -146), TextAnchor.MiddleLeft);
        RectTransform g = NamcheUI.Group("Items", screen.transform);
        g.offsetMin = new Vector2(90, 0);
        g.offsetMax = new Vector2(0, -205);
        list = g;
        below = NamcheUI.Label(screen.transform, "", 25, Color.white, Vector2.zero, new Vector2(102, 78), TextAnchor.MiddleLeft);
        NamcheUI.Label(screen.transform, "W S  choose     ENTER or click  buy     ESC  leave", 18, NamcheUI.Soft, Vector2.zero, new Vector2(102, 36), TextAnchor.MiddleLeft);
    }

    void Refresh()
    {
        purse.text = "You have Rs " + NamchePurse.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        for (int i = 0; i < items.Count; i++)
        {
            items[i].back.color = i == at ? new Color(1f, 0.76f, 0.3f, 0.24f) : new Color(0, 0, 0, 0.38f);
            items[i].cost.text = items[i].price();
        }
        if (items[at].look != null) items[at].look(); else if (title.text == "HIMAL CLOTH HOUSE") Wear(NamchePurse.Jacket);
    }

    void Update()
    {
        if (!Open) return;
        int was = at;
        at = (at + NamcheInput.StepY + items.Count) % items.Count;
        Vector2 p = NamcheInput.Pointer;
        bool over = false;
        for (int i = 0; i < items.Count; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(items[i].back.rectTransform, p)) { over = true; if ((p - lastPointer).sqrMagnitude > 1f) at = i; }
        lastPointer = p;
        if (at != was) { NamcheSounds.UI("UI_Move", 0.4f); Refresh(); }
        if (NamcheInput.Back) Close();
        else if (NamcheInput.Enter || (over && NamcheInput.Click)) { items[at].buy(); if (Open) { NamchePurse.Save(); Refresh(); } }
    }

    /// For tests: buys the item with this number.
    public static void Buy(int n) { if (Open && n < me.items.Count) { me.at = n; me.items[n].buy(); if (Open) me.Refresh(); } }
    public static void Leave() { if (Open) me.Close(); }

    void Close()
    {
        Open = false;
        Wear(NamchePurse.Jacket);
        NamchePurse.Save();
        screen.SetActive(false);
        Time.timeScale = 1f;
        if (!NamcheInput.Scripted) NamchePlayer.Lock(true);
        NamcheInput.Swallow();
        NamcheArms.Wait();
        NamcheSounds.UI("UI_Back", 0.5f);
    }
}
