// Full-screen pass drawn after the solid things and the sky, before water and glass: puts the haze in front of everything at once.
Shader "Namche/Atmosphere"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "Atmosphere"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "NamcheAtmosphere.hlsl"

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                half4 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_NamcheFogColor.a < 0.5) return c;
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                bool sky = raw <= 1e-6;
                #else
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                bool sky = raw >= 1 - 1e-6;
                #endif
                float3 cam = GetCameraPositionWS();
                float3 ws;
                if (sky)
                {
                    // the sky gets haze only near the horizon, so far ridges melt into it instead of cutting a hard line
                    float3 dir = normalize(ComputeWorldSpacePosition(uv, 0.5, UNITY_MATRIX_I_VP) - cam);
                    ws = cam + dir * 20000;
                    return half4(NamcheAirScaled(c.rgb, cam, ws, saturate(1 - dir.y * 6)), c.a);
                }
                ws = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                return half4(NamcheAir(c.rgb, cam, ws), c.a);
            }
            ENDHLSL
        }
    }
}
