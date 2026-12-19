// Leaves, grass, flowers and flags: wind, light shining through, and much cheaper than the standard Lit shader.
Shader "Namche/Foliage"
{
    Properties
    {
        [MainTexture] _BaseMap("Colour", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Cutoff("Cutout", Range(0,1)) = 0.35
        _Bend("Bend (grass)", Float) = 0
        _Flutter("Flutter (leaves)", Float) = 0.02
        _Through("Light through", Range(0,1)) = 0.6
        _Soft("Soft normals", Range(0,1)) = 0.5
        _Tree("Tree: 1 close up, 2 far picture", Float) = 0
        _Fall("Autumn colours", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff, _Bend, _Flutter, _Through, _Soft, _Tree, _Fall;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

        float4 _NamcheTouch[16];
        float _NamchePress[16];
        float _NamcheTouches, _NamcheFar;
        float _NamcheWindBoost, _NamcheSnow, _NamcheWet;           // from the weather: 0 is a normal breeze, dry, no fresh snow

        // os: the point in the plant itself; grass bends in gusts, is pushed aside by whoever walks or drives there, and shrinks away far off
        float3 Wind(float3 ws, float3 os)
        {
            float t = _Time.y;
            float wave = sin(dot(ws.xz, float2(0.11, 0.07)) - t * 1.1 + sin(dot(ws.xz, float2(-0.05, 0.09)) + t * 0.4) * 1.5);
            float storm = max(1 + _NamcheWindBoost * 0.8, 0.3);
            float gust = (wave * 0.5 + 0.5) * storm;
            float sway = (0.35 + gust) * sin(t * (2.3 + max(_NamcheWindBoost, 0) * 0.8) + dot(ws.xz, float2(0.9, 1.3)));
            float h = saturate(os.y);
            ws += sin(t * float3(5.1, 4.3, 4.7) + ws.zxy * 3.7) * _Flutter * (0.4 + gust);
            if (_Tree > 0.5 && _Tree < 1.5)                                            // branches swing, the trunk side stays where it is
            {
                float out1 = min(length(os.xz), 4), slow = t * 1.25 + dot(ws.xz, float2(0.21, 0.17)) + os.y * 0.35;
                ws.y += sin(slow) * 0.028 * out1 * (0.4 + gust);
                ws.xz += float2(0.8, 0.6) * sin(slow * 0.8 + 1.3) * 0.020 * out1 * (0.3 + gust);
            }
            if (_Bend < 0.01) return ws;
            float3 root = TransformObjectToWorld(float3(os.x, 0, os.z));
            float2 lean = float2(0.8, 0.6) * (sway * 0.5 + gust * 0.7) * _Bend * h * h * 1.25;
            ws.xz += lean;
            ws.y -= dot(lean, lean) * 0.6;                                            // a bent blade is not longer than a straight one
            float tall = max(ws.y - root.y, 0);
            int n = (int)_NamcheTouches;
            if (n > 0 && distance(ws.xz, _NamcheTouch[0].xz) < 30)
            {
                float2 push = 0;
                float flat1 = 0;
                for (int i = 0; i < n; i++)
                {
                    float2 d = root.xz - _NamcheTouch[i].xz;
                    float far1 = length(d), f = saturate(1.25 - far1 / _NamcheTouch[i].w);
                    f = f * f * (3 - 2 * f) * _NamchePress[i] * step(abs(root.y - _NamcheTouch[i].y), 1.6);
                    push += d / max(far1, 0.05) * f;
                    flat1 = max(flat1, f);
                }
                float l = length(push);
                push *= min(l, 1) / max(l, 0.001);
                ws.xz += push * tall * 0.85;
                ws.y -= tall * 0.82 * flat1;
            }
            if (_NamcheFar > 0 && _Bend > 0.15)
            {
                float3 middle = TransformObjectToWorld(float3(0, 0, 0));
                ws = lerp(middle, ws, saturate((_NamcheFar - distance(middle, _WorldSpaceCameraPos)) / (_NamcheFar * 0.3)));   // grows in softly instead of popping up
            }
            return ws;
        }

        // no two plants have quite the same green, and grass is darker near the ground
        half3 Shade(float3 os)
        {
            float3 m = TransformObjectToWorld(float3(0, 0, 0));
            float a = sin(m.x * 0.19 + sin(m.z * 0.11) * 2.1) * sin(m.z * 0.23 + sin(m.x * 0.07) * 1.7), b = frac(sin(dot(floor(m.xz * 3), float2(12.98, 78.23))) * 43758.5);
            if (_Tree > 0.5)
            {
                half3 c1 = lerp(half3(0.74, 0.86, 0.74), half3(1.16, 1.10, 0.86), b);
                half3 c2 = b < 0.22 ? half3(0.80, 0.92, 0.62) : lerp(half3(1.02, 0.62, 0.42), half3(1.10, 0.98, 0.80), frac(b * 7.3));   // larches turn from green over gold to rust
                half3 c3 = lerp(c1, c2, _Fall) * (1 + 0.10 * a);
                if (_Tree < 1.5) c3 *= lerp(0.46, 1.16, saturate(length(os.xz) / lerp(2.6, 0.9, saturate(os.y / 16)))) * lerp(0.86, 1.08, saturate(os.y / 14));   // dark inside the crown
                return c3;
            }
            if (_Bend < 0.05) return lerp(half3(0.80, 0.84, 0.80), half3(1.12, 1.08, 0.94), b);
            half3 c = lerp(half3(0.84, 0.95, 0.72), half3(1.10, 1.02, 0.82), saturate(0.5 + a * 0.6 + (b - 0.5) * 0.5));
            return c * lerp(0.62, 1.15, saturate(os.y * (_Bend > 0.15 ? 3.4 : 1.6)));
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
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half4 ambientFog : TEXCOORD3; half3 tint : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = Wind(TransformObjectToWorld(v.positionOS.xyz), v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.tint = Shade(v.positionOS.xyz);
                o.ambientFog = half4(SampleSH(normalize(lerp(o.normalWS, half3(0, 1, 0), 0.6))), ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(c.a - _Cutoff);
                c.rgb *= i.tint;
                half3 n = normalize(i.normalWS) * (front ? 1 : -1);
                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half deep = 1;
                if (_Tree > 1.5)                                                        // the far picture is lit like a round tree, not like a flat card
                {
                    half side = (i.uv.x * 2 - 1) * (ddx(i.uv.x) < 0 ? -1 : 1);
                    half3 right = normalize(cross(half3(0, 1, 0), -view));
                    n = normalize(right * side * 1.1 + half3(0, 0.35, 0) + view * 0.55);
                    deep = lerp(0.70, 1.10, saturate(i.uv.y * 1.3)) * lerp(1.06, 0.88, 1 - abs(side));
                }
                else n = normalize(lerp(n, half3(0, 1, 0), _Soft));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
                half lit = saturate(dot(n, l.direction) * 0.75 + 0.25);
                half through = pow(saturate(dot(-view, l.direction) * 0.5 + 0.5), 3) * _Through;
                half3 col = c.rgb * (l.color * l.shadowAttenuation * (lit + through * half3(1.0, 1.05, 0.5)) + i.ambientFog.rgb * lerp(1, saturate(dot(i.tint, 0.45)), step(0.5, _Tree) * 0.5)) * deep;
                if (_Tree > 0.5 && _Tree < 1.5) col += l.color * l.shadowAttenuation * pow(saturate(dot(n, normalize(l.direction + view))), 24) * 0.05;     // needles catch the sun
                #if defined(_ADDITIONAL_LIGHTS)
                {                                                                       // headlights, lamps and fires light the plants too
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light al = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                        half reach = al.distanceAttenuation * al.shadowAttenuation;
                        half thru = pow(saturate(dot(-view, al.direction) * 0.5 + 0.5), 3) * _Through;
                        col += c.rgb * al.color * reach * (saturate(dot(n, al.direction) * 0.75 + 0.25) + thru) * deep;
                    LIGHT_LOOP_END
                }
                #endif
                // weather: wet leaves are darker; after snowfall the tops turn white below the usual snowline
                col *= 1 - 0.15 * _NamcheWet;
                half fresh = saturate(_NamcheSnow);
                half white = fresh * smoothstep(lerp(930, 160, fresh) - 60, lerp(930, 160, fresh) + 200, i.positionWS.y) * saturate(n.y * 1.4 + 0.2) * (_Tree > 0.5 ? 0.55 : 0.8);
                col = lerp(col, (l.color * l.shadowAttenuation * 0.8 + i.ambientFog.rgb) * half3(0.82, 0.85, 0.9), white);
                return half4(MixFog(col, i.ambientFog.w), 1);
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = Wind(TransformObjectToWorld(v.positionOS.xyz), v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(ws, _LightDirection, _LightDirection));
                #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, o.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                o.positionCS.z = max(o.positionCS.z, o.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(Wind(TransformObjectToWorld(v.positionOS.xyz), v.positionOS.xyz));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half frag(Varyings i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return i.positionCS.z; }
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half3 normalWS : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(Wind(TransformObjectToWorld(v.positionOS.xyz), v.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
