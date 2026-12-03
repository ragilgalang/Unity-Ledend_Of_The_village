Shader "Eldara/RealisticLotus"
{
    // Shader Daun Lilypad & Bunga Teratai 3D Realistis (URP Unity 6, tanpa tekstur eksternal):
    //  - Animasi mengapung lembut di atas air (naik-turun & oleng halus + goyangan kelopak)
    //  - Kilau lilin basah pada daun lilypad & efek tembus cahaya (SSS) lembut pada kelopak teratai
    //  - Render dua sisi bersih (Cull Off + IS_FRONT_VFACE) untuk daun & kelopak melengkung tipis
    //  - Lengkap dengan pass ShadowCaster & DepthOnly inline khusus Unity 6 URP 17.x
    Properties
    {
        _LeafGloss       ("Leaf Waxy Gloss",     Range(0.1, 1.0)) = 0.62
        _PetalTranslucency ("Petal Backlight",   Range(0.0, 1.5)) = 0.72
        _BobAmplitude    ("Water Bob Amplitude", Range(0.0, 0.05)) = 0.012
        _BobSpeed        ("Water Bob Speed",     Range(0.2, 4.0))  = 1.25
        _PetalSway       ("Petal Breeze Sway",   Range(0.0, 0.04)) = 0.010
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Opaque"
            "Queue"          = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }
        LOD 250

        // ─────────────────────────────────────────────────────────────────
        //  PASS 0 — Universal Forward
        // ─────────────────────────────────────────────────────────────────
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _LeafGloss;
                float _PetalTranslucency;
                float _BobAmplitude;
                float _BobSpeed;
                float _PetalSway;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0; // x = 0(pangkal)..1(ujung tepi), y = 0(daun), 0.5(tangkai/kelopak hijau), 0.75(benang sari), 1.0(kelopak bunga)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float3 ApplyWaterFloatOS(float3 posOS, float2 uv, float3 pivotWS)
            {
                float t = _Time.y * _BobSpeed;
                float phase = pivotWS.x * 0.73 + pivotWS.z * 0.59;

                // Naik-turun lembut mengikuti riak air + sedikit oleng (otomatis 0 bila _BobAmplitude = 0 untuk tanaman darat/kelp!)
                float floatMask = saturate(_BobAmplitude / 0.008);
                float bob = sin(t + phase) * _BobAmplitude;
                float tiltX = sin(t * 0.85 + phase * 1.3) * 0.025 * floatMask;
                float tiltZ = cos(t * 0.78 + phase * 0.9) * 0.025 * floatMask;
                posOS.y += bob + posOS.x * tiltX + posOS.z * tiltZ;

                // Goyangan halus angin hanya pada ujung kelopak bunga yang meninggi
                float petalWeight = smoothstep(0.55, 0.95, uv.y) * uv.x;
                float sway = sin(t * 1.55 + phase * 1.7 + posOS.x * 4.0) * _PetalSway * petalWeight;
                posOS.x += sway;
                posOS.z += sway * 0.6;
                return posOS;
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);

                float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 posOS   = ApplyWaterFloatOS(input.positionOS.xyz, input.uv, pivotWS);
                float3 posWS   = TransformObjectToWorld(posOS);

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                o.color      = input.color;
                o.uv         = input.uv;
                o.fogFactor  = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE cullFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);

                float3 N = normalize(i.normalWS);
                N = IS_FRONT_VFACE(cullFace, N, -N);

                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light mainLight = GetMainLight();
                float3 L        = mainLight.direction;
                float3 lightCol = mainLight.color;

                float partType   = i.uv.y;
                float leafMask   = 1.0 - smoothstep(0.18, 0.38, partType);
                float stamenMask = smoothstep(0.62, 0.72, partType) * (1.0 - smoothstep(0.80, 0.90, partType));
                float petalMask  = smoothstep(0.85, 0.96, partType);

                // Variasi tekstur urat mikro halus agar daun & kelopak tidak tampak plastik datar
                float microDetail = sin(i.positionWS.x * 32.0 + i.positionWS.z * 28.0) * 0.03
                                  + cos(i.positionWS.x * 54.0 - i.positionWS.z * 48.0) * 0.02;
                float3 albedo = saturate(i.color.rgb * (1.0 + microDetail * (leafMask + petalMask * 0.6)));

                // Pencahayaan difus lembut (wrapped) agar lekukan kelopak & daun terasa halus organik
                float ndl     = saturate(dot(N, L));
                float ndlWrap = saturate(dot(N, L) * 0.58 + 0.42);

                // Pantulan biru-hijau lembut dari permukaan air di bawah daun & bunga
                float3 waterBounce = saturate(-N.y * 0.5 + 0.5) * float3(0.08, 0.22, 0.24);
                float3 ambient     = SampleSH(N) * 0.78 + waterBounce;
                float3 diffuse     = albedo * (lightCol * ndlWrap * 0.95 + ambient);

                // Kilau lilin basah pada permukaan daun lilypad & satin lembut pada kelopak teratai
                float3 H   = normalize(L + V);
                float  ndh = saturate(dot(N, H));

                float leafSpec   = pow(ndh, lerp(20.0, 64.0, _LeafGloss)) * 0.42 * leafMask;
                float petalSpec  = pow(ndh, 18.0) * 0.20 * petalMask;
                float stamenSpec = pow(ndh, 30.0) * 0.28 * stamenMask;
                float3 specular  = (leafSpec + petalSpec + stamenSpec) * lightCol;

                // Efek tembus cahaya (subsurface scattering) saat kelopak & daun diterpa matahari
                float backLight = pow(saturate(dot(-V, L)), 2.4);
                float sssFactor = (petalMask * 0.85 + leafMask * 0.35 * i.uv.x) * _PetalTranslucency;
                float3 sssGlow  = albedo * lightCol * (0.22 + 0.65 * backLight) * sssFactor;

                // Rim fresnel lembut di tepi kelopak bunga agar tiap lapis kelopak terpisah jelas
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.0);
                float3 rim    = lerp(albedo, float3(1.0, 0.96, 0.98), 0.45) * fresnel * (0.30 * petalMask + 0.16 * leafMask);

                float3 col = diffuse + specular + sssGlow + rim;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // ─────────────────────────────────────────────────────────────────
        //  PASS 1 — Shadow Caster (inline)
        // ─────────────────────────────────────────────────────────────────
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex   ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _LeafGloss;
                float _PetalTranslucency;
                float _BobAmplitude;
                float _BobSpeed;
                float _PetalSway;
            CBUFFER_END

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttribs
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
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

                float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
                float t = _Time.y * _BobSpeed;
                float phase = pivotWS.x * 0.73 + pivotWS.z * 0.59;
                float3 posOS = input.positionOS.xyz;
                posOS.y += sin(t + phase) * _BobAmplitude;

                float3 posWS  = TransformObjectToWorld(posOS);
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
        //  PASS 2 — Depth Only (inline)
        // ─────────────────────────────────────────────────────────────────
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex   DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _LeafGloss;
                float _PetalTranslucency;
                float _BobAmplitude;
                float _BobSpeed;
                float _PetalSway;
            CBUFFER_END

            struct DepthAttribs
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVaryings DepthVert(DepthAttribs input)
            {
                DepthVaryings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);

                float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
                float t = _Time.y * _BobSpeed;
                float phase = pivotWS.x * 0.73 + pivotWS.z * 0.59;
                float3 posOS = input.positionOS.xyz;
                posOS.y += sin(t + phase) * _BobAmplitude;

                o.positionCS = TransformObjectToHClip(posOS);
                return o;
            }

            half4 DepthFrag(DepthVaryings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }

    FallBack Off
}
