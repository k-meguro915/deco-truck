// デコトラの電飾の球。電球ごとの値（2つ目のUV = BulbData）を見て、点灯パターンと故障を表す。
//   uv1.x = 流れる順番（前→後ろ、中央→外側）
//   uv1.y = 電球ごとの乱数(0〜1) + 交互点灯の組 × 2。電球でない頂点は -1（常に点灯）
// _DekoTime は DecoLightShow が毎フレーム渡す時刻（撮影モードで時間を止めても光は動く）
Shader "Dekotora/DecoBulb"
{
    Properties
    {
        [MainColor] _BaseColor ("色", Color) = (1, 0.55, 0.08, 1)
        [HDR] _EmissionColor ("光", Color) = (7, 3.8, 0.5, 1)
        _DekoPattern ("点灯パターン", Float) = 0
        _DekoDamage ("故障 0〜1", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "DecoBulb"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _EmissionColor;
                float _DekoPattern;
                float _DekoDamage;
            CBUFFER_END
            float _DekoTime;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 bulb : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                nointerpolation float level : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            float Hash(float x) { return frac(sin(x * 91.3458) * 47453.5453); }

            // 0 常時点灯 / 1 流れる / 2 点滅 / 3 交互 / 4 ゆらめき / 5 きらめき
            float PatternLevel(float flow, float id, float parity, float t, float mode)
            {
                float lv = 1.0;
                if (mode > 0.5 && mode < 1.5)
                {
                    float w = frac(flow * 0.5 - t * 1.4);
                    float on = smoothstep(0.0, 0.05, w) * (1.0 - smoothstep(0.32, 0.45, w));
                    lv = lerp(0.1, 1.0, on);
                }
                else if (mode < 2.5 && mode > 1.5)
                {
                    lv = frac(t * 1.25) < 0.55 ? 1.0 : 0.06;
                }
                else if (mode < 3.5 && mode > 2.5)
                {
                    float phase = frac(t * 1.1) < 0.5 ? 0.0 : 1.0;
                    lv = abs(phase - parity) < 0.5 ? 1.0 : 0.07;
                }
                else if (mode < 4.5 && mode > 3.5)
                {
                    float s = 0.5 + 0.5 * sin(t * 2.6 - flow * 0.9);
                    lv = 0.12 + 0.88 * s * s;
                }
                else if (mode > 4.5)
                {
                    float k = Hash(id * 113.0 + floor(t * 7.0 + id * 3.0));
                    lv = k > 0.5 ? 1.0 : 0.12;
                }
                return lv;
            }

            // 損傷が増えるほど、切れた球と、ちらつく球が増える
            float DamageLevel(float id, float t)
            {
                float dead = _DekoDamage * 0.55;
                if (id < dead) return 0.0;
                if (id < dead + 0.22 * _DekoDamage)
                {
                    float f = Hash(id * 57.0 + floor(t * 18.0));
                    return f > 0.45 ? 1.0 : 0.04;
                }
                return 1.0;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p.positionWS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                float lv = 1.0;
                if (v.bulb.y >= 0.0)
                {
                    float parity = v.bulb.y >= 2.0 ? 1.0 : 0.0;
                    float id = frac(v.bulb.y);
                    lv = PatternLevel(v.bulb.x, id, parity, _DekoTime, _DekoPattern) * DamageLevel(id, _DekoTime);
                }
                o.level = lv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 vd = normalize(i.viewWS);
                float ndv = saturate(dot(n, vd));
                // 消えているときは色付きガラスの球。点くと中心ほど白っぽく強く光る
                float3 glass = _BaseColor.rgb * 0.1 + pow(1.0 - ndv, 4.0) * 0.12;
                float core = lerp(0.65, 1.25, ndv);
                float3 glow = _EmissionColor.rgb * i.level * core + i.level * ndv * ndv * 0.6;
                float3 c = glass + glow;
                c = MixFog(c, i.fog);
                return half4(c, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.n = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
