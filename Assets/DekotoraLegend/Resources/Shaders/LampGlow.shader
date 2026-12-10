// 照明灯の光の点（遠くの照明灯も、光の列として見えるようにする）。LampGlow.cs がメッシュを作る。
//   頂点の位置 = 光の中心（4 頂点とも同じ）、uv0 = 四隅（-1〜1）、uv1.x = 光の半径(m)、頂点カラー = 光の色
//   ・カメラの方を向く板に広げる。遠くでも _MinPixels（半径のピクセル数）より小さくしない
//   ・明るさは CityLights が渡す _LampGlowLevel（夜 1、昼 0）と、街灯の色 _LampGlowTint・_LampGlowTintAmount
//   ・霧の中では薄くなる
Shader "Dekotora/LampGlow"
{
    Properties
    {
        _Intensity ("強さ", Float) = 3
        _MinPixels ("いちばん小さいときの半径（ピクセル）", Float) = 1.6
        _NearFade ("近くで薄くする距離(m)", Float) = 90
        _Lift ("カメラ側へ寄せる距離(m)", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
                float _MinPixels;
                float _NearFade;
                float _Lift;
            CBUFFER_END
            float _LampGlowLevel;
            float4 _LampGlowTint;
            float _LampGlowTintAmount;

            struct A
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 corner : TEXCOORD0;
                float2 size : TEXCOORD1;
            };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 corner : TEXCOORD0;
                float fog : TEXCOORD1;
            };

            V vert(A v)
            {
                V o;
                float3 centerWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 centerVS = TransformWorldToView(centerWS);
                float dist = max(0.1, -centerVS.z);
                // 1 ピクセルが何 m か（縦方向）
                float perPixel = 2.0 * dist / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);
                float worldR = v.size.x;
                float r = max(worldR, _MinPixels * perPixel);
                // 小さすぎて広げた分だけ、少し暗くする（広げても眩しくなりすぎないように）
                float shrink = sqrt(worldR / r);
                // 近くは灯具そのものが光って見えるので、光の玉は薄くする
                float near = saturate(dist / _NearFade);
                float3 vs = centerVS;
                vs.xy += v.corner * r;
                vs.z += min(_Lift, dist * 0.5);   // 灯具の箱にめり込まないよう、カメラ側へ寄せる
                o.positionCS = TransformWViewToHClip(vs);
                float3 c = v.color.rgb;
                float m = max(max(c.r, c.g), c.b);
                c = lerp(c, _LampGlowTint.rgb * m, saturate(_LampGlowTintAmount));
                o.color = float4(c * (_Intensity * _LampGlowLevel * shrink * lerp(0.25, 1.0, near)), 1.0);
                o.corner = v.corner;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float d2 = dot(i.corner, i.corner);
                if (d2 >= 1.0) discard;
                // 芯（明るい中心）と、ふんわりした外側
                float core = exp(-d2 * 18.0);
                float halo = (1.0 - d2) * (1.0 - d2) * 0.35;
                float3 c = i.color.rgb * (core + halo);
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                c *= ComputeFogIntensity(i.fog);
            #endif
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
