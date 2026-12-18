using System.Collections.Generic;
using UnityEngine;

/// Lets the climber go limp in a crash: ten jointed body parts that tumble, hit things and come to rest.
public class NamcheRagdoll : MonoBehaviour
{
    class Limb { public Transform bone; public Rigidbody rb; public Collider col; public Vector3 rest; }

    readonly List<Limb> limbs = new List<Limb>();
    public bool Active { get; private set; }
    public Rigidbody Hips { get { return limbs.Count > 0 ? limbs[0].rb : null; } }

    /// Must run while the skeleton is still in its T-pose, because the joints measure their limits from there.
    public void Build(System.Func<string, Transform> bone)
    {
        if (limbs.Count > 0) return;
        Limb hips = Add(bone("Hips"), bone("Spine"), 0.15f, 20f, null);
        Limb chest = Add(bone("Chest"), bone("Neck"), 0.19f, 28f, hips);
        Joint(chest, hips, Vector3.right, Vector3.forward, -25f, 35f, 20f);
        Limb head = Add(bone("Head"), null, 0.12f, 5f, chest);
        Joint(head, chest, Vector3.right, Vector3.forward, -40f, 30f, 25f);
        foreach (string s in new[] { "L", "R" })
        {
            Limb up = Add(bone("UpperArm" + s), bone("LowerArm" + s), 0.06f, 3f, chest), low = Add(bone("LowerArm" + s), bone("Hand" + s), 0.05f, 2.5f, up);
            Joint(up, chest, Vector3.up, Vector3.forward, -70f, 70f, 60f);
            Joint(low, up, Vector3.up, Vector3.forward, s == "L" ? -5f : -120f, s == "L" ? 120f : 5f, 5f);
            Limb thigh = Add(bone("Thigh" + s), bone("Shin" + s), 0.085f, 9f, hips), shin = Add(bone("Shin" + s), bone("Foot" + s), 0.065f, 6f, thigh);
            Joint(thigh, hips, Vector3.right, Vector3.forward, -30f, 80f, 30f);
            Joint(shin, thigh, Vector3.right, Vector3.forward, -110f, 2f, 4f);
        }
        for (int i = 0; i < limbs.Count; i++)
            for (int j = i + 1; j < limbs.Count; j++) Physics.IgnoreCollision(limbs[i].col, limbs[j].col, true);
        Set(false);
    }

    Limb Add(Transform bone, Transform next, float radius, float mass, Limb parent)
    {
        Limb l = new Limb();
        l.bone = bone;
        l.rest = bone.localPosition;
        Vector3 a = bone.position, b = next != null ? next.position : a + transform.up * 0.22f;
        GameObject g = new GameObject(bone.name + " collider");                       // its own object, so the capsule can point along the limb
        g.layer = NamchePlayer.ActorLayer;
        g.transform.SetParent(bone, false);
        g.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, b - a));
        Vector3 k = bone.lossyScale;
        g.transform.localScale = new Vector3(1f / k.x, 1f / k.y, 1f / k.z);
        CapsuleCollider c = g.AddComponent<CapsuleCollider>();
        c.radius = radius;
        c.height = Mathf.Max((b - a).magnitude + radius, radius * 2f);
        PhysicsMaterial m = new PhysicsMaterial("Body");
        m.dynamicFriction = m.staticFriction = 0.6f;
        m.bounciness = 0.05f;
        c.sharedMaterial = m;
        l.col = c;
        l.rb = bone.gameObject.AddComponent<Rigidbody>();
        l.rb.mass = mass;
        l.rb.isKinematic = true;
        l.rb.maxDepenetrationVelocity = 4f;
        l.rb.maxAngularVelocity = 14f;
        l.rb.solverIterations = 12;
        l.rb.solverVelocityIterations = 4;
        limbs.Add(l);
        return l;
    }

    void Joint(Limb l, Limb to, Vector3 axis, Vector3 swing, float low, float high, float side)
    {
        CharacterJoint j = l.bone.gameObject.AddComponent<CharacterJoint>();
        j.connectedBody = to.rb;
        j.axis = l.bone.InverseTransformDirection(transform.TransformDirection(axis));
        j.swingAxis = l.bone.InverseTransformDirection(transform.TransformDirection(swing));
        j.lowTwistLimit = new SoftJointLimit { limit = low };
        j.highTwistLimit = new SoftJointLimit { limit = high };
        j.swing1Limit = new SoftJointLimit { limit = side };
        j.swing2Limit = new SoftJointLimit { limit = Mathf.Min(side, 12f) };
        j.enableProjection = true;
        j.enablePreprocessing = false;
    }

    void Set(bool on)
    {
        Active = on;
        foreach (Limb l in limbs)
        {
            l.col.enabled = on;
            l.rb.isKinematic = !on;
            l.rb.interpolation = on ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            l.rb.collisionDetectionMode = on ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
        }
    }

    public void Ignore(Collider[] others)
    {
        foreach (Limb l in limbs) foreach (Collider c in others) if (c != null) Physics.IgnoreCollision(l.col, c, true);
    }

    /// Goes limp, flying at this speed. spin: turns per second, roughly, around a world axis.
    public void Go(Vector3 velocity, Vector3 spin)
    {
        Set(true);
        Vector3 mid = Hips.worldCenterOfMass;
        foreach (Limb l in limbs)
        {
            Vector3 v = velocity + Vector3.Cross(spin, l.rb.worldCenterOfMass - mid) + Random.insideUnitSphere * 0.4f;
#if UNITY_6000_0_OR_NEWER
            l.rb.linearVelocity = v;
            l.rb.linearDamping = 0.08f;
            l.rb.angularDamping = 0.6f;
#else
            l.rb.velocity = v;
            l.rb.drag = 0.08f;
            l.rb.angularDrag = 0.6f;
#endif
            l.rb.angularVelocity = spin * 0.6f;
        }
    }

    /// Water holds the body up and slows it down.
    void FixedUpdate()
    {
        if (!Active) return;
        float y;
        if (!NamchePlayer.Water(Hips.position, out y)) return;
        foreach (Limb l in limbs)
        {
            float depth = y - l.rb.worldCenterOfMass.y;
            if (depth < 0f) continue;
            l.rb.AddForce(Vector3.up * (Mathf.Clamp01(depth * 3f) * 12.5f) - l.rb.GetPointVelocity(l.rb.worldCenterOfMass) * 2.5f, ForceMode.Acceleration);
        }
    }

    public void Stop()
    {
        Set(false);
        for (int i = 1; i < limbs.Count; i++) limbs[i].bone.localPosition = limbs[i].rest;       // the joints give a little; put every limb back to its real length
    }
    public float Speed { get { return Active ? Hips.GetPointVelocity(Hips.worldCenterOfMass).magnitude : 0f; } }
}
