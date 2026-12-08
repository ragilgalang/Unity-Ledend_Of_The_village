Shader "Eldara/UndergroundCrossSectionURP"
{
    // Shader URP Unity 6 untuk penampang padat bawah tanah 64m ala Minecraft (Tanah -> Batu -> Deepslate -> Bedrock).
    // Otomatis aktif pada kamera Orthographic (Iso / Back / Front / Left / Right di Scene View) tepat di bidang potong
    // near-clip kamera menggunakan heightmap permukaan asli:
    // - 100% rata & padat dari permukaan hingga Y = -64m (tanpa sekat kisi segitiga & tanpa ruang kosong berlubang).
    // - Mengikuti kontur bukit, lembah, desa, dan cekungan danau secara presisi.
    // - Otomatis nonaktif pada kamera Perspective (Game View / Persp) tanpa beban render.
    Properties
    {
        _DirtTex       ("Dirt Texture",   2D)    = "white" {}
        _StoneTex      ("Stone Texture",  2D)    = "white" {}
        _HeightMap     ("Height Map",     2D)    = "black" {}
        _DirtTint      ("Dirt Tint",      Color) = (0.76, 0.60, 0.45, 1.0)
        _StoneTint     ("Stone Tint",     Color) = (0.64, 0.66, 0.70, 1.0)
        _DeepslateTint ("Deepslate Tint", Color) = (0.36, 0.38, 0.43, 1.0)
        _BedrockTint   ("Bedrock Tint",   Color) = (0.16, 0.17, 0.20, 1.0)
        _WorldXZ       ("World MinX, MinZ, SizeX, SizeZ", Vector) = (-500, -500, 1000, 1000)
        _DepthParams   ("BottomY, DirtThickness, HeightMin, HeightMax", Vector) = (-64, 10, -32, 128)
        _TileParams    ("DirtTile, StoneTile, 0, 0", Vector) = (8, 10, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Opaque"
            "Queue"          = "Geometry+10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex   vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_DirtTex);   SAMPLER(sampler_DirtTex);
            TEXTURE2D(_StoneTex);  SAMPLER(sampler_StoneTex);
            TEXTURE2D(_HeightMap); SAMPLER(sampler_HeightMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _DirtTint;
                float4 _StoneTint;
                float4 _DeepslateTint;
                float4 _BedrockTint;
                float4 _WorldXZ;
                float4 _DepthParams;
                float4 _TileParams;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 camFwdWS   : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;

                // Hanya tampil saat kamera Orthographic (Scene View Iso / Back / Front / Left / Right).
                // Pada kamera Perspective (Game View / Persp), lipat segitiga keluar clip space.
                if (unity_OrthoParams.w < 0.5)
                {
                    o.positionCS = float4(0.0, 0.0, -2.0, 1.0);
                    o.positionWS = float3(0.0, 10000.0, 0.0);
                    o.camFwdWS   = float3(0.0, 0.0, 1.0);
                    return o;
                }

                float2 ndc = input.positionOS.xy; // [-1, +1]
                float span = max(1.0, abs(_ProjectionParams.z - _ProjectionParams.y));
                float nearDist = _ProjectionParams.y + max(0.05, span * 0.00025);

                // View space Unity: +X kanan, +Y atas, -Z arah pandang kamera
                float3 posVS = float3(ndc.x * unity_OrthoParams.x, ndc.y * unity_OrthoParams.y, -nearDist);
                o.positionCS = mul(UNITY_MATRIX_P, float4(posVS, 1.0));
                o.positionWS = mul(UNITY_MATRIX_I_V, float4(posVS, 1.0)).xyz;
                o.camFwdWS   = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(0.0, 0.0, -1.0)));
                return o;
            }

            float Smooth01(float x)
            {
                x = saturate(x);
                return x * x * (3.0 - 2.0 * x);
            }

            float SampleVillageLakeNormDistHLSL(float2 xz)
            {
                float2 rel = xz - float2(-62.0, 0.0);
                float ang = atan2(rel.y / 34.0, rel.x / 14.5);
                float mul = 1.0
                          + 0.08 * sin(ang * 2.0 + 0.4)
                          + 0.05 * cos(ang * 3.0 - 0.7);
                float2 n = float2(rel.x / (14.5 * mul), rel.y / (34.0 * mul));
                return length(n);
            }

            float EvaluateVillageLakeHeightHLSL(float2 xz, float ld)
            {
                float r = saturate(ld / 1.08);
                float bowl = pow(max(0.0, 1.0 - pow(r, 2.65)), 0.54);
                float rimSmooth = Smooth01((1.0 - r) / 0.12);
                float shaped = bowl * lerp(0.18, 1.0, rimSmooth);
                float organic = (sin(xz.x * 0.22 + xz.y * 0.16) * 0.16 + cos(xz.x * 0.14 - xz.y * 0.19) * 0.12)
                              * sin(r * 3.14159265) * rimSmooth;
                float y = lerp(-0.008, -9.50, shaped) + organic;
                return clamp(y, -9.70, -0.008);
            }

            float SampleSurfaceHeightWS(float2 xz)
            {
                float2 uv = (xz - _WorldXZ.xy) / max(_WorldXZ.zw, float2(1.0, 1.0));
                float hNorm = SAMPLE_TEXTURE2D(_HeightMap, sampler_HeightMap, saturate(uv)).r;
                return lerp(_DepthParams.z, _DepthParams.w, hNorm);
            }

            float SamplePreciseSurfaceHeightWS(float3 pWS)
            {
                float2 xz = pWS.xz;
                float ld = SampleVillageLakeNormDistHLSL(xz);
                if (ld < 1.08)
                    return EvaluateVillageLakeHeightHLSL(xz, ld);
                return SampleSurfaceHeightWS(xz);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half3 SampleTriplanarWall(TEXTURE2D_PARAM(tex, samp), float3 posWS, float3 fwd, float tileSize)
            {
                float invTile = 1.0 / max(tileSize, 0.1);
                float wx = abs(fwd.x);
                float wz = abs(fwd.z);
                float sum = wx + wz + 1e-4;
                wx /= sum;
                wz /= sum;

                half3 cZ = SAMPLE_TEXTURE2D(tex, samp, float2(posWS.x, posWS.y) * invTile).rgb;
                half3 cX = SAMPLE_TEXTURE2D(tex, samp, float2(posWS.z, posWS.y) * invTile).rgb;
                return cZ * wz + cX * wx;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;

                // Batasi ketat di dalam area XZ peta dunia
                float2 uv = (p.xz - _WorldXZ.xy) / max(_WorldXZ.zw, float2(1.0, 1.0));
                clip(uv.x);
                clip(1.0 - uv.x);
                clip(uv.y);
                clip(1.0 - uv.y);

                float surfaceY = SamplePreciseSurfaceHeightWS(p);
                float bottomY  = _DepthParams.x;

                // Hanya gambar irisan padat di antara permukaan tanah (surfaceY) dan dasar Bedrock (bottomY)
                clip((surfaceY - 0.02) - p.y);
                clip(p.y - bottomY);

                float surfaceDepth = max(0.0, surfaceY - p.y);

                // Batas lapisan Tanah -> Batu tetap HORIZONTAL rata mengikuti elevasi dunia (tidak ikut melengkung/membengkok
                // mengikuti cekungan danau di atasnya, hanya sedikit riak geologi alami +-0.55m!)
                float strataTopRefY = max(0.0, surfaceY * 0.30);
                float dirtWave = sin(p.x * 0.045 + p.z * 0.031) * 0.35
                               + cos(p.x * 0.110 - p.z * 0.085) * 0.20;
                float dirtBottomY = max(bottomY + 6.0, strataTopRefY - _DepthParams.y + dirtWave);

                float3 fwd = normalize(i.camFwdWS + float3(0.0, 0.0, 1e-5));
                half3 dirtSample  = SampleTriplanarWall(TEXTURE2D_ARGS(_DirtTex,  sampler_DirtTex),  p, fwd, _TileParams.x);
                half3 stoneSample = SampleTriplanarWall(TEXTURE2D_ARGS(_StoneTex, sampler_StoneTex), p, fwd, _TileParams.y);

                half3 dirtCol  = dirtSample  * _DirtTint.rgb;
                half3 stoneCol = stoneSample * _StoneTint.rgb;
                half3 deepCol  = stoneSample * _DeepslateTint.rgb;
                half3 bedCol   = stoneSample * _BedrockTint.rgb;

                // Garis bayangan tipis tepat di bawah permukaan rumput / dasar danau (0..0.45m)
                half topRimShade = lerp((half)0.74, (half)1.0, saturate((half)(surfaceDepth / 0.45)));
                dirtCol *= topRimShade;
                stoneCol *= topRimShade;

                // Lapisan Minecraft 64m horizontal: Tanah (Y > dirtBottomY) -> Batu -> Deepslate (Y -34..-44m) -> Bedrock (Y -59..-64m)
                float stoneT = 1.0 - smoothstep(dirtBottomY - 0.50, dirtBottomY + 0.50, p.y);
                half3 albedo = lerp(dirtCol, stoneCol, (half)stoneT);

                float deepWave = sin(p.x * 0.06 - p.z * 0.05) * 1.1;
                float deepT = 1.0 - smoothstep(-44.0 + deepWave, -34.0 + deepWave, p.y);
                albedo = lerp(albedo, deepCol, (half)deepT);

                float bedNoise = Hash21(floor(p.xz * 0.35 + p.y * 0.35)) * 2.2;
                float heightAboveBottom = p.y - bottomY;
                float bedT = 1.0 - smoothstep(3.2 + bedNoise, 5.2 + bedNoise, heightAboveBottom);
                albedo = lerp(albedo, bedCol, (half)bedT);

                // Variasi strata geologi horizontal halus
                half strataBand = (half)(0.94 + 0.06 * sin(p.y * 0.85 + sin(p.x * 0.05 + p.z * 0.05) * 2.0));
                albedo *= strataBand;

                // Pencahayaan penampang merata & bebas kabut agar seluruh kedalaman 64m selalu terbaca jelas
                float3 sliceNormal = normalize(-fwd + float3(0.0, 0.32, 0.0));
                Light mainLight = GetMainLight();
                half ndotl = saturate(dot(sliceNormal, mainLight.direction) * 0.45 + 0.55);
                half3 lit = albedo * (mainLight.color * ndotl * 0.62 + half3(0.48, 0.50, 0.54));

                return half4(lit, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex   vertDepth
            #pragma fragment fragDepth

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_HeightMap); SAMPLER(sampler_HeightMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _DirtTint;
                float4 _StoneTint;
                float4 _DeepslateTint;
                float4 _BedrockTint;
                float4 _WorldXZ;
                float4 _DepthParams;
                float4 _TileParams;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vertDepth(Attributes input)
            {
                Varyings o;
                if (unity_OrthoParams.w < 0.5)
                {
                    o.positionCS = float4(0.0, 0.0, -2.0, 1.0);
                    o.positionWS = float3(0.0, 10000.0, 0.0);
                    return o;
                }

                float2 ndc = input.positionOS.xy;
                float span = max(1.0, abs(_ProjectionParams.z - _ProjectionParams.y));
                float nearDist = _ProjectionParams.y + max(0.05, span * 0.00025);

                float3 posVS = float3(ndc.x * unity_OrthoParams.x, ndc.y * unity_OrthoParams.y, -nearDist);
                o.positionCS = mul(UNITY_MATRIX_P, float4(posVS, 1.0));
                o.positionWS = mul(UNITY_MATRIX_I_V, float4(posVS, 1.0)).xyz;
                return o;
            }

            float Smooth01D(float x)
            {
                x = saturate(x);
                return x * x * (3.0 - 2.0 * x);
            }

            float SampleVillageLakeNormDistD(float2 xz)
            {
                float2 rel = xz - float2(-62.0, 0.0);
                float ang = atan2(rel.y / 34.0, rel.x / 14.5);
                float mul = 1.0
                          + 0.08 * sin(ang * 2.0 + 0.4)
                          + 0.05 * cos(ang * 3.0 - 0.7);
                float2 n = float2(rel.x / (14.5 * mul), rel.y / (34.0 * mul));
                return length(n);
            }

            half fragDepth(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float2 uv = (p.xz - _WorldXZ.xy) / max(_WorldXZ.zw, float2(1.0, 1.0));
                clip(uv.x);
                clip(1.0 - uv.x);
                clip(uv.y);
                clip(1.0 - uv.y);

                float surfaceY;
                float ld = SampleVillageLakeNormDistD(p.xz);
                if (ld < 1.08)
                {
                    float r = saturate(ld / 1.08);
                    float bowl = pow(max(0.0, 1.0 - pow(r, 2.65)), 0.54);
                    float rimSmooth = Smooth01D((1.0 - r) / 0.12);
                    float shaped = bowl * lerp(0.18, 1.0, rimSmooth);
                    float organic = (sin(p.x * 0.22 + p.z * 0.16) * 0.16 + cos(p.x * 0.14 - p.z * 0.19) * 0.12)
                                  * sin(r * 3.14159265) * rimSmooth;
                    surfaceY = clamp(lerp(-0.008, -9.50, shaped) + organic, -9.70, -0.008);
                }
                else
                {
                    float hNorm = SAMPLE_TEXTURE2D(_HeightMap, sampler_HeightMap, saturate(uv)).r;
                    surfaceY = lerp(_DepthParams.z, _DepthParams.w, hNorm);
                }

                clip((surfaceY - 0.02) - p.y);
                clip(p.y - _DepthParams.x);
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
