Shader "Eldara/RealisticWater"
{
    // Shader Air Danau, Sungai, Kolam & Sumur Realistis (URP Unity 6.5, tanpa tekstur eksternal):
    //  - Gelombang permukaan 3D trochoidal multi-arah di vertex shader (bergerak nyata & lembut di tepi)
    //  - 6 lapisan riak mengalir (domain-warped FBM wave trains) + kilau kapiler halus (100% bebas grid/kotak!)
    //  - Caustics bawah air organik yang menari mengikuti kemiringan gelombang
    //  - Gradasi kedalaman jernih (toska kristal dangkal -> biru zamrud dalam) via UV1.x
    //  - Pantulan langit Fresnel, sun glitter tajam, pantulan lentera malam, & busa tepi berdenyut alami
    Properties
    {
        _DeepColor       ("Deep Water Color",            Color)          = (0.03, 0.22, 0.36, 0.85)
        _ShallowColor    ("Shallow / Crystal Color",     Color)          = (0.12, 0.58, 0.66, 0.42)
        _FresnelColor    ("Fresnel Sky Color",           Color)          = (0.76, 0.90, 1.00, 1.00)
        _FoamColor       ("Shore Foam Color",            Color)          = (0.94, 0.98, 1.00, 1.00)
        _Smoothness      ("Smoothness",                  Range(0.0, 1.0)) = 0.96
        _WaveSpeed       ("Wave Speed",                  Float)          = 1.15
        _WaveScale       ("Wave Scale",                  Float)          = 0.65
        _WaveStrength    ("Wave Ripple Normal Strength", Range(0.0, 1.5)) = 0.62
        _WaveHeight      ("Vertex Wave Height",          Range(0.0, 0.25)) = 0.042
        _RippleFrequency ("Concentric Ripple Frequency", Float)          = 12.0
        _RippleSpeed     ("Concentric Ripple Speed",     Float)          = 2.0
        _RippleStrength  ("Concentric Ripple Strength",  Range(0.0, 1.0)) = 0.15
        _FoamAmount      ("Shore Foam Amount",           Range(0.0, 1.5)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType"      = "Transparent"
            "RenderPipeline"  = "UniversalPipeline"
            "Queue"           = "Transparent+50"
            "IgnoreProjector" = "True"
        }
        LOD 300
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ELDARA_STATIC_NATURE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float2 shoreUV    : TEXCOORD1; // x = 0(tengah dalam) .. 1(tepi pantai dangkal)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 shoreCrest  : TEXCOORD2; // x = shoreFactor (0..1), y = waveCrest (0..1)
                half   fogFactor   : TEXCOORD3;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 shadowCoord : TEXCOORD4;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _FresnelColor;
                float4 _FoamColor;
                float  _Smoothness;
                float  _WaveSpeed;
                float  _WaveScale;
                float  _WaveStrength;
                float  _WaveHeight;
                float  _RippleFrequency;
                float  _RippleSpeed;
                float  _RippleStrength;
                float  _FoamAmount;
            CBUFFER_END

            // 4 gelombang besar (swell) non-ortogonal di vertex agar permukaan danau beralun 3D nyata
            static const float2 SWELL_DIR[4] = {
                float2( 0.86,  0.51),
                float2(-0.58,  0.81),
                float2( 0.26, -0.96),
                float2( 0.94, -0.34)
            };
            static const float SWELL_LEN[4] = { 12.8, 7.9, 4.9, 3.1 };
            static const float SWELL_AMP[4] = { 0.45, 0.28, 0.17, 0.10 };

            // 6 deret riak mengalir melengkung (domain-warped FBM waves) — 100% bebas pola kotak/grid
            static const float2 RIPPLE_DIR[6] = {
                float2( 0.84,  0.54),
                float2( 0.97,  0.24),
                float2( 0.62,  0.78),
                float2( 0.34,  0.94),
                float2( 0.91, -0.41),
                float2(-0.28,  0.96)
            };
            static const float RIPPLE_FREQ[6]  = { 1.35, 2.08, 3.17, 4.73, 7.11, 10.65 };
            static const float RIPPLE_AMP[6]   = { 0.34, 0.25, 0.18, 0.12, 0.075, 0.045 };
            static const float RIPPLE_SPEED[6] = { 1.15, 1.42, 1.75, 2.15, 2.65, 3.25 };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.53);
                return frac(p.x * p.y);
            }

            float VNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float2 Rot2(float2 p, float c, float s)
            {
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            // Evaluasi gradien analitik 6 lapis riak mengalir + domain-warp antar-oktaf
            void EvaluateFlowingRipples(float2 xz, float t, float sc, out float2 grad, out float crestAccum)
            {
                float2 p = xz * sc;
                // Lengkungan arus angin lembut skala besar agar puncak gelombang berbelok alami
                float windBend = VNoise(xz * 0.18 + float2(t * 0.09, t * 0.06)) * 1.15;

                grad = float2(0.0, 0.0);
                crestAccum = 0.0;
                float ampSum = 0.0;

                [unroll]
                for (int k = 0; k < 6; k++)
                {
                    float2 d  = RIPPLE_DIR[k];
                    float  f  = RIPPLE_FREQ[k];
                    float  a  = RIPPLE_AMP[k];
                    float  ph = dot(p, d) * f - t * RIPPLE_SPEED[k] + windBend + (float)k * 1.73;
                    float  w  = exp(sin(ph) - 1.0); // Lembah membulat halus, puncak riak cair tajam
                    float  dw = w * cos(ph);

                    grad       += d * (dw * f * a);
                    crestAccum += w * a;
                    ampSum     += a;

                    // Domain-warp progresif: membelokkan koordinat oktaf berikut mengikuti lereng riak
                    p -= d * (dw * a * 0.62);
                }
                crestAccum /= max(ampSum, 0.0001);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float shore  = saturate(input.shoreUV.x);
                float damp   = lerp(1.0, 0.08, shore);

                float3 wn    = float3(0.0, 1.0, 0.0);
                float  crest = 0.5;

                #if !defined(_ELDARA_STATIC_NATURE)
                float t    = _Time.y * max(0.05, _WaveSpeed);
                float3 disp = float3(0.0, 0.0, 0.0);
                float sumA  = 0.0001;

                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float2 d  = SWELL_DIR[i];
                    float  k  = 6.2831853 / SWELL_LEN[i];
                    float  w  = sqrt(9.81 * k) * 0.78;
                    float  A  = SWELL_AMP[i] * _WaveHeight * damp;
                    float  ph = k * dot(d, posWS.xz) - w * t;
                    float  s  = sin(ph);
                    float  c  = cos(ph);

                    // Gerstner ringan (orbital horizontal tipis + elevasi vertikal) agar alunan realistis
                    disp.x += d.x * (0.28 * A * c);
                    disp.z += d.y * (0.28 * A * c);
                    disp.y += A * s;

                    wn.x -= d.x * k * A * c * 1.5;
                    wn.z -= d.y * k * A * c * 1.5;
                    sumA += A;
                }

                posWS += disp;
                wn     = normalize(wn);
                crest  = saturate(disp.y / sumA * 0.5 + 0.5);
                #endif

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS   = wn;
                o.shoreCrest = float2(shore, crest);
                o.fogFactor  = ComputeFogFactor(o.positionCS.z);
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                VertexPositionInputs posInputs;
                ZERO_INITIALIZE(VertexPositionInputs, posInputs);
                posInputs.positionWS = posWS;
                posInputs.positionCS = o.positionCS;
                o.shadowCoord = GetShadowCoord(posInputs);
                #endif
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);

                float3 posWS  = i.positionWS;
                float3 camVec = _WorldSpaceCameraPos - posWS;
                float  dist   = length(camVec);
                float3 V      = camVec / max(dist, 0.0001);
                bool   above  = _WorldSpaceCameraPos.y >= posWS.y - 0.02;

                float shore = i.shoreCrest.x;
                float crest = i.shoreCrest.y;

                // 1. Normal permukaan air = alunan 3D + 6 lapis riak mengalir organik (memudar halus di kejauhan)
                float3 N         = normalize(i.normalWS);
                float  foamNoise = 0.5;
                float  caustics  = 0.0;
                float  ripCrest  = 0.5;
                float  t         = _Time.y * max(0.05, _WaveSpeed);

                #if !defined(_ELDARA_STATIC_NATURE)
                // Pengaman kompatibilitas: bila material lama masih menyimpan _WaveScale ~7.0, skalakan otomatis
                float sc = (_WaveScale > 3.0) ? clamp(_WaveScale * 0.095, 0.45, 1.10) : clamp(_WaveScale, 0.25, 2.20);
                float rippleFade = saturate(1.0 - dist / 95.0);

                float2 grad;
                EvaluateFlowingRipples(posWS.xz, t, sc, grad, ripCrest);

                // Riak kapiler mikro terotasi untuk kilau hidup saat dilihat dekat
                float microFade = saturate(1.0 - dist / 35.0);
                if (microFade > 0.01)
                {
                    float2 mp1 = Rot2(posWS.xz, 0.80, -0.60) * (sc * 5.2) + float2(t * 0.65, t * 0.42);
                    float2 mp2 = Rot2(posWS.xz, 0.45,  0.89) * (sc * 8.4) + float2(-t * 0.55, t * 0.72);
                    float  m0  = VNoise(mp1) * 0.6 + VNoise(mp2) * 0.4;
                    float  mx  = VNoise(mp1 + float2(0.18, 0.0)) * 0.6 + VNoise(mp2 + float2(0.18, 0.0)) * 0.4;
                    float  mz  = VNoise(mp1 + float2(0.0, 0.18)) * 0.6 + VNoise(mp2 + float2(0.0, 0.18)) * 0.4;
                    grad += float2(mx - m0, mz - m0) * (1.35 * microFade);
                }

                float nStr = _WaveStrength * 0.24 * rippleFade;
                N = normalize(float3(N.x - grad.x * nStr, N.y, N.z - grad.y * nStr));

                // Jaringan cahaya caustics bawah air yang menari mengikuti kemiringan riak
                float2 cWarp = grad * 0.28;
                float  cA = VNoise(Rot2(posWS.xz, 0.86,  0.50) * 1.15 + cWarp + float2( t * 0.30,  t * 0.18));
                float  cB = VNoise(Rot2(posWS.xz, 0.48, -0.88) * 1.58 - cWarp + float2(-t * 0.24,  t * 0.28));
                float  ridge = 1.0 - abs(cA - cB) * 2.55;
                caustics = pow(saturate(ridge), 4.0) * (0.14 + 0.22 * shore) * rippleFade;

                foamNoise = VNoise(Rot2(posWS.xz, 0.92, 0.39) * 1.75 + float2( t * 0.22, -t * 0.14)) * 0.62
                          + VNoise(Rot2(posWS.xz, 0.39,-0.92) * 4.20 + float2(-t * 0.28,  t * 0.24)) * 0.38;
                #endif

                if (!above) N = -N;

                // 2. Pencahayaan utama + bayangan lembut (aman untuk URP Forward & Forward+)
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                Light mainLight = GetMainLight(i.shadowCoord);
                #else
                Light mainLight = GetMainLight();
                #endif
                float3 L        = mainLight.direction;
                float3 lightCol = mainLight.color;
                float  shadow   = lerp(0.60, 1.0, mainLight.shadowAttenuation);

                // 3. Gradasi warna kedalaman jernih: biru zamrud dalam -> toska kristal di tepi dangkal
                float NdotV   = saturate(dot(N, V));
                float fresnel = lerp(0.035, 0.94, pow(1.0 - NdotV, 4.6));

                float shallowMix = saturate(shore * 0.92 + (1.0 - NdotV) * 0.10);
                float3 waterCol  = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallowMix);
                float  baseAlpha = lerp(_DeepColor.a,   _ShallowColor.a,   shallowMix);

                // Efek tembus cahaya (subsurface turquoise) di puncak alunan gelombang & riak
                float ndl = saturate(dot(N, L));
                float wavePeak = saturate(crest * 0.55 + ripCrest * 0.45);
                float sss = pow(saturate(dot(V, -L + N * 0.45)), 3.0) * 0.28 + wavePeak * 0.14;
                float3 bodyCol = waterCol * (0.56 + 0.44 * ndl * shadow) * (0.68 + 0.32 * saturate(lightCol))
                               + _ShallowColor.rgb * (sss + caustics) * lightCol * 0.72;

                // 4. Pantulan langit + lingkungan sekitar (Fresnel)
                float3 R = reflect(-V, N);
                float  skyT = saturate(R.y);
                float3 skyReflect = lerp(_FresnelColor.rgb * 0.96, float3(0.28, 0.56, 0.88), pow(skyT, 0.58));
                float3 envReflect = lerp(skyReflect, SampleSH(R) * 1.10 + skyReflect * 0.38, 0.32);

                // 5. Kilau matahari (sun glitter tajam di puncak riak) + kilau lebar lembut
                float sunDot  = saturate(dot(R, L));
                float specPow = lerp(140.0, 560.0, _Smoothness);
                float glitter = pow(sunDot, specPow) * 3.0 + pow(sunDot, 34.0) * 0.16;
                float3 specCol = lightCol * glitter * shadow;

                // 6. Pantulan cahaya lentera dermaga & jembatan di malam hari (aman Forward & Forward+)
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData;
                ZERO_INITIALIZE(InputData, inputData);
                inputData.positionWS              = posWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addL = GetAdditionalLight(lightIndex, posWS);
                    float3 addH = normalize(addL.direction + V);
                    float addSp = pow(saturate(dot(N, addH)), 96.0) * 1.85;
                    specCol += addL.color * (addSp * addL.distanceAttenuation * addL.shadowAttenuation);
                LIGHT_LOOP_END
                #endif

                // 7. Busa tepi pantai halus berdenyut mengalir ke bibir danau
                float lap1 = sin(shore * 14.0 - t * 2.1 + foamNoise * 3.6) * 0.5 + 0.5;
                float lap2 = sin(shore * 9.0  - t * 1.4 - foamNoise * 2.4) * 0.5 + 0.5;
                float shoreRim  = smoothstep(0.62, 0.95, shore);
                float foamLace  = smoothstep(0.32, 0.72, foamNoise + 0.14);
                float shoreFoam = shoreRim * (0.28 + 0.72 * max(lap1 * lap1, lap2 * 0.65)) * foamLace * _FoamAmount;

                float3 finalCol;
                float  finalAlpha;
                if (above)
                {
                    finalCol   = lerp(bodyCol, envReflect, fresnel * 0.80) + specCol;
                    finalAlpha = saturate(lerp(baseAlpha, 0.96, fresnel * 0.74) + glitter * 0.35);
                }
                else
                {
                    finalCol   = bodyCol * 0.62 + envReflect * 0.14 + specCol * 0.35;
                    finalAlpha = 0.52;
                }

                float3 foamLit = _FoamColor.rgb * (0.78 + 0.22 * ndl);
                finalCol   = lerp(finalCol, foamLit, saturate(shoreFoam));
                finalAlpha = max(finalAlpha, shoreFoam * 0.82);

                // Tepi paling luar memudar lembut menyatu dengan pasir tepi danau
                finalAlpha *= 1.0 - smoothstep(0.94, 1.0, shore) * 0.58;

                finalCol = MixFog(finalCol, i.fogFactor);
                return half4(finalCol, saturate(finalAlpha));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
