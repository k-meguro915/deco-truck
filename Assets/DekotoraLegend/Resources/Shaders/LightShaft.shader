// 車庫の照明の光の筋（空気中のほこりに光が当たって見える柱）。照明器具の下の円すい台の面に描く、加算合成。
// uv.y：0 が上（器具）・1 が下（床）。面を斜めから見る所ほど薄くして、縁をぼかす（法線と視線の向き）。
Shader "Dekotora/LightShaft"
{
    Properties
    {
        _Color ("色", Color) = (1, 0.97, 0.92, 1)
        _Intensity ("強さ", Float) = 0.05
        _NearFade ("近くで消える距離(m)", Float) = 3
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _NearFade;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 posWS : TEXCOORD2; };
            V vert(A v)
            {
                V o;
                o.posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos - i.posWS;
                float dist = length(toCam);
                float facing = abs(dot(normalize(i.normalWS), toCam / dist));
                float edge = facing * facing;                              // 縁（面を横から見る所）ほど薄い
                float h = i.uv.y;
                float along = pow(saturate(1.0 - h), 1.4) * smoothstep(0.0, 0.08, h);   // 下ほど薄い。器具の直下も少しぼかす
                float nearK = saturate((dist - _NearFade) / (_NearFade * 2.0));         // カメラが筋の中・すぐそばなら消す
                float a = edge * along * nearK * _Intensity;
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
