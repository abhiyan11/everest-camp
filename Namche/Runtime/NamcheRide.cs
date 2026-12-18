using System.Collections.Generic;
using UnityEngine;

/// What the climber can get on or into: the trail bikes, the hill 4x4 and the pickup.
[RequireComponent(typeof(Rigidbody))]
public abstract class NamcheRide : MonoBehaviour
{
    public static readonly List<NamcheRide> All = new List<NamcheRide>();

    public string rideName = "bike";
    public bool isCar;
    public float camDistance = 4.3f, camHeight = 1.25f;
    public float exitSide = -1f, exitAt = 0.95f, reach = 2.6f, mountTime = 1.05f;
    public Vector3 doorAt;                                           // where to stand, in the vehicle's own space

    public abstract float Speed { get; }
    public abstract bool Fallen { get; }
    public abstract float Health { get; }
    public abstract bool Grounded { get; }
    /// 0 = idling, 1 = flat out; and the gear shown on the dial.
    public abstract float Revs { get; }
    public abstract int Gear { get; }
    public abstract void Board(NamchePlayer p);
    public abstract void Leave();
    public abstract void Hold(bool on);
    public abstract void Place(Vector3 p, Quaternion q);
    public abstract void PutUpright();

    protected virtual void OnEnable() { All.Add(this); }
    protected virtual void OnDisable() { All.Remove(this); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { All.Clear(); }

    public bool Near(Vector3 p) { return (transform.TransformPoint(doorAt) - p).sqrMagnitude < reach * reach; }
}
