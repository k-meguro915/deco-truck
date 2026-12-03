// フロントガラスの雨粒とワイパー。uv は (横 0〜1, 縦 0〜1)。_GlassSize はガラスの大きさ（m）。
// ワイパーは下の2か所を軸に、同じ向きに往復する（平行連動式）。拭いた所は雨粒が消え、時間とともにまた付く。
Shader "Dekotora/RainGlass"
{
    Properties
    {
        _Rain ("雨の強さ", Range(0, 1)) = 1
        _RainTime ("時刻", Float) = 0
        _WiperPeriod ("ワイパーの往復（秒）", Float) = 1.5
        _GlassSize ("ガラスの大きさ(m)", Vector) = (2.16, 0.92, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Rain;
                float _RainTime;
                float _WiperPeriod;
                float4 _GlassSize;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }

            float2 Hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            static const float RestDeg = 82.0;     // 休んでいるとき（右へ寝かせる）
            static const float SweepDeg = 158.0;   // 振れ幅
            static const float BladeLen = 0.86;    // ブレードの長さ(m)

            float BladeAngle(float c)              // 往復の位置 c(0〜1) でのワイパーの角度（度。真上が 0、右がプラス）
            {
                float k = c < 0.5 ? c * 2.0 : 2.0 - c * 2.0;
                k = k * k * (3.0 - 2.0 * k);
                return RestDeg - SweepDeg * k;
            }

            // 点 p（m）を、最後にワイパーが拭いてから何秒たったか。届かない所は大きな値
            float SinceWiped(float2 p, float2 pivot, float t)
            {
                float2 d = p - pivot;
                float r = length(d);
                if (r > BladeLen || r < 0.06 || d.y < -0.02) return 99.0;
                float ang = degrees(atan2(d.x, d.y));
                float n = saturate((RestDeg - ang) / SweepDeg);      // 0：休み位置側　1：振り切った側
                // 角度 → 往復の時刻（なめらかな動きの逆）。往きと帰りで1回ずつ通る
                float k = n;
                for (int i = 0; i < 4; i++) { float f = k * k * (3.0 - 2.0 * k) - n; k -= f / max(6.0 * k * (1.0 - k), 0.2); k = saturate(k); }
                float c1 = k * 0.5, c2 = 1.0 - k * 0.5;
                float cyc = t / _WiperPeriod;
                float c = frac(cyc);
                float last = c >= c2 ? c - c2 : (c >= c1 ? c - c1 : c + (1.0 - c2));
                return last * _WiperPeriod;
            }

            float BladeDist(float2 p, float2 pivot, float t)
            {
                float a = radians(BladeAngle(frac(t / _WiperPeriod)));
                float2 dir = float2(sin(a), cos(a));
                float2 d = p - pivot;
                float s = clamp(dot(d, dir), 0.0, BladeLen);
                return length(d - dir * s);
            }

            float Drops(float2 p, float density, float since, float t, float seed, out float rim)
            {
                float2 g = p * density;
                float2 cell = floor(g);
                float2 f = frac(g);
                float2 h = Hash2(cell + seed);
                float2 c = 0.2 + 0.6 * h;
                float rad = (0.12 + 0.22 * Hash2(cell + seed + 7.0).x);
                float born = h.y * 2.2 + h.x * 0.6;                  // 拭いてから付くまでの時間
                float life = frac((t + h.x * 13.0) / (5.0 + h.y * 4.0));
                float vis = since < 50.0 ? saturate((since - born) * 3.0) : step(life, 0.85);
                float d = length(f - c) / rad;
                rim = smoothstep(1.0, 0.75, d) * smoothstep(0.45, 0.85, d) * vis;
                return smoothstep(1.0, 0.8, d) * vis;
            }

            half4 frag(V i) : SV_Target
            {
                float2 p = i.uv * _GlassSize.xy;                      // m
                float t = _RainTime;
                float2 pivL = float2(_GlassSize.x * 0.27, -0.03);
                float2 pivR = float2(_GlassSize.x * 0.73, -0.03);
                float since = min(SinceWiped(p, pivL, t), SinceWiped(p, pivR, t));

                float rim1, rim2;
                float d1 = Drops(p, 26.0, since, t, 1.0, rim1);
                float d2 = Drops(p + 0.37, 47.0, since, t * 1.1, 5.0, rim2);
                float drop = max(d1, d2 * 0.8);
                float rim = max(rim1, rim2 * 0.8);

                // 拭いた直後の水の膜（扇形のすじ）
                float film = since < 50.0 ? saturate(1.0 - since * 1.6) * 0.12 : 0.18;

                // 粒の中は少し明るい灰色、縁は街の光を拾って白く光る
                float3 col = lerp(float3(0.42, 0.47, 0.55), float3(0.95, 0.97, 1.0), saturate(rim * 1.6));
                float a = (drop * 0.3 + rim * 0.5 + film) * _Rain;

                // ワイパーのブレード（黒いゴム）
                float bl = min(BladeDist(p, pivL, t), BladeDist(p, pivR, t));
                float blade = smoothstep(0.016, 0.009, bl);
                col = lerp(col, float3(0.02, 0.02, 0.025), blade);
                a = max(a, blade * 0.97);
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
