// Shared air between the camera and what it sees: thin haze that thickens in the valleys, blue distance, and the glow around the sun.
// NamcheSky fills these values every frame; the full-screen pass uses them for solid things, the water shader for itself.
#ifndef NAMCHE_ATMOSPHERE_INCLUDED
#define NAMCHE_ATMOSPHERE_INCLUDED

float4 _NamcheFogColor;      // rgb: haze lit by the sky, a: 1 while the air is switched on
float4 _NamcheFogParams;     // x: thickness per metre at the base height, y: thinning per metre upwards, z: base height, w: thickest it gets
float4 _NamcheSunDir;        // xyz: towards the sun (or moon at night), w: how strongly it glows through the haze
float4 _NamcheSunGlow;       // rgb: colour of that glow
float4 _NamcheMist;          // x: amount of ground mist, y: top of the mist above the valley floor, z: valley floor height

// how much of the far colour is replaced by haze, from the camera to a point
float NamcheHaze(float3 camWS, float3 posWS, out float3 dir)
{
    float3 d = posWS - camWS;
    float dist = max(length(d), 0.001);
    dir = d / dist;
    float k = max(_NamcheFogParams.y, 1e-6);
    float h0 = camWS.y - _NamcheFogParams.z;
    float base = _NamcheFogParams.x * exp(-k * max(h0, -600));
    float ky = k * d.y;
    float along = abs(ky) > 1e-4 ? (1 - exp(-ky)) / ky : 1;            // the haze thins with height along the way
    float depth = base * dist * along;
    // low mist that sits in the valleys: only counts for the part of the way below its top
    float top = _NamcheMist.z + _NamcheMist.y;
    float lowA = saturate((top - camWS.y) / max(_NamcheMist.y, 1)), lowB = saturate((top - posWS.y) / max(_NamcheMist.y, 1));
    depth += _NamcheMist.x * 0.004 * dist * (lowA + lowB) * 0.5;
    return min(1 - exp(-depth), _NamcheFogParams.w);
}

half3 NamcheAirScaled(half3 colour, float3 camWS, float3 posWS, float scale)
{
    if (_NamcheFogColor.a < 0.5) return colour;
    float3 dir;
    float t = NamcheHaze(camWS, posWS, dir) * scale;
    float c = saturate(dot(dir, _NamcheSunDir.xyz));
    float mie = (pow(c, 6) * 0.45 + pow(c, 40) * 1.4) * _NamcheSunDir.w;   // forward scattering: a bright halo towards the sun
    half3 haze = _NamcheFogColor.rgb + _NamcheSunGlow.rgb * mie;
    return lerp(colour, haze, t);
}

half3 NamcheAir(half3 colour, float3 camWS, float3 posWS) { return NamcheAirScaled(colour, camWS, posWS, 1); }
#endif
