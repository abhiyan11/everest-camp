using UnityEngine;

/// Grass, flowers and bushes bend away from the climber and the vehicles, stay pressed down in their tracks, and swing back up.
/// Young trees lean over when something drives through them (see NamcheInstances).
public class NamcheGrass : MonoBehaviour
{
    public NamchePlayer player;
    const int Most = 16, Trail = 12;
    static readonly int At = Shader.PropertyToID("_NamcheTouch"), How = Shader.PropertyToID("_NamchePress"), Count = Shader.PropertyToID("_NamcheTouches");
    readonly Vector4[] at = new Vector4[Most];
    readonly float[] press = new float[Most];
    readonly Vector4[] trail = new Vector4[Trail];
    readonly float[] born = new float[Trail];
    int next;
    Vector3 last;

    /// Who pushes: position and, in w, how wide. Read by the trees.
    public static readonly Vector4[] Pushers = new Vector4[3];
    public static int Pushing;

    void OnDisable() { Pushing = 0; Shader.SetGlobalFloat(Count, 0f); }
    void Awake() { for (int i = 0; i < Trail; i++) born[i] = -99f; }

    void LateUpdate()
    {
        if (player == null || Time.timeScale == 0f) return;
        int n = 0;
        NamcheRide r = player.riding != null ? player.riding : player.Last;
        bool near = r != null && (r.transform.position - player.transform.position).sqrMagnitude < 900f;
        Vector3 me = player.Down ? player.body.ragdoll.Hips.position - Vector3.up * 0.2f : player.transform.position;
        if (player.riding == null) Add(ref n, me, player.Down ? 0.9f : 0.55f, 0.75f);
        if (near)
        {
            Transform t = r.transform;
            if (r.isCar) { Add(ref n, t.TransformPoint(0, 0, 1.15f), 1.5f, 1f); Add(ref n, t.TransformPoint(0, 0, -1.15f), 1.5f, 1f); }
            else Add(ref n, t.position, 0.75f, 0.9f);
        }
        Pushing = n;
        bool car = player.riding != null && player.riding.isCar;
        if ((me - last).sqrMagnitude > (car ? 2.2f : 0.5f))                          // a new piece of track behind
        {
            if ((me - last).sqrMagnitude < 100f) { trail[next] = new Vector4(last.x, last.y, last.z, car ? 1.35f : player.riding != null ? 0.6f : 0.45f); born[next] = Time.time; next = (next + 1) % Trail; }
            last = me;
        }
        for (int i = 0; i < Trail && n < Most; i++)
        {
            float age = Time.time - born[i];
            if (age > 4.5f) continue;
            at[n] = trail[i];
            press[n++] = Mathf.Exp(-age * 0.9f) * (0.82f + 0.18f * Mathf.Cos(age * 7f)) * Mathf.Clamp01((4.5f - age) * 2f);      // rises, overshoots a little, settles
        }
        Shader.SetGlobalVectorArray(At, at);
        Shader.SetGlobalFloatArray(How, press);
        Shader.SetGlobalFloat(Count, n);
    }

    void Add(ref int n, Vector3 p, float wide, float strong)
    {
        at[n] = new Vector4(p.x, p.y, p.z, wide);
        press[n] = strong;
        Pushers[n] = at[n];
        n++;
    }
}
