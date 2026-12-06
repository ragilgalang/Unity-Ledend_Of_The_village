Shader "Eldara/MinecraftSmoothTerrainURP"
{
    Properties
    {
        _GrassMap      ("Grass Base Texture",      2D)              = "white" {}
        _BumpMap       ("Surface Normal Map",      2D)              = "bump"  {}
        _BumpScale     ("Normal Scale",            Range(0.0, 2.0)) = 0.75
        _Tiling        ("World Texture Scale",     Float)           = 0.07
        _CliffColor    ("Cliff Stone Color",       Color)           = (0.44, 0.43, 0.41, 1.0)
        _DeepCliffColor("Deep Strata Stone Color", Color)           = (0.29, 0.28, 0.27, 1.0)
        _SnowColor     ("Alpine Snow Color",       Color)           = (0.94, 0.97, 1.0,  1.0)
        _Smoothness    ("Base Smoothness",         Range(0.0, 0.5)) = 0.04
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
        //  PASS 0  —  Universal Forward  (Unity 6 URP 17.x + Forward+)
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
                float2 biomeData   : TEXCOORD2;
                half   fogFactor   : TEXCOORD3;
                // Shadow coord hanya di-declare jika variant shadow aktif
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 shadowCoord : TEXCOORD4;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_GrassMap); SAMPLER(sampler_GrassMap);
            TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _GrassMap_ST;
                float4 _BumpMap_ST;
                float  _BumpScale;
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
                return lerp(lerp(Hash21(i), Hash21(i + float2(1,0)), f.x),
                            lerp(Hash21(i + float2(0,1)), Hash21(i + float2(1,1)), f.x), f.y);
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

                // Hitung shadow coord di vertex agar fragment tidak perlu memanggil
                // TransformWorldToShadowCoord (menghindari error Forward+ Unity 6)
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

                float2 uvXZ    = pWS.xz * _Tiling;
                half3  grassTex = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, uvXZ).rgb;
                half3  bumpTS   = UnpackNormalScale(
                                    SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvXZ * 0.93),
                                    _BumpScale);

                float3 nWS = normalize(float3(
                    geomNormal.x + bumpTS.x * 0.65,
                    geomNormal.y < 0.0 ? geomNormal.y : max(geomNormal.y, 0.001),
                    geomNormal.z + bumpTS.y * 0.65
                ));

                float microGrain = ValueNoise(pWS.xz * 1.6)  * 0.10
                                 + ValueNoise(pWS.xz * 0.22) * 0.08
                                 - 0.09;

                // 1. Rumput bioma
                float3 texturedGrass = grassTex * input.color.rgb;

                // 2. Permukaan non-grass (pasir / salju / badlands)
                float  lumaDetail       = lerp(0.90, 1.10, dot(grassTex, float3(0.3, 0.59, 0.11)));
                float3 solidBiomeSurface = input.color.rgb * lumaDetail + microGrain * 0.35;
                float  nonGrassFactor   = saturate(input.biomeData.x);
                float3 surfaceAlbedo    = lerp(texturedGrass, solidBiomeSurface, nonGrassFactor);

                // 3. Tebing batu berlapis otomatis di lereng curam
                float  upDot   = saturate(geomNormal.y);
                float  strata  = sin(pWS.y * 1.15 + ValueNoise(pWS.xz * 0.14) * 3.5) * 0.5 + 0.5;
                float3 rockCol = lerp(_DeepCliffColor.rgb, _CliffColor.rgb, strata)
                               * (0.92 + microGrain * 0.8);
                float  slopeRock = 1.0 - smoothstep(0.46, 0.72, upDot);
                float  rockMask  = saturate(max(slopeRock, input.color.a));
                float3 albedo    = lerp(surfaceAlbedo, rockCol, rockMask);

                // 4. Salju puncak gunung di utara
                float northSnowMask = smoothstep(115.0, 210.0, pWS.z)
                                    * smoothstep(18.0, 28.0, pWS.y)
                                    * smoothstep(0.55, 0.80, upDot);
                albedo = lerp(albedo, _SnowColor.rgb * (0.95 + microGrain * 0.3), northSnowMask);

                // URP PBR Lighting — Unity 6 safe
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
                surfaceData.smoothness  = _Smoothness;
                surfaceData.normalTS    = half3(0, 0, 1);
                surfaceData.occlusion   = 1.0h;
                surfaceData.alpha       = 1.0h;

                half4 finalCol = UniversalFragmentPBR(inputData, surfaceData);
                finalCol.rgb   = MixFog(finalCol.rgb, inputData.fogCoord);
                return finalCol;
            }
            ENDHLSL
        }

        // ─────────────────────────────────────────────────────────────────
        //  PASS 1  —  Shadow Caster  (inline, tidak butuh include eksternal)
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
        //  PASS 2  —  Depth Only  (inline)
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
        //  PASS 3  —  Depth Normals  (inline — dibutuhkan SSAO)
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
