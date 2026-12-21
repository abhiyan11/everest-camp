using UnityEngine;

/// The light on the control tower: a green and a white flash in turn, bright at night and in bad weather.
public class NamcheBeacon : MonoBehaviour
{
    public Renderer bulb;
    MaterialPropertyBlock block;
    static readonly int Glow = Shader.PropertyToID("_EmissionColor");

    void Update()
    {
        if (bulb == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        NamcheWeather w = NamcheWeather.Main;
        float need = Mathf.Clamp01(NamcheSky.Night * 1.5f + (w == null ? 0f : w.Mist + w.Fall)), t = Mathf.Repeat(Time.time, 4f);
        Color c = t < 0.35f ? new Color(0.2f, 4f, 1.2f) : t > 2f && t < 2.35f ? new Color(4f, 4f, 3.6f) : Color.black;
        block.SetColor(Glow, c * (0.3f + 2f * need));
        bulb.SetPropertyBlock(block);
    }
}
