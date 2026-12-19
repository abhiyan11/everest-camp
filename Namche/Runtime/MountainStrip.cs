using UnityEngine;

// Place at runway midpoint with local +Z pointing uphill and no pitch or roll.
public sealed class MountainStrip : MonoBehaviour
{
    [SerializeField] private string station = "Khumbu";
    [SerializeField, Min(240)] private float length = 500f;
    [SerializeField, Range(0,.18f)] private float grade = .082f;
    [SerializeField] private Transform stand;
    [SerializeField] private Transform gate;
    public string Station => station;
    public bool Ready => stand != null && gate != null && length >= 240f;
    public Vector3 Gate => gate.position;
    public Pose Stand => new Pose(stand.position,stand.rotation);
    public float Half => length * .5f;
    public Quaternion Heading => Quaternion.Euler(0,transform.eulerAngles.y,0);
    public Vector3 Forward => Heading * Vector3.forward;
    public Vector3 Right => Heading * Vector3.right;
    public Vector3 Point(float s) => transform.position + Forward * s + Vector3.up * (s * grade);
    public Quaternion Facing(bool up) => Heading * Quaternion.Euler((up ? -1 : 1) * Mathf.Atan(grade) * Mathf.Rad2Deg, up ? 0 : 180, 0);
    public float Crest => Half - 18f;
    public float Touch => -Half + 38f;
    public float Lift => -Half + 25f;

    public void Configure(float metres, float slope, Transform parking, Transform boarding)
    {
        length = metres;
        grade = slope;
        stand = parking;
        gate = boarding;
    }

    public bool Occupied(Vector3 at)
    {
        float s = Vector3.Dot(at - transform.position,Forward);
        return Mathf.Abs(s) < Half + 5 && Mathf.Abs(Vector3.Dot(at - transform.position,Right)) < 13
            && Mathf.Abs(at.y - Point(s).y) < 5;
    }

    public static float Rollout(float u) => 1f - (1f - u) * (1f - u);
    public Vector3 Final(float u)
    {
        float remaining = 1 - u;
        return Point(Touch) - Forward * (1200f * remaining) + Vector3.up * (190f * remaining);
    }
    public Vector3 Climb(float u) => Point(Lift) - Forward * (960f * u) + Vector3.up * (205f * u);
}
