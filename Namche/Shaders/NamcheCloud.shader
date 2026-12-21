// Cloud banks that cling to the valley sides: soft cards that always face the camera, torn at the edges by noise and lit by the sun.
Shader "Namche/Cloud"
{
    Properties { _Noise("Noise", 2D) = "grey" {} _Amount("Amount", Range(0,1)) = 0.8 }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "NamcheAtmosphere.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
            float4 _Noise_ST; half _Amount;
            CBUFFER_END
            // POSITION: middle of the card, uv: corner (-1..1), uv2: half width, half height, seed
            struct A { float4 p : POSITION; float2 c : TEXCOORD0; float3 s : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; float2 c : TEXCOORD0; float3 ws : TEXCOORD1; half seed : TEXCOORD2; half near1 : TEXCOORD3; };
            V vert(A v)
            {
                V o;
                float3 m = v.p.xyz + float3(sin(_Time.y * 0.006 + v.s.z * 40) * 60, sin(_Time.y * 0.01 + v.s.z * 17) * 8, cos(_Time.y * 0.005 + v.s.z * 23) * 60);
                float3 f = m - _WorldSpaceCameraPos;
                float d = length(f);
                f /= max(d, 1);
                float3 r = normalize(cross(float3(0, 1, 0), f) + float3(1e-4, 0, 0)), u = cross(f, r);
                o.ws = m + r * v.c.x * v.s.x + u * v.c.y * v.s.y;
                o.cs = TransformWorldToHClip(o.ws);
                o.c = v.c; o.seed = v.s.z;
                o.near1 = smoothstep(v.s.x * 0.7, v.s.x * 2.0, d);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 q = i.c * float2(0.34, 0.2) + i.seed * float2(7.1, 3.7);
                half a = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, q + _Time.y * 0.0012).r, b = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, q * 2.7 - _Time.y * 0.002).r;
                half n = a * 0.68 + b * 0.32;
                half r = length(i.c * float2(1, lerp(1.0, 1.25, step(i.c.y, 0))));
                half alpha = smoothstep(0.12, 0.62, (1 - r) * 1.15 + (n - 0.5) * 1.35) * smoothstep(1, 0.72, r);
                float scene = LinearEyeDepth(SampleSceneDepth(i.cs.xy / _ScaledScreenParams.xy), _ZBufferParams);
                alpha *= saturate((scene - i.cs.w) / 90) * i.near1 * _Amount;
                clip(alpha - 0.004);
                Light l = GetMainLight();
                half top = saturate(0.55 + i.c.y * 0.45 + (n - 0.5) * 1.1);
                half3 c = SampleSH(half3(0, 1, 0)) * lerp(0.5, 0.85, top) + l.color * lerp(0.08, 0.36, top) * saturate(l.direction.y * 3);
                return half4(NamcheAirScaled(c, _WorldSpaceCameraPos, i.ws, 0.55), alpha);
            }
            ENDHLSL
        }
    }
}
