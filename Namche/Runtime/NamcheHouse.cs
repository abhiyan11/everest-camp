using UnityEngine;
using UnityEngine.Rendering;

/// A house you can enter. The furnished room is switched on only while the door is open or the climber is inside, so shut houses cost nothing.
public class NamcheHouse : MonoBehaviour
{
    public GameObject room;
    public Transform leaf, drum;
    public Collider leafSolid;
    public Vector3 half = new Vector3(3f, 2f, 4f);           // of the room, around its middle
    public Light[] fires = new Light[0];
    [Range(0f, 1f)] public float daylight = 0.42f;           // how much of the sky's light comes in through the windows

    static NamchePlayer player;
    float angle, want, check, spin, turn, shade;
    float[] bright;
    bool inside, lit;
    public bool IsOpen { get { return want > 0f; } }

    public void Use()
    {
        want = want > 0f ? 0f : 104f;
        NamcheSounds.Play("House_Door", leaf.position, 0.55f, want > 0f ? 1f : 1.12f, 3f, 30f);
        if (want > 0f) Show(true);
    }

    public void Spin() { spin = 420f; }

    void Update()
    {
        if (Time.time > check)
        {
            check = Time.time + 0.2f + Random.value * 0.05f;
            if (player == null) player = FindAnyObjectByType<NamchePlayer>();
            if (player == null) return;
            Vector3 p = transform.InverseTransformPoint(player.transform.position);
            inside = Mathf.Abs(p.x) < half.x && Mathf.Abs(p.z) < half.z && p.y > 0f && p.y < half.y * 2f;
            if (want > 0f && !inside && (player.transform.position - transform.position).sqrMagnitude > 45f * 45f) want = 0f;
            bool show = inside || want > 0f || angle > 0f;
            if (show != room.activeSelf) Show(show);
        }
        if (angle != want)
        {
            angle = Mathf.MoveTowards(angle, want, Time.deltaTime * 150f);
            leaf.localRotation = Quaternion.Euler(0f, -angle, 0f);
            leafSolid.enabled = angle == want;               // never pushes the climber through a wall
            if (angle == 0f) NamcheSounds.Play("Knock", leaf.position, 0.5f, 0.7f);
        }
        if (!room.activeSelf) return;
        if (Time.time > shade) Shade();                       // the light through the windows follows the hour
        for (int i = 0; i < fires.Length; i++) fires[i].intensity = bright[i] * (0.72f + 0.56f * Mathf.PerlinNoise(Time.time * 5.5f, i * 7.3f));
        if (drum != null && spin > 1f)
        {
            turn += spin * Time.deltaTime;
            spin *= Mathf.Exp(-0.45f * Time.deltaTime);
            drum.localRotation = Quaternion.Euler(0f, turn, 0f);
        }
    }

    void Show(bool on)
    {
        roomRenderers = null;
        room.SetActive(on);
        if (!on) return;
        if (!lit)
        {
            lit = true;
            bright = new float[fires.Length];
            for (int i = 0; i < fires.Length; i++) bright[i] = fires[i].intensity;
        }
        Shade();
    }

    private Renderer[] roomRenderers;
    private MaterialPropertyBlock skyBlock;
    private static readonly int[] ShA = { Shader.PropertyToID("unity_SHAr"), Shader.PropertyToID("unity_SHAg"), Shader.PropertyToID("unity_SHAb") };
    private static readonly int[] ShB = { Shader.PropertyToID("unity_SHBr"), Shader.PropertyToID("unity_SHBg"), Shader.PropertyToID("unity_SHBb") };

    void Shade()
    {
        shade = Time.time + 3f;
        // indoors only part of the sky's light arrives
        SphericalHarmonicsL2 sh = RenderSettings.ambientProbe * (daylight * Mathf.Lerp(1f,.72f,NamcheSky.Night));
        if (skyBlock == null) skyBlock = new MaterialPropertyBlock();
        MaterialPropertyBlock b = skyBlock;
        for (int i = 0; i < 3; i++)
        {
            b.SetVector(ShA[i], new Vector4(sh[i, 3], sh[i, 1], sh[i, 2], sh[i, 0] - sh[i, 6]));
            b.SetVector(ShB[i], new Vector4(sh[i, 4], sh[i, 5], sh[i, 6] * 3f, sh[i, 7]));
        }
        b.SetVector("unity_SHC", new Vector4(sh[0, 8], sh[1, 8], sh[2, 8], 1f));
        if (roomRenderers == null) roomRenderers = room.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in roomRenderers)
        {
            if (r == null) continue;
            r.lightProbeUsage = LightProbeUsage.CustomProvided;
            r.SetPropertyBlock(b);
        }
    }
}
