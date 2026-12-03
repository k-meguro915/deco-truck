// 煙用：ふわっとした半透明の丸。頂点カラー（パーティクルの色）で色と濃さ
Shader "Dekotora/ParticleSmoke"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float a = frac(sin(dot(i, float2(127.1, 311.7))) * 43758.5);
                float b = frac(sin(dot(i + float2(1, 0), float2(127.1, 311.7))) * 43758.5);
                float c = frac(sin(dot(i + float2(0, 1), float2(127.1, 311.7))) * 43758.5);
                float d = frac(sin(dot(i + float2(1, 1), float2(127.1, 311.7))) * 43758.5);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }
            V vert(A v)
            {
                V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.color = v.color; o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 d = i.uv * 2.0 - 1.0;
                float r = saturate(1.0 - length(d));
                float n = Noise(i.uv * 5.0 + i.color.a * 3.0) * 0.6 + Noise(i.uv * 11.0) * 0.4;
                float a = smoothstep(0.0, 0.7, r) * (0.55 + 0.45 * n) * i.color.a;
                float3 c = MixFog(i.color.rgb, i.fog);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
