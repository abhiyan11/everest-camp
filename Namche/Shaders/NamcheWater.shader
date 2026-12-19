// Lake and river: clear at the edge, turquoise when deep, foam on the shore, moving ripples and sky reflections.
Shader "Namche/Water"
{
    Properties
    {
        [Normal] _BumpMap("Ripples", 2D) = "bump" {}
        _Shallow("Shallow", Color) = (0.16, 0.42, 0.40, 1)
        _Deep("Deep", Color) = (0.008, 0.085, 0.105, 1)
        _Depth("Depth of full colour (m)", Float) = 3.5
        _Ripple("Ripple strength", Range(0,1.5)) = 0.5
        _Flow("Flow (xy)", Vector) = (0, -0.08, 0, 0)
        _Foam("Foam width (m)", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "NamcheAtmosphere.hlsl"
            float _NamcheRain;

            // rings from rain drops, in cells of half a metre, each drop at its own time
            half2 Drops(float2 p, float t)
            {
                half2 acc = 0;
                for (int k = 0; k < 2; k++)
                {
                    float2 q = p * 2.1 + k * 0.37;
                    float2 cell = floor(q), f = frac(q) - 0.5;
                    float h = frac(sin(dot(cell + k * 7.1, float2(12.9898, 78.233))) * 43758.5453);
                    float age = frac(t * 0.85 + h);
                    float2 c = f - (float2(frac(h * 13.7), frac(h * 7.3)) - 0.5) * 0.5;
                    float r = length(c), front = age * 0.55;
                    float ring = sin((r - front) * 48) * saturate(1 - abs(r - front) * 14) * (1 - age);
                    acc += c / max(r, 1e-3) * ring;
                }
                return acc;
            }
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BumpMap_ST;
                half4 _Shallow, _Deep;
                float4 _Flow;
                float _Depth, _Ripple, _Foam;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 toEye = GetCameraPositionWS() - i.positionWS;
                float dist = length(toEye);
                half3 view = toEye / dist;
                float2 flow = _Flow.xy * _Time.y;
                half3 a = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv + flow));
                half3 b = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv.yx * 1.73 + flow.yx * 1.3 + 0.37));
                half far = saturate(dist / 900.0);
                half2 r = (a.xy + b.xy) * _Ripple * (1 - 0.8 * saturate(dist / 140.0));
                r += Drops(i.positionWS.xz, _Time.y) * _NamcheRain * 0.9 * (1 - saturate(dist / 60.0));
                half3 n = normalize(half3(r.x, 1.6, r.y));
                if (view.y < 0) n = -n;

                // how deep is the ground under this pixel
                float2 screen = i.positionCS.xy / _ScaledScreenParams.xy;
                float behind = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams), here = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float through = max(0, behind - here) * dist / max(here, 0.01);
                float depth = through * max(abs(view.y), 0.12);
                half deep = 1 - exp(-depth / _Depth * 2.2);

                Light l = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
                half3 ambient = SampleSH(half3(0, 1, 0));
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, deep) * (l.color * (0.35 + 0.65 * l.shadowAttenuation) * saturate(l.direction.y) + ambient);
                half fres = 0.02 + 0.98 * pow(1 - saturate(dot(n, view)), 5);
                half3 sky = GlossyEnvironmentReflection(reflect(-view, n), 0.12 + 0.15 * far, 1);
                half3 hv = normalize(l.direction + view);
                half sun = pow(saturate(dot(n, hv)), 420) * 9 * l.shadowAttenuation;
                half3 col = lerp(body, sky, saturate(fres) * 0.8) + l.color * sun;

                half wave = saturate(a.x * 1.4 + b.y * 1.4 + 0.55);
                half foam = saturate(1 - depth / _Foam) * wave * (1 - far);
                col = lerp(col, (l.color * 0.5 * l.shadowAttenuation + ambient) * 0.75, foam * 0.75);
                #if defined(_ADDITIONAL_LIGHTS)
                {                                                                       // headlights and lamps glint on the water
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = screen;
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light al = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                        half3 h2 = normalize(al.direction + view);
                        col += al.color * al.distanceAttenuation * (pow(saturate(dot(n, h2)), 180) * 4 + saturate(al.direction.y) * 0.08 * (1 - deep));
                    LIGHT_LOOP_END
                }
                #endif
                half alpha = saturate(0.12 + 1.15 * deep + foam + fres) * saturate(depth * 12);
                col = NamcheAir(col, GetCameraPositionWS(), i.positionWS);
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
