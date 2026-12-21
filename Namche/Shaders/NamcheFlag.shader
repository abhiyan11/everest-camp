// Prayer flags: thin printed cotton that ripples from the rope down, harder in a storm, with the sun shining through it.
// The mesh gives uv.x across the cloth, uv.y 1 at the rope and 0 at the hem. _Slice picks one of the five prints.
Shader "Namche/Flag"
{
    Properties
    {
        [MainTexture] _BaseMap("The five prints side by side", 2D) = "white" {}
        [Normal] _BumpMap("Weave", 2D) = "bump" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Slice("Print", Range(0,4)) = 0
        _Wave("How far it swings, metres", Float) = 0.10
        _Through("Light through", Range(0,1)) = 0.65
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Slice, _Wave, _Through;
        CBUFFER_END
        float _NamcheWindBoost;
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

        // out along the cloth's own normal, more and later towards the hem, so a ripple runs down it
        float3 Ripple(float3 ws, float3 n, float2 uv, out half slope)
        {
            float t = _Time.y, storm = max(1 + _NamcheWindBoost, 0.35), free = 1 - saturate(uv.y);
            float gust = 0.55 + 0.45 * sin(dot(ws.xz, float2(0.09, 0.06)) - t * 0.9 + sin(t * 0.37) * 2);
            float a = t * (4.6 + storm) + dot(ws.xz, float2(1.7, 2.3)) - free * 3.1, b = t * 9.7 + uv.x * 4.0 + ws.y * 5 - free * 5.5;
            float w = (sin(a) * 0.75 + sin(b) * 0.25) * gust * storm + 0.55 * gust * storm;
            slope = cos(a) * 0.55 * gust;
            float far1 = _Wave * free * (0.35 + 0.65 * free);
            ws += n * (w * far1);
            ws.y += abs(w) * far1 * 0.45;
            return ws;
        }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half4 airFog : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                half slope;
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                o.positionWS = Ripple(TransformObjectToWorld(v.positionOS.xyz), n, v.uv, slope);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = normalize(n + float3(0, slope * (1 - v.uv.y), 0));
                o.uv = float2((_Slice + saturate(v.uv.x) * 0.98 + 0.01) / 5, saturate(v.uv.y));
                o.airFog = half4(SampleSH(o.normalWS), ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 b = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                half3 n = normalize(i.normalWS * (front ? 1 : -1) + half3(b.x, b.y, b.x) * 0.5);
                Light l = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
                half on = saturate(dot(n, l.direction)), back = saturate(dot(-n, l.direction)) * _Through;
                half3 col = c * (l.color * l.shadowAttenuation * (on + back * c * 1.6 + 0.08) + i.airFog.rgb);
                return half4(MixFog(col, i.airFog.w), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float3 _LightDirection;
            float4 vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                half s;
                float3 ws = Ripple(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS), v.uv, s);
                float4 p = TransformWorldToHClip(ApplyShadowBias(ws, _LightDirection, _LightDirection));
                #if UNITY_REVERSED_Z
                p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
                #else
                p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return p;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float4 vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); half s; return TransformWorldToHClip(Ripple(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS), v.uv, s)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct V { float4 p : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(Attributes v) { V o; UNITY_SETUP_INSTANCE_ID(v); half s; o.n = TransformObjectToWorldNormal(v.normalOS); o.p = TransformWorldToHClip(Ripple(TransformObjectToWorld(v.positionOS.xyz), o.n, v.uv, s)); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
