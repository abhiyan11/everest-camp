using System.Collections.Generic;
using UnityEngine;

/// Bare-handed fighting, the Nepali way: mukka (jab), ghussa (cross), kuhino (elbow) and laat (kick), and udne laat, the flying kick.
/// The moves are shared by the climber and the villagers who stand up to them.
public static class NamcheFight
{
    public enum Move { None, Mukka, Ghussa, Kuhino, Laat, UdneLaat }

    public class Style
    {
        public string name;
        public float time, land, power, reach, cost, step;            // seconds, when it lands (0 to 1), strength, metres, stamina, push forward
        public Vector3 at;                                            // where it lands, from the feet
    }

    static readonly Style[] styles =
    {
        null,
        new Style { name = "MUKKA", time = 0.34f, land = 0.40f, power = 1.0f, reach = 0.80f, cost = 0.020f, step = 1.1f, at = new Vector3(-0.03f, 1.42f, 0.62f) },
        new Style { name = "GHUSSA", time = 0.44f, land = 0.42f, power = 1.6f, reach = 0.85f, cost = 0.030f, step = 1.6f, at = new Vector3(0.03f, 1.40f, 0.66f) },
        new Style { name = "KUHINO", time = 0.46f, land = 0.44f, power = 2.1f, reach = 0.66f, cost = 0.035f, step = 2.2f, at = new Vector3(0.02f, 1.36f, 0.48f) },
        new Style { name = "LAAT", time = 0.66f, land = 0.46f, power = 3.0f, reach = 0.95f, cost = 0.055f, step = 0.8f, at = new Vector3(0.05f, 1.00f, 0.86f) },
        new Style { name = "UDNE LAAT", time = 0.62f, land = 0.42f, power = 4.2f, reach = 1.05f, cost = 0.080f, step = 3.6f, at = new Vector3(0.05f, 0.92f, 0.86f) },
    };

    public static Style Of(Move m) { return styles[(int)m]; }
    public static Move After(Move m) { return m == Move.None || m >= Move.Laat ? Move.Mukka : m + 1; }

    static readonly Collider[] hits = new Collider[24];
    static readonly HashSet<Object> done = new HashSet<Object>();

    /// Everything in front of the fist or foot takes the blow once. True when it landed on something.
    public static bool Land(Transform who, Move m, float strength, ParticleSystem dust)
    {
        Style s = Of(m);
        Vector3 at = who.TransformPoint(s.at), d = who.forward;
        float r = s.reach * 0.46f;
        int n = Physics.OverlapSphereNonAlloc(at, r, hits, ~(1 << NamchePlayer.WaterLayer), QueryTriggerInteraction.Ignore);
        done.Clear();
        bool landed = false;
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i];
            if (c == null || c.transform.IsChildOf(who)) continue;
            NamcheVillager v = c.GetComponentInParent<NamcheVillager>();
            NamchePlayer p = v == null ? c.GetComponentInParent<NamchePlayer>() : null;
            NamcheBreakable b = c.GetComponentInParent<NamcheBreakable>();
            NamcheTarget t = c.GetComponentInParent<NamcheTarget>();
            Object id = v != null ? v : p != null ? p : b != null ? b : t != null ? t : c.attachedRigidbody != null ? c.attachedRigidbody : (Object)c;
            if (!done.Add(id)) continue;
            Vector3 point = c is MeshCollider && !((MeshCollider)c).convex || c is TerrainCollider ? at : c.ClosestPoint(at);
            float power = s.power * strength;
            if (v != null) { if (v.Struck(who, d, power, m >= Move.Laat)) landed = true; }
            else if (p != null) { if (p.Struck(who.position, d, power)) landed = true; }
            else if (t != null) { t.Shot(point); landed = true; }
            else if (b != null && b.breaks && power > 1.5f) { b.Break(d * power * 2.2f); landed = true; }
            else if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)
            {
                Rigidbody rb = c.attachedRigidbody;                    // light things fly, heavy things only rock
                rb.AddForceAtPosition((d + Vector3.up * 0.28f) * (power * 26f), point, ForceMode.Impulse);
                landed = true;
            }
            else if (!(c is TerrainCollider) && !landed) { Puff(dust, point, -d, 3); landed = true; }
            if (v != null || p != null) Puff(dust, point, -d, 2);
        }
        if (landed) NamcheSounds.Play(m >= Move.Laat ? "Fist_Heavy" : "Fist", at, Mathf.Clamp01(0.55f + s.power * 0.12f), Random.Range(0.9f, 1.12f), 3f, 40f);
        return landed;
    }

    static void Puff(ParticleSystem dust, Vector3 at, Vector3 n, int count)
    {
        if (dust == null) return;
        ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            e.position = at;
            e.velocity = n * Random.Range(0.2f, 0.9f) + Random.insideUnitSphere * 0.5f;
            e.startSize = Random.Range(0.06f, 0.16f);
            e.startLifetime = Random.Range(0.2f, 0.45f);
            dust.Emit(e, 1);
        }
    }

    /// The thuds, made from numbers like the game's other knocks.
    public static void Sounds()
    {
        if (NamcheSounds.Clip("Fist") != null) return;
        NamcheSounds.Add(NamcheBreakable.Thud("Fist", 0.16f, 105f, 0.35f, 21));
        NamcheSounds.Add(NamcheBreakable.Thud("Fist_Heavy", 0.26f, 68f, 0.5f, 22));
    }
}
