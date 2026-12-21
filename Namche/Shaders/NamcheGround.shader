// The mountains: close-up ground near the camera, aerial photographs of real ground further away, and cliffs textured from the side so rock is never smeared.
// Only the two strongest kinds of ground are drawn at each point, which is cheaper than Unity's own shader with nine layers.
Shader "Namche/Ground"
{
    Properties
    {
        _NearD("Close ground", 2DArray) = "" {}
        _NearN("Close ground: normal and height", 2DArray) = "" {}
        _FarD("Aerial ground", 2DArray) = "" {}
        _FarN("Aerial ground: normal and height", 2DArray) = "" {}
        _W0("Amounts 1", 2D) = "red" {}
        _W1("Amounts 2", 2D) = "black" {}
        _W2("Amounts 3", 2D) = "black" {}
        _I0("Kinds 1", Vector) = (0,0,0,0)
        _I1("Kinds 2", Vector) = (0,0,0,0)
        _I2("Kinds 3", Vector) = (0,0,0,0)
        [HideInInspector] _MainTex("", 2D) = "grey" {}
        [HideInInspector] _BaseColor("", Color) = (1,1,1,1)
        [HideInInspector] _TerrainHolesTexture("", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Geometry-100" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "False" "TerrainCompatible" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D_ARRAY(_NearD); SAMPLER(sampler_NearD);
            TEXTURE2D_ARRAY(_NearN); SAMPLER(sampler_NearN);
            TEXTURE2D_ARRAY(_FarD); SAMPLER(sampler_FarD);
            TEXTURE2D_ARRAY(_FarN); SAMPLER(sampler_FarN);
            TEXTURE2D(_W0); SAMPLER(sampler_W0);
            TEXTURE2D(_W1); TEXTURE2D(_W2);
            float4 _I0, _I1, _I2;
            float _NamcheWet, _NamcheSnow, _NamcheRain;           // from the weather: 0 when there is none

            // snow, rock, scree, grass, dry grass, forest, autumn, river bed, path
            static const half3 Mean[9] = { half3(0.7622,0.7682,0.8015), half3(0.1525,0.1431,0.1388), half3(0.1825,0.1689,0.1454), half3(0.1475,0.1442,0.0358), half3(0.2367,0.1814,0.0908), half3(0.0978,0.0820,0.0392), half3(0.3195,0.1418,0.0260), half3(0.2135,0.1976,0.1779), half3(0.2683,0.2095,0.1444) };
            static const float Size[9] = { 7, 8, 4.5, 3.2, 3.2, 3.4, 3, 3.6, 3 };
            static const float FarKind[9] = { 4, 0, 1, 2, 3, 5, 5, 1, 1 };
            static const float FarSize[9] = { 80, 50, 22, 60, 34, 70, 60, 15, 15 };
            static const half Shine[9] = { 0.30, 0.16, 0.10, 0.08, 0.06, 0.05, 0.05, 0.26, 0.08 };
            static const half Rough[9] = { 0.5, 1.5, 1.2, 1.0, 1.0, 1.0, 1.0, 1.2, 1.1 };

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half fog : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                TerrainInstancing(v.positionOS, v.normalOS, v.uv);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // rock has big shapes, so its small picture is only used close by; further away it would repeat visibly
            half Away(int k, float d) { return k == 1 ? smoothstep(10, 55, d) : smoothstep(30, 130, d); }

            struct Ground { half3 colour; half2 bump; half height; };

            Ground Look(int k, float2 q, float2 dx, float2 dy, half away)
            {
                Ground g;
                float f = 1.0 / FarSize[k], s = 1.0 / Size[k];
                half3 big = SAMPLE_TEXTURE2D_ARRAY_GRAD(_FarD, sampler_FarD, q * f, FarKind[k], dx * f, dy * f).rgb * 2.5;
                half3 bn = SAMPLE_TEXTURE2D_ARRAY_GRAD(_FarN, sampler_FarN, q * f, FarKind[k], dx * f, dy * f).rgb;
                UNITY_BRANCH if (k == 1 && away > 0.01)                                 // a second, turned and larger look at the rock breaks up its repeat on far cliffs
                {
                    float2x2 turn = float2x2(0.301, 0.216, -0.216, 0.301);
                    half3 big2 = SAMPLE_TEXTURE2D_ARRAY_GRAD(_FarD, sampler_FarD, mul(turn, q) * f, FarKind[k], mul(turn, dx) * f, mul(turn, dy) * f).rgb * 2.5;
                    half3 bn2 = SAMPLE_TEXTURE2D_ARRAY_GRAD(_FarN, sampler_FarN, mul(turn, q) * f, FarKind[k], mul(turn, dx) * f, mul(turn, dy) * f).rgb;
                    big = lerp(big, big2, 0.62 * away);
                    bn = lerp(bn, bn2, 0.55 * away);
                }
                g.colour = Mean[k] * big;
                g.bump = bn.xy * 2 - 1;
                g.height = bn.z;
                if (away < 0.99)
                {
                    half3 d = SAMPLE_TEXTURE2D_ARRAY_GRAD(_NearD, sampler_NearD, q * s, k, dx * s, dy * s).rgb;
                    half3 n = SAMPLE_TEXTURE2D_ARRAY_GRAD(_NearN, sampler_NearN, q * s, k, dx * s, dy * s).rgb;
                    g.colour = lerp(d * lerp(1, big, 0.5), g.colour, away);           // the large pattern also hides the repeat of the small one
                    g.bump = lerp((n.xy * 2 - 1) * 1.25 + g.bump * 0.5, g.bump, away);
                    g.height = lerp(n.z, g.height, away);
                }
                return g;
            }

            // from above on flat ground, from the sides on cliffs
            void Wrap(int k, float3 p, float3 dx, float3 dy, half3 n, half away, out half3 colour, out half3 bump, out half height)
            {
                half3 t = n * n;
                t *= t;
                t *= t;
                t /= t.x + t.y + t.z;
                t = saturate(t - 0.06);
                t /= t.x + t.y + t.z;
                colour = 0; bump = 0; height = 0;
                UNITY_BRANCH if (t.y > 0) { Ground g = Look(k, p.xz, dx.xz, dy.xz, away); colour += g.colour * t.y; bump += half3(g.bump.x, 0, g.bump.y) * t.y; height += g.height * t.y; }
                UNITY_BRANCH if (t.x > 0) { Ground g = Look(k, p.zy, dx.zy, dy.zy, away); colour += g.colour * t.x; bump += half3(0, g.bump.y, g.bump.x) * t.x; height += g.height * t.x; }
                UNITY_BRANCH if (t.z > 0) { Ground g = Look(k, p.xy, dx.xy, dy.xy, away); colour += g.colour * t.z; bump += half3(g.bump.x, g.bump.y, 0) * t.z; height += g.height * t.z; }
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS, dx = ddx(p), dy = ddy(p);
                half3 n = i.normalWS;
                #ifdef UNITY_INSTANCING_ENABLED
                float2 at = (i.uv / _TerrainHeightmapRecipSize.zw + 0.5) * _TerrainHeightmapRecipSize.xy;
                n = SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, at).rgb * 2 - 1;
                #endif
                n = normalize(n);
                float off = distance(p, _WorldSpaceCameraPos);

                // ragged borders between two kinds of ground instead of soft 4 m steps
                half2 rag = SAMPLE_TEXTURE2D_ARRAY_GRAD(_FarN, sampler_FarN, p.xz / 31, 1, dx.xz / 31, dy.xz / 31).xy - 0.5;
                float2 w = (i.uv * 1023 + 0.5) / 1024 + rag * (7.0 / 4064);
                half4 a = SAMPLE_TEXTURE2D(_W0, sampler_W0, w), b = SAMPLE_TEXTURE2D(_W1, sampler_W0, w), c = SAMPLE_TEXTURE2D(_W2, sampler_W0, w);
                half amount[12] = { a.x, a.y, a.z, a.w, b.x, b.y, b.z, b.w, c.x, c.y, c.z, c.w };
                float kind[12] = { _I0.x, _I0.y, _I0.z, _I0.w, _I1.x, _I1.y, _I1.z, _I1.w, _I2.x, _I2.y, _I2.z, _I2.w };
                half w1 = -1, w2 = -1;
                int k1 = 0, k2 = 0;
                for (int j = 0; j < 12; j++)
                {
                    if (amount[j] > w1) { w2 = w1; k2 = k1; w1 = amount[j]; k1 = (int)(kind[j] + 0.5); }
                    else if (amount[j] > w2) { w2 = amount[j]; k2 = (int)(kind[j] + 0.5); }
                }
                half3 colour, bump;
                half height, shine = Shine[k1], rough = Rough[k1];
                // close by, stones and ruts have real depth: march the view down into the height picture until it meets the ground
                float3 pd = p;
                UNITY_BRANCH if (off < 18 && n.y > 0.55 && k1 != 0)
                {
                    float3 v = (_WorldSpaceCameraPos - p) / off;
                    half deep = (k1 == 1 || k1 == 2 || k1 == 7 || k1 == 8 ? 0.075 : 0.045) * saturate((18 - off) / 8);
                    float2 way = -v.xz / max(dot(v, n), 0.22) * deep;
                    float s = 1.0 / Size[k1], prev = 1, was = 0;
                    const int STEPS = 12;
                    for (int m = 1; m <= STEPS; m++)
                    {
                        float d1 = m / (float)STEPS;
                        float h1 = 1 - SAMPLE_TEXTURE2D_ARRAY_GRAD(_NearN, sampler_NearN, (p.xz + way * d1) * s, k1, dx.xz * s, dy.xz * s).b;
                        if (h1 <= d1) { float a1 = d1 - h1, b1 = prev; pd.xz = p.xz + way * lerp(d1, was, saturate(a1 / max(a1 + b1, 1e-4))); break; }
                        prev = h1 - d1; was = d1; pd.xz = p.xz + way * d1;
                    }
                }
                Wrap(k1, pd, dx, dy, n, Away(k1, off), colour, bump, height);
                UNITY_BRANCH if (w2 > 0.04)
                {
                    half3 colour2, bump2;
                    half height2;
                    Wrap(k2, pd, dx, dy, n, Away(k2, off), colour2, bump2, height2);
                    half share = w2 / (w1 + w2), t = saturate((share + (height2 - height) * 0.35 * saturate(share * 4) - 0.5) / 0.22 + 0.5);      // stones stick out of the grass
                    colour = lerp(colour, colour2, t);
                    bump = lerp(bump, bump2, t);
                    height = lerp(height, height2, t);
                    shine = lerp(shine, Shine[k2], t);
                    rough = lerp(rough, Rough[k2], t);
                }

                // whatever the painted map says, rock takes the cliffs and scree gathers on the steep ground under them
                half2 brk = SAMPLE_TEXTURE2D_ARRAY(_FarN, sampler_FarN, p.xz / 53, 2).xy - 0.5;
                half sl = 1 - n.y;
                half cliff = smoothstep(0.36, 0.56, sl + brk.x * 0.22);
                half talus = smoothstep(0.2, 0.34, sl + brk.y * 0.2) * (1 - cliff);
                UNITY_BRANCH if (k1 != 0 && k1 != 1 && cliff + talus > 0.02)
                {
                    int rk = cliff > talus ? 1 : 2;
                    half3 rc, rb; half rh;
                    Wrap(rk, p, dx, dy, n, Away(rk, off), rc, rb, rh);
                    half t = saturate(((cliff + talus * 0.7) - 0.5 + (rh - height) * 0.45) / 0.2 + 0.5);
                    colour = lerp(colour, rc, t); bump = lerp(bump, rb, t); height = lerp(height, rh, t);
                    shine = lerp(shine, Shine[rk], t); rough = lerp(rough, Rough[rk], t);
                    k1 = t > 0.5 ? rk : k1;
                }
                // close to the climber, grass and dry grass trade places in drifts so no meadow is one flat colour
                UNITY_BRANCH if ((k1 == 3 || k1 == 4) && off < 260)
                {
                    int ko = k1 == 3 ? 4 : 3;
                    half drift = smoothstep(0.1, 0.35, brk.x + brk.y * 0.6) * saturate((260 - off) / 80);
                    UNITY_BRANCH if (drift > 0.02)
                    {
                        half3 gc, gb; half gh;
                        Wrap(ko, p, dx, dy, n, Away(ko, off), gc, gb, gh);
                        colour = lerp(colour, gc, drift); bump = lerp(bump, gb, drift); height = lerp(height, gh, drift);
                    }
                }
                // the village slopes are cut into terraces: stone risers along the contours, with ploughed, green and stubble fields between them
                half terraced = 0;
                {
                    float2 vd = p.xz - float2(-196, -190);
                    float step1 = p.y / 2.3 + rag.x * 0.22, fw = fwidth(step1);
                    half zone = (1 - smoothstep(650, 950, length(vd))) * smoothstep(0.012, 0.03, sl) * (1 - smoothstep(0.2, 0.3, sl)) * saturate(1.5 - fw * 1.6);
                    UNITY_BRANCH if (zone > 0.02 && (k1 == 3 || k1 == 4))
                    {
                        float id = floor(step1), f = step1 - id;
                        float seg = floor((atan2(vd.y, vd.x) * max(length(vd), 60) + id * 13) / 34);
                        float h1 = frac(sin(id * 12.99 + seg * 78.23) * 43758.55), h2 = frac(sin(id * 39.35 + seg * 11.14) * 24634.63);
                        half lum = dot(colour, half3(0.3, 0.6, 0.1)) / 0.16;
                        half3 crop = h1 < 0.34 ? half3(0.115, 0.075, 0.045) : h1 < 0.66 ? half3(0.075, 0.105, 0.032) : half3(0.25, 0.185, 0.075);
                        half furrow = h1 < 0.66 ? 0.5 + 0.5 * sin(step1 * 75.4) : 0.5;
                        furrow = lerp(0.5, furrow, saturate(1.4 - fw * 24));
                        colour = lerp(colour, crop * clamp(lum, 0.5, 1.6) * lerp(0.62, 1.38, furrow), zone * (h2 < 0.72 ? 0.85 : 0.1));
                        half riser = smoothstep(0.74 - fw, 0.76 + fw, f) * zone;
                        half3 rc, rb; half rh;
                        Wrap(2, p, dx, dy, n, Away(2, off), rc, rb, rh);
                        colour = lerp(colour, rc * lerp(0.75, 1.1, rh), riser);
                        bump = lerp(bump, rb * 1.3 + half3(n.x, 0, n.z) / max(length(n.xz), 0.05) * 0.9, riser);
                        height = lerp(height, rh, riser);
                        colour *= 1 - 0.45 * zone * (1 - smoothstep(0, 0.12, f));                    // shade at the foot of the wall above
                        terraced = riser;
                    }
                }
                if (k1 == 4) colour *= half3(0.80, 0.84, 0.80);                                        // autumn straw, not yellow
                // the land is never one even colour: dry and lush patches, worn steep places, dust of snow high up
                half2 wide = SAMPLE_TEXTURE2D_ARRAY(_FarN, sampler_FarN, p.xz / 437, 0).yz - 0.5, mid = SAMPLE_TEXTURE2D_ARRAY(_FarN, sampler_FarN, p.zx / 97, 3).xz - 0.5;
                half patch = saturate(0.5 + wide.x * 0.9 + mid.x * 0.7), green = ((k1 == 3 || k1 == 4 || k1 == 5) ? 1 : 0) * (1 - terraced);
                colour *= lerp(half3(1, 1, 1), lerp(half3(0.80, 0.92, 0.78), half3(1.20, 1.07, 0.86), patch), 0.25 + 0.75 * green);
                colour *= 1 + (wide.y + mid.y) * 0.22;
                half steep = 1 - n.y;
                colour = lerp(colour, half3(0.21, 0.165, 0.115) * (0.6 + height * 0.9), green * smoothstep(0.30, 0.52, steep + mid.x * 0.25 + (0.5 - height) * 0.18) * 0.8);       // bare earth where it is too steep for grass
                // snow: a dusting high up, and after snowfall the snowline comes down the valley
                half fresh = saturate(_NamcheSnow);
                half line1 = lerp(930, 160, fresh);
                half dust = smoothstep(line1, line1 + lerp(470, 260, fresh), p.y + wide.x * 420 + mid.x * 160) * smoothstep(lerp(0.62, 0.45, fresh), lerp(0.86, 0.70, fresh), n.y + (height - 0.5) * 0.30 + bump.y * 0.10) * (k1 == 0 ? 0 : 1);
                colour = lerp(colour, half3(0.74, 0.76, 0.80), dust * 0.85);
                shine = lerp(shine, 0.28, dust);
                // rain: everything darker and glossier, water standing in the low places of paths and river beds
                half wet = saturate(_NamcheWet) * (1 - dust);
                half flat1 = smoothstep(0.93, 0.985, n.y);
                half pool = wet * flat1 * saturate((0.42 - height) * 4) * ((k1 == 7 || k1 == 8) ? 1 : (k1 == 3 || k1 == 4) ? 0.35 : 0.15);
                colour *= lerp(1, 0.62, wet * (k1 == 0 ? 0.2 : 1));
                shine = lerp(shine, 0.55, wet * 0.6);
                colour *= lerp(1, 0.75, pool);
                shine = lerp(shine, 0.94, saturate(pool * 2.5));
                rough *= 1 - saturate(pool * 2.5) * 0.9;
                half hollow = saturate(0.42 + height * 1.15);                                                                   // dark gaps between stones and blades
                colour *= lerp(1, hollow, 0.55 * (1 - smoothstep(20, 90, off)));

                InputData d = (InputData)0;
                d.positionWS = p;
                d.positionCS = i.positionCS;
                d.normalWS = normalize(n + bump * rough);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                d.shadowCoord = TransformWorldToShadowCoord(p);
                d.fogCoord = i.fog;
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = colour;
                s.smoothness = lerp(shine * (0.6 + 0.8 * height), 0.92, saturate(pool * 2.5));
                s.occlusion = lerp(0.5, 1, saturate(height * 1.3)) * ((k1 == 5 || k1 == 6) ? lerp(0.62, 1, smoothstep(40, 400, off)) : 1);   // the ground under the trees gets less of the sky
                s.normalTS = half3(0, 0, 1);
                s.alpha = 1;
                half4 o = UniversalFragmentPBR(d, s);
                return half4(MixFog(o.rgb, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Terrain/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Terrain/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Terrain/Lit/DepthNormals"
    }
}
