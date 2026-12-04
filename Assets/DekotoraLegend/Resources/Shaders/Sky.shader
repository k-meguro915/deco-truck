// 空（スカイボックス）。朝・昼・夕方・夜をこの1つで描くので、時間帯が移るときに材質ごとなめらかに混ざる。
//  ・天頂・地平・地面の3色のグラデーション
//  ・地平の照り返し（夜の街明かりがぼんやり空を照らす・夕焼け）
//  ・太陽（夜は月）の円盤とまわりの光。向きと色は EnvironmentApplier がシェーダーの共通の値（_DekoSunDir・_DekoSunColor）で渡す
//  ・星（ちらちら瞬く。地平の近くでは薄く）
//  ・天気：曇り（_DekoSkyOvercast）で星・太陽を隠して霧の色に寄せ、霧（_DekoSkyFog）で地平から霧の色に沈める
Shader "Dekotora/Sky"
{
    Properties
    {
        _ZenithColor ("天頂の色", Color) = (0.25, 0.45, 0.85, 1)
        _HorizonColor ("地平の色", Color) = (0.72, 0.8, 0.9, 1)
        _GroundColor ("地面の色", Color) = (0.4, 0.4, 0.38, 1)
        _HorizonSharpness ("地平の色の広がり（大きいほど地平だけ）", Range(0.1, 8)) = 0.6
        _HorizonGlowColor ("地平の照り返しの色（街明かり・夕焼け）", Color) = (0, 0, 0, 1)
        _HorizonGlowHeight ("地平の照り返しの高さ", Range(0.01, 1)) = 0.12
        _SunDisk ("太陽・月の円盤の明るさ", Range(0, 60)) = 20
        _SunSize ("太陽・月の円盤の大きさ（ラジアン）", Range(0.002, 0.1)) = 0.03
        _SunGlow ("太陽・月のまわりの光", Range(0, 3)) = 0.5
        _StarIntensity ("星の明るさ（0 で星なし）", Range(0, 6)) = 0
        _StarDensity ("星の細かさ", Range(20, 400)) = 140
        _StarAmount ("星の多さ", Range(0, 1)) = 0.12
        _Exposure ("全体の明るさ", Range(0, 4)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor, _HorizonColor, _GroundColor, _HorizonGlowColor;
                float _HorizonSharpness, _HorizonGlowHeight;
                float _SunDisk, _SunSize, _SunGlow;
                float _StarIntensity, _StarDensity, _StarAmount;
                float _Exposure;
            CBUFFER_END

            // EnvironmentApplier が入れる共通の値
            float4 _DekoSunDir;      // 太陽（夜は月明かり）のある向き
            float4 _DekoSunColor;    // 色 × 強さ
            float _DekoSkyFog;       // 霧の濃さ 0〜1
            float _DekoSkyOvercast;  // 曇り 0〜1

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            V vert(A v)
            {
                V o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Stars(float3 d)
            {
                float3 p = d * _StarDensity;
                float3 cell = floor(p);
                float3 f = frac(p);
                float has = step(1.0 - _StarAmount, Hash(cell));
                float3 at = 0.25 + 0.5 * float3(Hash(cell + 11.0), Hash(cell + 23.0), Hash(cell + 37.0));
                float dist = length(f - at);
                float size = lerp(0.06, 0.16, Hash(cell + 51.0));
                float star = saturate(1.0 - dist / size);
                star *= star;
                float bright = lerp(0.3, 1.0, Hash(cell + 71.0));
                float twinkle = 0.75 + 0.25 * sin(_Time.y * (1.5 + 3.0 * Hash(cell + 91.0)) + Hash(cell) * 40.0);
                return has * star * bright * twinkle;
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = d.y;

                // 空のグラデーション（下半分は地面の色へ）
                float3 col = up >= 0.0
                    ? lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(up), _HorizonSharpness))
                    : lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-up * 6.0));
                // 地平の照り返し（街明かり・夕焼け）
                col += _HorizonGlowColor.rgb * exp(-abs(up) / _HorizonGlowHeight);

                float clear = 1.0 - saturate(_DekoSkyOvercast);

                // 星（地平の近くと地面の下には出さない）
                col += Stars(d) * _StarIntensity * saturate(up * 5.0) * clear * clear;

                // 太陽（夜は月）
                float3 sunDir = normalize(_DekoSunDir.xyz + float3(0, 1e-5, 0));
                float c = dot(d, sunDir);
                float ang = acos(clamp(c, -1.0, 1.0));
                float disk = 1.0 - smoothstep(_SunSize * 0.8, _SunSize, ang);
                float glow = pow(saturate(c), 48.0) + 0.25 * pow(saturate(c), 6.0);
                col += _DekoSunColor.rgb * (disk * _SunDisk + glow * _SunGlow) * clear * step(-0.02, up);

                // 曇り：霧の色（少し暗く）に寄せる　霧：地平から霧の色に沈める
                float3 fogCol = unity_FogColor.rgb;
                col = lerp(col, fogCol * 0.9, saturate(_DekoSkyOvercast) * 0.75);
                col = lerp(col, fogCol, saturate(_DekoSkyFog) * (1.0 - saturate(up) * 0.55));

                return half4(col * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
