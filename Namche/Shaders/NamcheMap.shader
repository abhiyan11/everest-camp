// The round mini map: a turning cut-out of the big map with a dark rim.
Shader "Namche/MiniMap"
{
    Properties
    {
        [PerRendererData] _MainTex ("Map", 2D) = "white" {}
        _Center ("Centre", Vector) = (0.5, 0.5, 0, 0)
        _Zoom ("Part of the map shown", Float) = 0.04
        _Angle ("Turn", Float) = 0
        _Round ("Round", Float) = 1
        _Wide ("Width by height", Float) = 1
        _Near ("Village, very sharp", 2D) = "black" {}
        _NearAt ("Where it lies", Vector) = (0, 0, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "False" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Near;
            float4 _NearAt;
            float4 _Center;
            float _Zoom, _Angle, _Round, _Wide;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.color = v.color; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv * 2 - 1, q = p * float2(_Wide, 1);
                float s = sin(_Angle), c = cos(_Angle), r = length(p), w = max(fwidth(r), 0.002);
                float2 m = _Center.xy + float2(q.x * c + q.y * s, q.y * c - q.x * s) * _Zoom * 0.5;
                fixed3 a = tex2D(_MainTex, m).rgb;
                float2 k = (m - _NearAt.xy) / _NearAt.zw, b = min(k, 1 - k);
                fixed3 sharp = tex2Dgrad(_Near, k, ddx(k), ddy(k)).rgb;
                a = lerp(a, sharp, smoothstep(0, 0.02, min(b.x, b.y)));
                a = saturate(a * 1.16 + 0.015);
                if (_Round < 0.5)                                                       // thin lines every kilometre on the big map
                {
                    float2 g = m * 16.256 + 0.872, near1 = abs(frac(g + 0.5) - 0.5) / max(fwidth(g), 1e-5);
                    a = lerp(a, fixed3(1, 1, 1), 0.16 * (1 - smoothstep(0.4, 1.2, min(near1.x, near1.y))));
                }
                float inside = step(0, m.x) * step(m.x, 1) * step(0, m.y) * step(m.y, 1);
                a = lerp(fixed3(0.05, 0.07, 0.10), a, inside);
                float e = _Round > 0.5 ? r : max(abs(p.x), abs(p.y));
                a *= 1.06 - 0.5 * smoothstep(0.55, 1, e) * (_Round > 0.5 ? 1 : 0.6);
                if (_Round < 0.5) return fixed4(a, i.color.a);
                float rim = smoothstep(0.945 - w, 0.945 + w, r), line1 = smoothstep(0.935 - w, 0.935, r) * (1 - smoothstep(0.95, 0.95 + w, r));
                a = lerp(a, fixed3(0.03, 0.04, 0.06), rim);
                a = lerp(a, fixed3(1, 0.76, 0.30), line1 * 0.85);
                return fixed4(a, i.color.a * (1 - smoothstep(1 - 2 * w, 1, r)) * lerp(1, 0.75, rim));
            }
            ENDCG
        }
    }
}
