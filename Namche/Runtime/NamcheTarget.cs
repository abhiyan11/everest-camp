using UnityEngine;

/// A shooting target: pays for good shots, falls over, and stands up again.
public class NamcheTarget : MonoBehaviour
{
    public Vector3 middle = new Vector3(0f, 1.35f, 0f);
    float up, tilt;

    public void Shot(Vector3 at)
    {
        if (tilt > 5f) return;
        Vector3 d = transform.InverseTransformPoint(at) - middle;
        float off = new Vector2(d.x, d.y).magnitude;
        int pay = off < 0.09f ? 100 : off < 0.18f ? 60 : off < 0.32f ? 30 : 15;
        NamchePurse.Money += pay;
        NamchePurse.Save();
        NamcheSounds.UI("Coins", 0.6f);
        NamcheArms.Say((pay == 100 ? "BULLSEYE!  " : "Hit!  ") + "Rs " + pay);
        up = Time.time + 4f;
    }

    void Update()
    {
        float want = Time.time < up ? 82f : 0f;
        if (tilt == want) return;
        tilt = Mathf.MoveTowards(tilt, want, Time.deltaTime * (want > 0f ? 420f : 90f));
        transform.rotation = Quaternion.Euler(-tilt, transform.eulerAngles.y, 0f);
    }
}
