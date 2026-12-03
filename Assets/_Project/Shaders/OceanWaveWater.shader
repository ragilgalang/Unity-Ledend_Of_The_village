Shader "Eldara/OceanWaveWater"
{
    // Air laut realistis (URP, tanpa tekstur & tanpa depth texture):
    //  - 4 gelombang Gerstner (ombak bergulung, puncak lancip) yang bergerak terus
    //  - Riak halus procedural berlapis yang bergeser (normal detail)
    //  - Warna menurut kedalaman (turquoise dangkal -> biru tua dalam) dari data kedalaman di UV1.x
    //  - Fresnel + pantulan langit + kilau matahari (sun glitter)
    //  - Busa di puncak ombak & busa ombak pecah berdenyut di tepi pantai
    //  - Tampak dari dalam air (kamera menyelam) memakai warna bawah air
    Properties
    {
        _ShallowColor   ("Shallow Color",   Color) = (0.22, 0.80, 0.80, 0.50)
        _DeepColor      ("Deep Color",      Color) = (0.02, 0.20, 0.42, 0.93)
        _FoamColor      ("Foam Color",      Color) = (0.95, 0.98, 1.00, 1.00)
        _SkyHorizon     ("Sky Horizon",     Color) = (0.72, 0.84, 0.95, 1.00)
        _SkyZenith      ("Sky Zenith",      Color) = (0.25, 0.50, 0.86, 1.00)
        _WaveHeight     ("Wave Height",     Range(0.0, 2.5)) = 0.55
        _WaveSpeed      ("Wave Speed",      Range(0.0, 3.0)) = 1.0
        _Choppy         ("Choppiness",      Range(0.0, 1.0)) = 0.60
        _DepthFalloff   ("Depth Falloff",   Range(0.02, 1.0)) = 0.16
        _NormalStrength ("Ripple Strength", Range(0.0, 2.0)) = 0.85
        _SpecPower      ("Sun Glint Power", Range(16.0, 1500.0)) = 520.0
        _FoamAmount     ("Foam Amount",     Range(0.0, 2.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Transparent"
            "Queue"          = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _FoamColor;
                float4 _SkyHorizon;
                float4 _SkyZenith;
                float  _WaveHeight;
                float  _WaveSpeed;
                float  _Choppy;
                float  _DepthFalloff;
                float  _NormalStrength;
                float  _SpecPower;
                float  _FoamAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float2 depthUV    : TEXCOORD1; // x = kedalaman air di titik ini (meter, negatif = daratan)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 depthCrest : TEXCOORD2; // x = depth, y = crest (0..1)
                half   fogFactor  : TEXCOORD3;
            };

            // ───────────────────────── Gelombang Gerstner ─────────────────────────
            // Arah, panjang gelombang, & amplitudo relatif untuk 4 gelombang utama
            static const float2 WAVE_DIR[4] = { float2(1.0, 0.28), float2(-0.55, 0.85), float2(0.18, -1.0), float2(0.92, 0.74) };
            static const float  WAVE_LEN[4] = { 42.0, 23.0, 12.5, 6.8 };
            static const float  WAVE_AMP[4] = { 0.50, 0.30, 0.15, 0.08 };

            // Mengembalikan displacement (xyz) & normal (lewat out) untuk posisi dunia xz
            float3 GerstnerWaves(float2 xz, float t, float damp, out float3 normalOut, out float sumAmp)
            {
                float3 disp = float3(0, 0, 0);
                float3 n = float3(0, 1, 0);
                sumAmp = 0.0001;

                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float2 d = normalize(WAVE_DIR[i]);
                    float k  = 6.2831853 / WAVE_LEN[i];
                    float w  = sqrt(9.81 * k) * _WaveSpeed;
                    float A  = WAVE_AMP[i] * _WaveHeight * damp;
                    float ph = k * dot(d, xz) - w * t;
                    float s  = sin(ph);
                    float c  = cos(ph);

                    disp.x += _Choppy * A * d.x * c;
                    disp.z += _Choppy * A * d.y * c;
                    disp.y += A * s;

                    n.x -= d.x * k * A * c;
                    n.z -= d.y * k * A * c;
                    n.y -= _Choppy * k * A * s;
                    sumAmp += A;
                }
                normalOut = normalize(n);
                return disp;
            }

            // ───────────────────────── Noise procedural untuk riak & busa ─────────────────────────
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float VNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Tinggi riak berlapis yang bergeser ke arah berbeda
            float RippleHeight(float2 p, float t)
            {
                float h  = VNoise(p * 0.85 + float2( t * 0.32,  t * 0.20));
                h += 0.55 * VNoise(p * 2.30 + float2(-t * 0.50,  t * 0.38));
                h += 0.25 * VNoise(p * 5.70 + float2(-t * 0.90, -t * 0.70));
                return h;
            }

            Varyings vert(Attributes input)
            {
                Varyings o;

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float depth  = input.depthUV.x;

                // Ombak mengecil menuju pantai agar tidak menembus pasir
                float damp = lerp(0.10, 1.0, saturate(depth / 7.0));

                float3 wn;
                float sumAmp;
                float3 disp = GerstnerWaves(posWS.xz, _Time.y, damp, wn, sumAmp);
                posWS += disp;

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS   = wn;
                o.depthCrest = float2(depth, saturate(disp.y / sumAmp * 0.5 + 0.5));
                o.fogFactor  = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float3 posWS = i.positionWS;
                float3 camVec = _WorldSpaceCameraPos - posWS;
                float  dist = length(camVec);
                float3 V = camVec / max(dist, 0.001);
                bool above = _WorldSpaceCameraPos.y > posWS.y;

                // ── Normal = gelombang besar + riak halus (memudar di kejauhan agar tidak berkedip)
                float3 N = normalize(i.normalWS);
                float rippleFade = saturate(1.0 - dist / 110.0);
                float e = 0.18;
                float h0 = RippleHeight(posWS.xz, t);
                float hx = RippleHeight(posWS.xz + float2(e, 0), t);
                float hz = RippleHeight(posWS.xz + float2(0, e), t);
                float2 grad = float2(hx - h0, hz - h0) / e;
                N = normalize(float3(N.x - grad.x * 0.16 * _NormalStrength * rippleFade,
                                     N.y,
                                     N.z - grad.y * 0.16 * _NormalStrength * rippleFade));
                if (!above) N = -N;

                Light mainLight = GetMainLight();
                float3 L = mainLight.direction;
                float3 lightCol = mainLight.color;

                // ── Warna menurut kedalaman
                float depth = i.depthCrest.x;
                float dk = 1.0 - exp(-max(depth, 0.0) * _DepthFalloff);
                float3 refrCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, dk);
                float baseAlpha = lerp(_ShallowColor.a, _DeepColor.a, dk);

                // Cahaya menembus air: sisi ombak yang menghadap matahari lebih terang
                float ndl = saturate(dot(N, L));
                refrCol *= (0.52 + 0.48 * ndl) * (0.65 + 0.35 * saturate(lightCol));

                // ── Pantulan langit (analitik) + Fresnel
                float3 R = reflect(-V, N);
                float skyT = saturate(R.y);
                float3 sky = lerp(_SkyHorizon.rgb, _SkyZenith.rgb, pow(skyT, 0.55));
                float fres = pow(1.0 - saturate(dot(N, V)), 5.0);
                float F = lerp(0.035, 1.0, fres);

                // ── Kilau matahari (glitter) + cahaya lebar
                float sunDot = saturate(dot(R, L));
                float glitter = pow(sunDot, _SpecPower) * 3.0 + pow(sunDot, 28.0) * 0.18;
                float3 spec = glitter * lightCol;

                // ── Busa: puncak ombak & ombak pecah di pantai
                float fn = VNoise(posWS.xz * 1.35 + float2(t * 0.20, -t * 0.12)) * 0.6
                         + VNoise(posWS.xz * 4.20 + float2(-t * 0.30, t * 0.26)) * 0.4;
                float crest = i.depthCrest.y;
                float crestFoam = smoothstep(0.64, 0.98, crest + (fn - 0.5) * 0.55) * saturate(depth / 3.0 + 0.25);

                float pulse = sin(t * 1.15 + depth * 3.2 - fn * 2.4) * 0.5 + 0.5;
                float shoreMask = (1.0 - smoothstep(0.35, 1.9, depth)) * smoothstep(-0.12, 0.18, depth);
                float shoreFoam = shoreMask * (0.40 + 0.60 * pulse) * smoothstep(0.30, 0.68, fn + 0.12);

                float foam = saturate((crestFoam + shoreFoam) * _FoamAmount);

                float3 col;
                float alpha;
                if (above)
                {
                    col = lerp(refrCol, sky, F);
                    col += spec;
                    alpha = saturate(lerp(baseAlpha, 1.0, F * 0.85) + glitter * 0.5);
                }
                else
                {
                    // Dilihat dari bawah permukaan (kamera menyelam)
                    col = refrCol * 0.55 + sky * 0.14 + spec * 0.4;
                    alpha = 0.55;
                }

                float3 foamCol = _FoamColor.rgb * (0.78 + 0.22 * ndl);
                col = lerp(col, foamCol, foam);
                alpha = max(alpha, foam * 0.95);

                // Tepi air memudar halus menyatu dengan pasir
                alpha *= smoothstep(-0.18, 0.40, depth);

                col = MixFog(col, i.fogFactor);
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
