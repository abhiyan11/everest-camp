using System.Collections.Generic;
using UnityEngine;

/// Something the climber can use with E inside or at a house: a door, a chest, hot tea, an altar, a prayer wheel or a shop counter.
public class NamcheUse : MonoBehaviour
{
    static readonly List<NamcheUse> all = new List<NamcheUse>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Forget() { all.Clear(); }

    public string kind = "Door";
    public float reach = 1.3f;
    public NamcheHouse house;
    float ready;                                             // when it can be used again
    bool empty;

    void OnEnable() { all.Add(this); }
    void OnDisable() { all.Remove(this); }

    /// Shows the prompt for the nearest thing and uses it when E is pressed. True when E was used up.
    public static bool Try(NamchePlayer p)
    {
        if (NamcheShop.Open) return true;
        NamcheUse best = null;
        float least = float.MaxValue;
        Vector3 at = p.transform.position + Vector3.up, look = p.cam != null ? Vector3.ProjectOnPlane(p.cam.transform.forward, Vector3.up).normalized : p.transform.forward;
        foreach (NamcheUse u in all)
        {
            Vector3 d = u.transform.position - at;
            if (Mathf.Abs(d.y) > 1.5f) continue;
            d.y = 0f;
            float far = d.magnitude;
            if (far > u.reach + 0.35f || u.Words() == null) continue;
            far -= 0.7f * Vector3.Dot(look, d / Mathf.Max(far, 0.1f));
            if (far < least) { least = far; best = u; }
        }
        if (best == null) return false;
        p.prompt = best.Words();
        if (!NamcheInput.Use) return false;
        best.Do(p);
        return true;
    }

    string Words()
    {
        switch (kind)
        {
            case "Door": return house.IsOpen ? "E  close the door" : "E  open the door";
            case "Chest": return empty ? null : "E  open the chest";
            case "Tea": return Time.time < ready ? null : "E  drink butter tea";
            case "Altar": return Time.time < ready ? null : "E  make an offering";
            case "Wheel": return "E  turn the prayer wheel";
            case "Talk": { NamcheVillager v = GetComponentInParent<NamcheVillager>(); return v == null || v.Talking ? null : "E  talk"; }
            case "ClothShop": return "E  look at the clothes";
            case "ArmsShop": return "E  look at the weapons";
            case "TeaShop": return "E  order food and tea";
        }
        return null;
    }

    void Do(NamchePlayer p)
    {
        switch (kind)
        {
            case "Door": house.Use(); break;
            case "Talk": GetComponentInParent<NamcheVillager>().Talk(); break;
            case "Chest":
                empty = true;
                int found = Random.Range(3, 13) * 50, type = Random.Range(0, 3), rounds = Random.Range(4, 11);
                NamchePurse.Money += found;
                NamchePurse.Ammo[type] += rounds;
                NamchePurse.Save();
                NamcheSounds.Play("Knock", transform.position, 0.5f, 0.8f);
                NamcheSounds.UI("Coins", 0.8f);
                NamcheArms.Say("Found Rs " + found + " and " + rounds + " " + NamcheArms.All[type].rounds);
                break;
            case "Tea":
                ready = Time.time + 90f;
                p.Rest(0.35f, 1f);
                NamcheSounds.Any("Water", 3, transform.position, 0.35f);
                NamcheArms.Say("Hot butter tea. You feel stronger.");
                break;
            case "Altar":
                ready = Time.time + 120f;
                p.Rest(1f, 0.3f);
                NamcheSounds.Play("Bell", transform.position, 0.6f, 1.1f);
                NamcheArms.Say("Om mani padme hum. Your wounds heal.");
                break;
            case "Wheel":
                house.Spin();
                NamcheSounds.Play("Bell", transform.position, 0.4f, 1.5f);
                break;
            default: NamcheShop.Show(kind, p); break;
        }
    }
}

/// Money, ammunition and what has been bought. Kept between games.
public static class NamchePurse
{
    public static int Money = 2500, Jacket, Guns;            // Guns: one bit for every weapon
    public static int Jackets = 1;                           // one bit for every jacket
    public static readonly int[] Ammo = new int[NamcheArms.All.Length];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Load()
    {
        Money = PlayerPrefs.GetInt("ec_money", 2500);
        Jacket = PlayerPrefs.GetInt("ec_jacket", 0);
        Jackets = PlayerPrefs.GetInt("ec_jackets", 1) | 1;
        Guns = PlayerPrefs.GetInt("ec_guns", 0);
        for (int i = 0; i < Ammo.Length; i++) Ammo[i] = PlayerPrefs.GetInt("ec_ammo" + i, 0);
    }

    public static void Save()
    {
        if (NamcheInput.Scripted) return;                    // a test must not spend the player's money
        PlayerPrefs.SetInt("ec_money", Money);
        PlayerPrefs.SetInt("ec_jacket", Jacket);
        PlayerPrefs.SetInt("ec_jackets", Jackets);
        PlayerPrefs.SetInt("ec_guns", Guns);
        for (int i = 0; i < Ammo.Length; i++) PlayerPrefs.SetInt("ec_ammo" + i, Ammo[i]);
        PlayerPrefs.Save();
    }
}
