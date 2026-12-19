// The sky through the whole day: the photographed sky by day, coloured air at dawn and dusk, stars and the moon at night,
// and a moving cloud layer whose cover follows the weather.
Shader "Namche/Sky"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Photographed sky (HDR)", 2D) = "grey" {}
        _Rotation("Rotation", Float) = 256.2
        _Exposure("Exposure", Float) = 1.15
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Rotation, _Exposure;

            float4 _NamcheSunDir, _NamcheMoonDir;    // xyz: towards them
            float4 _SkyZenith, _SkyHorizon;          // colour of the clear air straight up and at the horizon
            float4 _SkySun;                          // rgb: colour of the sun disc and its glow, w: how much of the photo is used
            float4 _SkyPhotoTint;                    // rgb: colour the photo is lit with
            float4 _SkyNight;                        // x: darkness (stars), y: moon brightness, z: lightning flash
            float4 _SkyClouds;                       // x: cover 0..1, y: darkness of their undersides, z: drift x, w: drift z
            float4 _SkyCloudLit;                     // rgb: colour of the lit cloud tops

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
            }
            float Fbm(float2 p)
            {
                float v = 0, a = 0.5;
                for (int k = 0; k < 5; k++) { v += a * Noise(p); p = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 2.03 + 11.7; a *= 0.5; }
                return v;
            }

            half3 Photo(float3 d)
            {
                float a = _Rotation * PI / 180, s, c;
                sincos(a, s, c);
                d.xz = float2(c * d.x - s * d.z, s * d.x + c * d.z);
                float2 uv = float2(0.5 - atan2(d.z, d.x) / (2 * PI), 1 - acos(clamp(d.y, -1, 1)) / PI);
                half3 p = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb;
                half l = dot(p, half3(0.3, 0.59, 0.11));
                return p * min(1, 2.5 / max(l, 1e-4));       // the photo's own sun is cut back: the real one moves through the day
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = max(d.y, 0);
                float3 sun = _NamcheSunDir.xyz, moon = _NamcheMoonDir.xyz;
                float cs = dot(d, sun);

                // clear air: deep colour overhead, paler towards the horizon, warm where the sun is low
                half3 air = lerp(_SkyHorizon.rgb, _SkyZenith.rgb, pow(up, 0.45));
                air += _SkySun.rgb * (pow(saturate(cs), 8) * 0.35 + pow(saturate(cs), 64) * 0.8) * saturate(1 - up * 1.6);
                half3 col = lerp(air, Photo(d) * _Exposure * _SkyPhotoTint.rgb, _SkySun.w * smoothstep(-0.05, 0.08, d.y));

                // stars and moon, only where it is dark
                float night = _SkyNight.x;
                if (night > 0.01 && d.y > 0)
                {
                    float3 cell = floor(d * 380);
                    float h = Hash(cell);
                    float star = step(0.9975, h) * (0.5 + 0.5 * sin(_Time.y * (2 + h * 9) + h * 50));
                    star *= saturate(1 - distance(frac(d * 380), 0.5) * 2.2);
                    float band = exp(-abs(dot(d, normalize(float3(0.4, 0.3, -0.86)))) * 7) * 0.05;    // the faint Milky Way
                    col += (star * half3(0.9, 0.95, 1.1) * 1.6 + band * half3(0.6, 0.7, 0.9) * Fbm(d.xz * 9 / (d.y + 0.3))) * night * smoothstep(0, 0.15, d.y);
                }
                float cm = dot(d, moon);
                col += _SkyNight.y * (smoothstep(0.99955, 0.9997, cm) * half3(2.4, 2.5, 2.6) + pow(saturate(cm), 120) * half3(0.10, 0.12, 0.16));

                // the sun disc
                col += _SkySun.rgb * smoothstep(0.99975, 0.9999, cs) * 18 * (1 - _SkyClouds.x * 0.95);

                // a cloud layer seen from below: thin at the horizon, thick under weather
                if (d.y > -0.02)
                {
                    float2 p = d.xz / (d.y + 0.12) * 1.6 + _SkyClouds.zw;
                    float cover = _SkyClouds.x;
                    float n = Fbm(p) * 0.75 + Fbm(p * 3.1 + 7.3) * 0.25;
                    float dens = saturate((n - (1 - cover) * 0.75 - 0.18) * 3.2) * smoothstep(-0.02, 0.12, d.y);
                    dens = max(dens, smoothstep(0.75, 1.0, cover) * smoothstep(-0.02, 0.2, d.y));      // full overcast
                    float lit = saturate(0.55 + 0.45 * cs) * (1 - _SkyClouds.y);
                    half3 cloud = lerp(_SkyHorizon.rgb * 0.55 + _SkyZenith.rgb * 0.2, _SkyCloudLit.rgb, lit);
                    cloud += _SkySun.rgb * pow(saturate(cs), 12) * 0.9 * (1 - dens) * (1 - _SkyClouds.y);     // silver edges towards the sun
                    col = lerp(col, cloud, dens * (1 - 0.4 * _SkySun.w * (1 - cover)));
                }
                col += _SkyNight.z * half3(0.75, 0.8, 1.0) * 3 * saturate(d.y * 3 + 0.3);                     // lightning lights the clouds
                if (d.y < 0) col = lerp(col, _SkyHorizon.rgb * 0.6, saturate(-d.y * 4));                       // below the horizon: valley haze
                return half4(max(col, 0), 1);
            }
            ENDHLSL
        }
    }
}
