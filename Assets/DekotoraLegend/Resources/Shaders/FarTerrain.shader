// 遠くの山なみと街明かり。霧で消えないように、霧の代わりに距離で空の色を混ぜる（空気遠近）。
// 頂点カラーの a が 1 の点は「明かり」として自分で光る（昼は消す）。
// 昼の明るさ（_DekoDaylight）が 0 より大きいと昼：標高と斜面の向きで、田畑・森・岩・雪の色を付け、太陽で陰影を付ける。
// 昼の明るさ・太陽の向きと色・空の色（霧の色）は、EnvironmentApplier が渡す共通の値を読む（時間帯や天気を変えたらそのまま付いてくる）。
Shader "Dekotora/FarTerrain"
{
    Properties
    {
        _SkyColor ("Sky", Color) = (0.035, 0.04, 0.085, 1)
        _HazeFar ("Haze distance", Float) = 7000
        _Day ("Daylight", Range(0, 1)) = 0
        _SunDir ("Sun direction (to sun)", Vector) = (0.3, 0.6, 0.4, 0)
        _SunColor ("Sun color", Color) = (1, 0.97, 0.92, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _SkyColor;
                float _HazeFar;
                float _Day;
                float4 _SunDir;
                float4 _SunColor;
            CBUFFER_END
            float _DekoDaylight;
            float4 _DekoSunDir;
            float4 _DekoSunColor;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float4 color : COLOR; float3 nrm : TEXCOORD0; float3 wpos : TEXCOORD1; float2 urb : TEXCOORD2; };
            V vert(A v)
            {
                V o;
                o.wpos = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.wpos);
                o.nrm = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.urb = v.uv;
                return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }
            half4 frag(V i) : SV_Target
            {
                float dist = distance(i.wpos, _WorldSpaceCameraPos);
                float dayK = saturate(_DekoDaylight * 4.0);
                float3 skyColor = unity_FogColor.rgb;
                float hazeFar = _HazeFar * lerp(1.0, 2.0, dayK);   // 昼は空気が澄んで遠くまで見える
                float3 n = normalize(i.nrm);
                if (i.color.a > 0.5)
                {
                    clip(0.5 - dayK);
                    // 街明かり：遠いほど小さく弱く見える
                    float haze0 = saturate(dist / hazeFar);
                    float k = lerp(1.0, 0.35, haze0);
                    return half4(i.color.rgb * 3.0 * k, 1);
                }
                // ---- 夜：月明かりがわずかに当たる斜面 ----
                float3 moon = normalize(float3(-0.35, 0.6, 0.45));
                float litN = saturate(dot(n, moon)) * 0.55 + 0.25;
                float3 night = i.color.rgb * litN;
                night = lerp(night, skyColor * 0.85, saturate(dist / hazeFar) * 0.75);

                // ---- 昼：標高（ゲームの高さ。実際の 1/10）と傾きで地面の色を決める ----
                float h = i.wpos.y;
                float slope = 1.0 - saturate(n.y);
                float nz = Noise(i.wpos.xz * 0.004) * 0.6 + Noise(i.wpos.xz * 0.02) * 0.4;
                float3 field = lerp(float3(0.34, 0.36, 0.22), float3(0.42, 0.40, 0.30), nz);    // 平地（田畑・街）
                float3 town = lerp(float3(0.42, 0.42, 0.42), float3(0.5, 0.48, 0.45), nz);
                float3 forest = lerp(float3(0.10, 0.17, 0.08), float3(0.16, 0.22, 0.10), nz);  // 山の森
                float3 rock = float3(0.36, 0.33, 0.30);
                float3 snow = float3(0.92, 0.94, 0.98);
                // 街：区画ごとに屋根の色を変え、区画のあいだは道（灰色）。ところどころ公園の緑
                float2 cp = i.wpos.xz / 70.0;
                float2 fc = frac(cp);
                float street = max(step(fc.x, 0.1), step(fc.y, 0.1));
                float2 lot = floor(cp * 3.0);
                float rid = Hash(lot), rid2 = Hash(lot + 17.3);
                float3 roof = lerp(float3(0.27, 0.27, 0.28), float3(0.4, 0.39, 0.37), rid);
                if (rid2 > 0.92) roof = float3(0.26, 0.31, 0.34);          // 青い屋根・トタン
                else if (rid2 < 0.05) roof = float3(0.36, 0.27, 0.24);    // 赤茶の瓦
                roof *= 0.9 + 0.2 * Noise(i.wpos.xz * 0.08);
                float park = smoothstep(0.68, 0.75, Noise(i.wpos.xz * 0.0025 + 3.1));
                town = lerp(roof, float3(0.17, 0.17, 0.18), street * 0.9);
                town = lerp(town, forest * 1.2, park);
                float townW = saturate(i.urb.x * 6.0 + (1.0 - smoothstep(2.0, 8.0, h)) * 0.6);
                float3 c = lerp(field, town, townW);
                c = lerp(c, forest, smoothstep(4.0, 14.0, h + nz * 4.0));
                c = lerp(c, rock, smoothstep(0.55, 0.85, slope) * 0.6 + smoothstep(150.0, 220.0, h) * 0.6);
                c = lerp(c, snow, smoothstep(200.0, 260.0, h + nz * 20.0) * (1.0 - smoothstep(0.75, 0.95, slope)));
                float3 sun = normalize(_DekoSunDir.xyz);
                float ndl = saturate(dot(n, sun));
                float3 sunC = _DekoSunColor.rgb * 0.7;
                sunC *= min(1.0, 1.2 / max(max(sunC.r, sunC.g), max(sunC.b, 1e-4)));   // 強すぎる太陽で山が白飛びしないように
                float3 day = c * (sunC * ndl * 1.05 + unity_AmbientSky.rgb * 0.6);
                // 空気遠近：遠い山ほど空の色に溶ける
                float aerial = 1.0 - exp(-dist / hazeFar);
                day = lerp(day, skyColor, saturate(aerial * 0.92));

                return half4(lerp(night, day, dayK), 1);
            }
            ENDHLSL
        }
    }
}
