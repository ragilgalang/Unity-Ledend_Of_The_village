Shader "Eldara/MinecraftSmoothTerrainURP"
{
    Properties
    {
        _GrassMap      ("Grass Base Texture",      2D)              = "white" {}
        _BumpMap       ("Surface Normal Map",      2D)              = "bump"  {}
        _SandMap       ("Sand & Pebbles Texture",  2D)              = "white" {}
        _RockMap       ("Cliff Rock Texture",      2D)              = "white" {}
        _RockBump      ("Cliff Rock Normal Map",   2D)              = "bump"  {}
        _MossMap       ("Moss & Pale Soil Texture",2D)              = "white" {}
        _BumpScale     ("Normal Scale",            Range(0.0, 2.0)) = 0.90
        _RockBumpScale ("Cliff Normal Scale",      Range(0.0, 2.0)) = 1.15
        _Tiling        ("World Texture Scale",     Float)           = 0.08
        _CliffColor    ("Cliff Stone Color",       Color)           = (0.58, 0.56, 0.54, 1.0)
        _DeepCliffColor("Deep Strata Stone Color", Color)           = (0.34, 0.33, 0.32, 1.0)
        _SnowColor     ("Alpine Snow Color",       Color)           = (0.95, 0.98, 1.0,  1.0)
        _Smoothness    ("Base Smoothness",         Range(0.0, 0.6)) = 0.06
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue"          = "Geometry"
        }
        LOD 300

        // ─────────────────────────────────────────────────────────────────
        //  PASS 0  —  Universal Forward (Unity 6 URP 17.x + Forward+ HD)
        // ─────────────────────────────────────────────────────────────────
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex   vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float2 uv2        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 color       : COLOR;
                float2 biomeData   : TEXCOORD2; // x = nonGrassFactor, y = surfaceMaterialType (0=grass, 0.25=sand, 0.75=snow, 1.0=pale/moss)
                half   fogFactor   : TEXCOORD3;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 shadowCoord : TEXCOORD4;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_GrassMap); SAMPLER(sampler_GrassMap);
            TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);
            TEXTURE2D(_SandMap);  SAMPLER(sampler_SandMap);
            TEXTURE2D(_RockMap);  SAMPLER(sampler_RockMap);
            TEXTURE2D(_RockBump); SAMPLER(sampler_RockBump);
            TEXTURE2D(_MossMap);  SAMPLER(sampler_MossMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _GrassMap_ST;
                float4 _BumpMap_ST;
                float4 _SandMap_ST;
                float4 _RockMap_ST;
                float4 _RockBump_ST;
                float4 _MossMap_ST;
                float  _BumpScale;
                float  _RockBumpScale;
                float  _Tiling;
                float4 _CliffColor;
                float4 _DeepCliffColor;
                float4 _SnowColor;
                float  _Smoothness;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p  = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            float Fbm2(float2 p)
            {
                float v = 0.0;
                v += ValueNoise(p) * 0.55;
                v += ValueNoise(p * 2.13 + float2(17.1, 31.7)) * 0.30;
                v += ValueNoise(p * 4.71 + float2(53.4, 11.9)) * 0.15;
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs posInputs  = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs   normInputs = GetVertexNormalInputs(input.normalOS);

                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS   = normInputs.normalWS;
                o.color      = input.color;
                o.biomeData  = input.uv2;
                o.fogFactor  = ComputeFogFactor(posInputs.positionCS.z);

                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                o.shadowCoord = GetShadowCoord(posInputs);
                #endif

                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 geomNormal = normalize(input.normalWS);
                float3 pWS        = input.positionWS;
                float  upDot      = saturate(geomNormal.y);

                // Dual-scale anti-tiling grass & detail sampling
                float2 uvNear   = pWS.xz * _Tiling;
                float2 uvFar    = pWS.xz * (_Tiling * 0.23) + float2(0.37, 0.71);
                half3  grassA   = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, uvNear).rgb;
                half3  grassB   = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, uvFar).rgb;
                half3  grassTex = lerp(grassA, grassB, 0.36);

                half3  bumpA    = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvNear * 1.25), _BumpScale);
                half3  bumpB    = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvFar * 0.85), _BumpScale * 0.50);
                half3  grassBump = normalize(bumpA + bumpB * 0.65);

                // HD Pasir/Kerikil (Desert & Ocean) dan HD Lumut/Tanah (Pale Garden & Jungle)
                float2 uvSandNear = pWS.xz * (_Tiling * 1.65);
                float2 uvSandFar  = pWS.xz * (_Tiling * 0.42) + float2(0.19, 0.63);
                half3  sandTex    = lerp(
                    SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uvSandNear).rgb,
                    SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uvSandFar).rgb,
                    0.42);
                half3  mossTex    = lerp(
                    SAMPLE_TEXTURE2D(_MossMap, sampler_MossMap, uvSandNear * 0.90).rgb,
                    SAMPLE_TEXTURE2D(_MossMap, sampler_MossMap, uvSandFar * 1.15).rgb,
                    0.40);

                // Multi-frequency organic micro-grain
                float fbmLarge   = Fbm2(pWS.xz * 0.14);
                float fbmFine    = Fbm2(pWS.xz * 1.35);
                float microGrain = (fbmFine * 0.14 + fbmLarge * 0.10) - 0.12;

                float nonGrassFactor = saturate(input.biomeData.x);
                float matType        = saturate(input.biomeData.y);

                float isSand = saturate(1.0 - abs(matType - 0.25) * 6.0) * nonGrassFactor;
                float isSnow = saturate(1.0 - abs(matType - 0.75) * 6.0) * nonGrassFactor;
                float isMoss = saturate(1.0 - abs(matType - 1.00) * 6.0);

                // 1. Rumput bioma HD + detil kelopak sakura gugur organik 2-lapis di zona Cherry Grove
                float macroShade     = lerp(0.86, 1.14, fbmLarge);
                float3 texturedGrass = grassTex * input.color.rgb * macroShade;
                float cherryMask     = saturate((input.color.r + input.color.b - input.color.g * 1.15 - 0.30) * 3.8) * (1.0 - nonGrassFactor);
                if (cherryMask > 0.001)
                {
                    // Dua lapis kelopak sakura bundar-oval organik bertebaran lembut di atas rumput musim semi
                    float2 pCellA = pWS.xz * 2.8;
                    float2 iA = floor(pCellA);
                    float2 fA = frac(pCellA) - float2(Hash21(iA + 1.3), Hash21(iA + 7.9)) * 0.65 - 0.175;
                    float  dA = length(fA * float2(1.0, 1.45));
                    float  petA = (1.0 - smoothstep(0.08, 0.20, dA)) * step(0.46, Hash21(iA + 19.7));

                    float2 pCellB = pWS.xz * 5.6 + float2(13.4, 27.1);
                    float2 iB = floor(pCellB);
                    float2 fB = frac(pCellB) - float2(Hash21(iB + 3.1), Hash21(iB + 11.4)) * 0.65 - 0.175;
                    float  dB = length(fB * float2(1.35, 1.0));
                    float  petB = (1.0 - smoothstep(0.09, 0.24, dB)) * step(0.52, Hash21(iB + 41.2));

                    float3 springMeadow = grassTex * float3(0.54, 0.90, 0.42) * macroShade;
                    texturedGrass = lerp(texturedGrass, springMeadow, cherryMask * 0.28);
                    texturedGrass = lerp(texturedGrass, float3(0.98, 0.56, 0.76), saturate(petA) * cherryMask * 0.82);
                    texturedGrass = lerp(texturedGrass, float3(1.00, 0.82, 0.90), saturate(petB) * cherryMask * 0.78);
                }

                // 2. Permukaan Pasir Gurun & Pantai Ocean dengan tekstur Pobbles/Sand + ripple angin 3D
                float ripplePhase = pWS.x * 2.2 + pWS.z * 1.35 + fbmLarge * 8.2;
                float sandRipple  = sin(ripplePhase) * 0.5 + 0.5;
                float sandSlopeN  = cos(ripplePhase) * 0.18 * isSand;
                float sandLuma    = lerp(0.84, 1.16, dot(sandTex, float3(0.3, 0.59, 0.11)));
                float3 sandSurface = input.color.rgb * sandLuma * (0.93 + sandRipple * 0.14);

                // 3. Permukaan Pale Garden / Lumut Hutan dengan tekstur T_Goblin_Moss HD
                float mossLuma    = lerp(0.76, 1.24, dot(mossTex, float3(0.3, 0.59, 0.11)));
                float3 mossSurface = input.color.rgb * mossLuma * (0.94 + microGrain * 0.45);

                float3 nonGrassCol = input.color.rgb * lerp(0.90, 1.10, dot(grassTex, float3(0.3, 0.59, 0.11)));
                nonGrassCol = lerp(nonGrassCol, sandSurface, isSand);
                nonGrassCol = lerp(nonGrassCol, mossSurface, isMoss);

                float3 surfaceAlbedo = lerp(texturedGrass, nonGrassCol, nonGrassFactor);
                surfaceAlbedo = lerp(surfaceAlbedo, mossSurface, isMoss * 0.48 * (1.0 - isSand));

                // 4. Tebing Batu Triplanar HD dengan _RockMap & _RockBump (T_RockTrim_BaseColor + T_RockTrim_Normal)
                float3 triWeights = abs(geomNormal);
                triWeights = pow(triWeights, 4.0);
                triWeights /= max(dot(triWeights, float3(1.0, 1.0, 1.0)), 0.0001);

                float rockScale = _Tiling * 1.35;
                half3 rockAlbX = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, pWS.zy * rockScale).rgb;
                half3 rockAlbY = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, pWS.xz * rockScale).rgb;
                half3 rockAlbZ = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, pWS.xy * rockScale).rgb;
                half3 triRockAlb = rockAlbX * triWeights.x + rockAlbY * triWeights.y + rockAlbZ * triWeights.z;

                half3 rockNrmX = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockBump, sampler_RockBump, pWS.zy * rockScale), _RockBumpScale);
                half3 rockNrmY = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockBump, sampler_RockBump, pWS.xz * rockScale), _RockBumpScale);
                half3 rockNrmZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockBump, sampler_RockBump, pWS.xy * rockScale), _RockBumpScale);

                float strata    = sin(pWS.y * 1.05 + fbmLarge * 4.5) * 0.5 + 0.5;
                float3 rockTint = lerp(_DeepCliffColor.rgb, _CliffColor.rgb, strata);
                // Sesuaikan warna tebing agar menyatu dengan bioma sekitar (tebing batu pasir gurun keemasan vs tebing abu-abu)
                float3 sandCliffTint = lerp(float3(0.56, 0.45, 0.28), float3(0.78, 0.65, 0.43), strata);
                rockTint = lerp(rockTint, sandCliffTint, isSand * 0.85);
                float3 rockCol = triRockAlb * rockTint * 1.55;

                // Blend batu dipengaruhi kemiringan + detail tekstur batu (height-modulated transition, bukan gradien kabur!)
                float slopeRaw  = 1.0 - smoothstep(0.42, 0.76, upDot);
                float heightMod = clamp((dot(triRockAlb, float3(0.3, 0.59, 0.11)) - 0.45) * 0.55, -0.18, 0.18);
                float rockMask  = saturate(slopeRaw + heightMod * slopeRaw * 2.0 + input.color.a);
                float3 albedo   = lerp(surfaceAlbedo, rockCol, rockMask);

                // Permukaan salju eksplisit jika ada
                float snowCover = isSnow * smoothstep(0.52, 0.80, upDot);
                albedo = lerp(albedo, _SnowColor.rgb * (0.95 + fbmFine * 0.06), snowCover);

                // Perturbasi Normal Gabungan (Normal Rumput/Pasir vs Normal Triplanar Tebing Batu HD)
                float3 groundNrmPerturb = float3(grassBump.x * 0.65 + sandSlopeN, 0.0, grassBump.y * 0.65 + sandSlopeN * 0.7);
                float3 cliffNrmPerturb  = float3(
                    rockNrmZ.x * triWeights.z + rockNrmY.x * triWeights.y,
                    rockNrmX.y * triWeights.x * 0.35 + rockNrmZ.y * triWeights.z * 0.35,
                    rockNrmX.x * triWeights.x + rockNrmY.y * triWeights.y
                );
                float3 totalPerturb = lerp(groundNrmPerturb, cliffNrmPerturb, rockMask);
                float3 nWS = normalize(float3(
                    geomNormal.x + totalPerturb.x,
                    geomNormal.y < 0.0 ? geomNormal.y : max(geomNormal.y + totalPerturb.y, 0.001),
                    geomNormal.z + totalPerturb.z
                ));

                // Smoothness dinamis per permukaan (pasir/batu matte alami, lumut agak lembap, rumput sedang)
                float dynamicSmooth = _Smoothness;
                dynamicSmooth = lerp(dynamicSmooth, 0.22, isMoss * (1.0 - rockMask));
                dynamicSmooth = lerp(dynamicSmooth, 0.12, rockMask);
                dynamicSmooth = lerp(dynamicSmooth, 0.03, isSand * (1.0 - rockMask));

                // Ambient Occlusion cekungan alami
                float cavityAO = lerp(0.82, 1.0, smoothstep(-9.0, 2.5, pWS.y));

                InputData inputData;
                ZERO_INITIALIZE(InputData, inputData);
                inputData.positionWS              = pWS;
                inputData.normalWS                = nWS;
                inputData.viewDirectionWS         = GetWorldSpaceNormalizeViewDir(pWS);
                inputData.fogCoord                = InitializeInputDataFog(float4(pWS, 1.0), input.fogFactor);
                inputData.vertexLighting          = half3(0, 0, 0);
                inputData.bakedGI                 = SampleSH(nWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask              = unity_ProbesOcclusion;

                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                inputData.shadowCoord = input.shadowCoord;
                #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif

                SurfaceData surfaceData;
                ZERO_INITIALIZE(SurfaceData, surfaceData);
                surfaceData.albedo      = saturate(albedo);
                surfaceData.metallic    = 0.0h;
                surfaceData.specular    = half3(0, 0, 0);
                surfaceData.smoothness  = (half)dynamicSmooth;
                surfaceData.normalTS    = half3(0, 0, 1);
                surfaceData.occlusion   = (half)cavityAO;
                surfaceData.alpha       = 1.0h;

                half4 finalCol = UniversalFragmentPBR(inputData, surfaceData);
                finalCol.rgb   = MixFog(finalCol.rgb, inputData.fogCoord);
                return finalCol;
            }
            ENDHLSL
        }

        // ─────────────────────────────────────────────────────────────────
        //  PASS 1  —  Shadow Caster
        // ─────────────────────────────────────────────────────────────────
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex   ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttribs
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVert(ShadowAttribs input)
            {
                ShadowVaryings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);

                float3 posWS  = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
                #else
                float3 lightDir = _LightDirection;
                #endif

                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));

                #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE * o.positionCS.w);
                #else
                o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE * o.positionCS.w);
                #endif

                return o;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target { return 0; }
            ENDHLSL
        }

        // ─────────────────────────────────────────────────────────────────
        //  PASS 2  —  Depth Only
        // ─────────────────────────────────────────────────────────────────
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex   DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthAttribs
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthVaryings DepthVert(DepthAttribs input)
            {
                DepthVaryings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // ─────────────────────────────────────────────────────────────────
        //  PASS 3  —  Depth Normals (SSAO)
        // ─────────────────────────────────────────────────────────────────
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex   DepthNormVert
            #pragma fragment DepthNormFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DNAttribs
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DNVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DNVaryings DepthNormVert(DNAttribs input)
            {
                DNVaryings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            float4 DepthNormFrag(DNVaryings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 n = normalize(input.normalWS);
                return float4(n * 0.5 + 0.5, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
