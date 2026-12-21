// 電飾が路面を照らす光（GroundGlow）：路面のすぐ上に置いた板に、加算で色を重ねる。
// 板の形（UV -1〜1）に沿った角の丸い四角で、内側はほぼ一定、外側へなめらかに消える。
// 頂点カラー：rgb が光の色、a が強さ。
Shader "Dekotora/GroundGlow"
{
    Properties
    {
        _Intensity ("強さ", Float) = 1
        _Inner ("一定に光る内側の割合", Range(0, 0.95)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
                float _Inner;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            V vert(A v)
            {
                V o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 d = abs(i.uv * 2.0 - 1.0);
                // 角の丸い四角：内側（_Inner）までは 1、そこから外へ 0 に
                float2 q = max(d - _Inner, 0.0) / max(1.0 - _Inner, 1e-3);
                float f = saturate(1.0 - length(q));
                f = f * f * (3.0 - 2.0 * f);
                return half4(i.color.rgb * (f * i.color.a * _Intensity), 0);
            }
            ENDHLSL
        }
    }
}
