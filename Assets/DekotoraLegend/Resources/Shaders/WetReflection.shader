// 濡れた路面の照り返し。路面の上に「足し算」で重ねて描く。
// _DekoReflTex（路面を鏡にした映像）を画面の位置で読み、
// 水たまりの模様・見る角度（浅いほど強く映る）・縦の光の筋を付ける。
Shader "Dekotora/WetReflection"
{
    Properties
    {
        _WetTex ("Wet Mask (R=puddle, GB=ripple)", 2D) = "white" {}
        _Strength ("Strength", Float) = 1.0
        _WetScale ("Wet Scale", Float) = 0.03
        _Streak ("Streak Length", Float) = 0.01
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "WetReflection"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_WetTex);      SAMPLER(sampler_WetTex);
            TEXTURE2D(_DekoReflTex); SAMPLER(sampler_DekoReflTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _WetTex_ST;
                float _Strength;
                float _WetScale;
                float _Streak;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos  : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.screenPos.xy / i.screenPos.w;
                float2 wuv = i.positionWS.xz * _WetScale;
                half wet = SAMPLE_TEXTURE2D(_WetTex, sampler_WetTex, wuv).r;
                half2 rip = SAMPLE_TEXTURE2D(_WetTex, sampler_WetTex, wuv * 9.0).gb * 2.0 - 1.0;

                // 乾いた所ほど反射がゆらぐ・ぼける
                uv += rip * 0.006 * (1.0 - wet);
                float lod = lerp(3.0, 0.6, wet);

                // 見る角度：路面をすれすれに見るほど強く映る（フレネル）
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half fres = 0.06 + 0.94 * pow(1.0 - saturate(V.y), 4.0);

                // 縦の光の筋（濡れた路面で街灯やテールランプが縦に伸びて映る）
                half3 col = 0;
                half wsum = 0;
                [unroll]
                for (int k = 0; k < 7; k++)
                {
                    float o = _Streak * k * (1.0 + (1.0 - wet));
                    half w = exp(-0.55 * k);
                    col += SAMPLE_TEXTURE2D_LOD(_DekoReflTex, sampler_DekoReflTex, uv + float2(0, o), lod).rgb * w;
                    col += SAMPLE_TEXTURE2D_LOD(_DekoReflTex, sampler_DekoReflTex, uv - float2(0, o), lod).rgb * w * 0.35;
                    wsum += w * 1.35;
                }
                col /= wsum;

                half amount = _Strength * fres * lerp(0.28, 1.0, wet);
                col *= amount;
                col *= ComputeFogIntensity(i.fogFactor);   // 遠くは霧で薄く
                return half4(max(col, 0), 1);
            }
            ENDHLSL
        }
    }
}
