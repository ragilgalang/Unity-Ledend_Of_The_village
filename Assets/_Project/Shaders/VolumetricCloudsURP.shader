Shader "Eldara/VolumetricCloudsURP"
{
    // Shader Awan Volumetrik HD Realistis URP untuk langit Desa Eldara:
    // - Proyeksi kubah atmosfer melengkung (perspektif nyata hingga cakrawala tanpa tepi patah)
    // - 6-oktaf domain-warped FBM cumulus + lapisan awan cirrus halus di ketinggian tinggi
    // - Self-shadowing 3-langkah arah matahari + Henyey-Greenstein silver lining
    // - Transisi mulus siang / fajar / senja / malam & mendung badai hujan
    Properties
    {
        _CloudTopColor    ("Cloud Top Color",    Color) = (1.0, 0.99, 0.97, 1.0)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.58, 0.66, 0.78, 1.0)
        _SunRimColor      ("Sun Rim Color",      Color) = (1.0, 0.93, 0.78, 1.0)
        _HorizonFogColor  ("Horizon Fog Color",  Color) = (0.76, 0.85, 0.96, 1.0)
        _SunDir           ("Sun Direction",      Vector) = (0.4, 0.7, 0.3, 0.0)
        _WindOffset       ("Wind Offset",        Vector) = (0.0, 0.0, 0.0, 0.0)
        _CloudScale       ("Cloud Scale",        Float) = 0.00145
        _CloudAltitude    ("Cloud Altitude",     Float) = 420.0
        _Coverage         ("Cloud Coverage",     Range(0.0, 1.0)) = 0.46
        _Softness         ("Edge Softness",      Range(0.05, 0.8)) = 0.26
        _Density          ("Cloud Density",      Range(0.1, 2.5)) = 1.25
        _CirrusStrength   ("Cirrus Strength",    Range(0.0, 1.0)) = 0.32
        _StormDarkness    ("Storm Darkness",     Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Transparent"
            "Queue"          = "Transparent-100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector"= "True"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex   vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CloudTopColor;
                half4 _CloudShadowColor;
                half4 _SunRimColor;
                half4 _HorizonFogColor;
                float4 _SunDir;
                float4 _WindOffset;
                float _CloudScale;
                float _CloudAltitude;
                float _Coverage;
                float _Softness;
                float _Density;
                float _CirrusStrength;
                float _StormDarkness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos    : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = posInputs.positionCS;
                OUT.worldPos    = posInputs.positionWS;
                return OUT;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            static const float2x2 OCT_ROT = float2x2(0.80, -0.60, 0.60, 0.80);

            float FbmCumulus(float2 p)
            {
                float val = 0.0;
                float amp = 0.50;
                float ampSum = 0.0;
                for (int i = 0; i < 6; i++)
                {
                    float n = ValueNoise(p);
                    float billow = 1.0 - abs(n * 2.0 - 1.0);
                    val += lerp(n, billow, 0.22) * amp;
                    ampSum += amp;
                    p = mul(OCT_ROT, p) * 2.06 + float2(17.1, 31.7);
                    amp *= 0.48;
                }
                return val / ampSum;
            }

            float FbmCirrus(float2 p)
            {
                float val = 0.0;
                float amp = 0.55;
                float ampSum = 0.0;
                for (int i = 0; i < 4; i++)
                {
                    val += ValueNoise(p) * amp;
                    ampSum += amp;
                    p = mul(OCT_ROT, p) * 2.15 + float2(9.2, 13.4);
                    amp *= 0.48;
                }
                return val / ampSum;
            }

            float SampleCumulusDensity(float2 uv, float coverage)
            {
                // Masker makro agar awan terpisah rapi menjadi gugusan cumulus (tidak menggumpal menutupi seluruh langit)
                float macro = ValueNoise(uv * 0.36 + float2(4.2, 9.1));
                macro = smoothstep(0.18, 0.82, macro);

                // Domain warping lembut + evolusi lambat agar tepi awan ikut bergulung hidup saat bergerak
                float2 warp = float2(
                    ValueNoise(uv * 0.72 + float2(3.1, 7.4) + _WindOffset.xy * 0.45),
                    ValueNoise(uv * 0.72 + float2(11.7, 2.3) - _WindOffset.yx * 0.35)
                ) - 0.5;

                float baseNoise = FbmCumulus(uv + warp * 0.42);
                float detail1   = ValueNoise(uv * 4.5 - warp * 0.9);
                float detail2   = ValueNoise(uv * 11.0 + warp * 1.4);

                // Gabungkan bentuk utama dengan masker makro (saat badai/coverage tinggi, masker meluas)
                float shaped = baseNoise * lerp(0.58 + 0.52 * macro, 1.0, saturate((coverage - 0.45) * 1.8));
                shaped -= (detail1 * 0.075 + detail2 * 0.035);

                float threshold = lerp(0.68, 0.24, coverage);
                return smoothstep(threshold, threshold + _Softness, shaped);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 rayDir = normalize(IN.worldPos - _WorldSpaceCameraPos);
                if (rayDir.y <= 0.012)
                    discard;

                // Proyeksi kubah atmosfer melengkung dengan paralaks halus agar stabil saat berpindah/teleport
                float domeDist = _CloudAltitude / (rayDir.y + 0.16);
                float2 worldXZ = _WorldSpaceCameraPos.xz * 0.30 + rayDir.xz * domeDist;
                float2 uv = worldXZ * _CloudScale + _WindOffset.xy;

                float horizonFade = smoothstep(0.015, 0.23, rayDir.y);

                // 1. Lapisan utama: Awan Cumulus HD volumetrik
                float dens = SampleCumulusDensity(uv, _Coverage);

                // 2. Self-shadowing 3 langkah ke arah matahari
                float3 sunDir = normalize(_SunDir.xyz);
                float2 sunStep = sunDir.xz * (0.14 / max(0.28, abs(sunDir.y) + 0.35));
                float d1 = SampleCumulusDensity(uv + sunStep * 0.65, _Coverage);
                float d2 = SampleCumulusDensity(uv + sunStep * 1.55, _Coverage);
                float d3 = SampleCumulusDensity(uv + sunStep * 2.80, _Coverage);
                float opticalDepth = (d1 * 0.45 + d2 * 0.35 + d3 * 0.20) * _Density;

                // Beer-Powder approximation: puncak awan cerah, bagian bawah bervolume & berbayang
                float beer = exp(-opticalDepth * 1.85);
                float powder = 1.0 - exp(-dens * 3.2);
                float litFactor = saturate(lerp(beer, beer * (0.65 + 0.55 * powder), 0.55));
                litFactor = saturate(litFactor * lerp(1.0, 0.52, _StormDarkness));

                // Silver lining (forward scattering di sekitar matahari)
                float sunDot = saturate(dot(rayDir, sunDir));
                float hgRim = pow(sunDot, 7.0) * (1.0 - dens * 0.55) * (1.0 - _StormDarkness * 0.78);
                float broadGlow = pow(sunDot, 2.2) * 0.22 * (1.0 - _StormDarkness * 0.75);

                half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudTopColor.rgb, litFactor);
                cloudCol += _SunRimColor.rgb * (hgRim * 0.85 + broadGlow * litFactor);

                // 3. Lapisan tinggi: Awan Cirrus tipis menyapu langit
                float2 cirrusUV = worldXZ * (_CloudScale * 0.55) * float2(1.8, 0.75) + _WindOffset.zw;
                float cirrusRaw = FbmCirrus(cirrusUV);
                float cirrusAlpha = smoothstep(0.60, 0.86, cirrusRaw) * _CirrusStrength * (1.0 - _StormDarkness * 0.7) * horizonFade;

                float cumulusAlpha = saturate(dens * (0.94 + _StormDarkness * 0.06)) * horizonFade;
                float finalAlpha = saturate(cumulusAlpha + cirrusAlpha * (1.0 - cumulusAlpha));

                if (finalAlpha <= 0.004)
                    discard;

                half3 cirrusCol = lerp(_CloudTopColor.rgb, _SunRimColor.rgb, 0.35 * sunDot);
                half3 combinedCol = lerp(cirrusCol, cloudCol, saturate(cumulusAlpha / max(0.001, finalAlpha)));

                // Baurkan halus dengan kabut cakrawala di sudut pandang rendah
                float distFog = 1.0 - smoothstep(0.04, 0.34, rayDir.y);
                combinedCol = lerp(combinedCol, _HorizonFogColor.rgb, distFog * 0.58);

                return half4(combinedCol, finalAlpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
