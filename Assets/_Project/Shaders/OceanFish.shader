Shader "Eldara/OceanFish"
{
    // Shader ikan laut 3D realistis (URP Unity 6, tanpa tekstur eksternal):
    //  - Animasi renang sinusoidal halus di GPU (kepala stabil, badan melentur, ekor mengayun alami)
    //  - GPU Instancing (per-ikan _PhaseOffset, _SwimSpeed, _SwimAmp via MaterialPropertyBlock)
    //  - Kilau sisik procedural + sorot mata basah glossy + efek sirip tipis tembus cahaya (SSS)
    //  - Pantulan caustics bawah air halus pada punggung ikan
    //  - Cull Off + flip normal untuk sirip dua sisi yang bersih, lengkap dengan ShadowCaster & DepthOnly
    Properties
    {
        _Gloss            ("Scale Gloss",         Range(0.1, 1.0))  = 0.74
        _SpecStrength     ("Wet Specular",        Range(0.0, 2.0))  = 0.68
        _RimStrength      ("Fresnel Rim",         Range(0.0, 1.5))  = 0.42
        _ScaleStrength    ("Scale Shimmer",       Range(0.0, 1.0))  = 0.36
        _CausticsStrength ("Underwater Caustics", Range(0.0, 1.0))  = 0.30
        _WaveFreq         ("Body Wave Frequency", Range(1.0, 10.0)) = 5.2
        _SwimSpeed        ("Swim Speed",          Range(0.5, 25.0)) = 7.5
        _SwimAmp          ("Swim Amplitude",      Range(0.0, 0.25)) = 0.085
        _PhaseOffset      ("Phase Offset",        Float)            = 0.0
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
                float _Gloss;
                float _SpecStrength;
                float _RimStrength;
                float _ScaleStrength;
                float _CausticsStrength;
                float _WaveFreq;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _SwimSpeed)
                UNITY_DEFINE_INSTANCED_PROP(float, _SwimAmp)
                UNITY_DEFINE_INSTANCED_PROP(float, _PhaseOffset)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0; // x = 0(moncong)..1+(ujung ekor), y = 0(badan), 0.5(mata), 1(sirip)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float3 posOS      : TEXCOORD4;
                half   fogFactor  : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // Pola sisik ikan heksagonal bertumpuk (procedural, bebas tekstur)
            float FishScalePattern(float2 p)
            {
                float2 g = p;
                g.y += floor(g.x) * 0.5;
                float2 f = frac(g) - 0.5;
                float d = length(f * float2(1.15, 1.0));
                float rim = smoothstep(0.48, 0.28, d);
                float edge = smoothstep(0.50, 0.36, d) * (1.0 - smoothstep(0.32, 0.14, d));
                return rim * 0.65 + edge * 0.35;
            }

            // Efek bias cahaya matahari bawah air (caustics) pada punggung ikan
            float CausticsWave(float2 xz, float t)
            {
                float c1 = sin(xz.x * 1.9 + t * 1.4 + sin(xz.y * 1.5 - t * 0.9));
                float c2 = sin(xz.y * 2.2 - t * 1.2 + cos(xz.x * 1.7 + t * 1.1));
                float v  = saturate((c1 * c2) * 0.5 + 0.5);
                return pow(v, 3.0);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);

                float swimSpeed = UNITY_ACCESS_INSTANCED_PROP(Props, _SwimSpeed);
                float swimAmp   = UNITY_ACCESS_INSTANCED_PROP(Props, _SwimAmp);
                float phase     = UNITY_ACCESS_INSTANCED_PROP(Props, _PhaseOffset);

                float3 posOS  = input.positionOS.xyz;
                float3 normOS = input.normalOS;

                // Simpan koordinat lokal awal untuk pola sisik yang menempel stabil di tubuh ikan
                o.posOS = posOS;

                float t     = max(0.0, input.uv.x);
                float isFin = step(0.75, input.uv.y);

                float waveArg = _Time.y * swimSpeed + phase - t * _WaveFreq;
                float flex    = (0.04 * (1.0 - saturate(t * 3.5)) + pow(t, 1.85)) * swimAmp;
                float dx      = sin(waveArg) * flex;

                // Getaran halus ekstra pada membran sirip tipis
                dx += isFin * 0.010 * sin(waveArg * 1.35 + posOS.y * 14.0) * saturate(t + 0.20);
                posOS.x += dx;

                // Putar normal sedikit mengikuti lengkungan badan agar kilau sisik mengalir hidup
                float bendAngle = clamp(cos(waveArg) * flex * 2.6, -0.45, 0.45);
                float sb = sin(bendAngle);
                float cb = cos(bendAngle);
                float nx = normOS.x * cb - normOS.z * sb;
                float nz = normOS.x * sb + normOS.z * cb;
                normOS = normalize(float3(nx, normOS.y, nz));

                float3 posWS = TransformObjectToWorld(posOS);
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS   = TransformObjectToWorldNormal(normOS);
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

                float3 camVec = _WorldSpaceCameraPos - i.positionWS;
                float  dist   = length(camVec);
                float3 V      = camVec / max(dist, 0.0001);

                Light mainLight = GetMainLight();
                float3 L        = mainLight.direction;
                float3 lightCol = mainLight.color;

                float partType = i.uv.y;
                float bodyMask = 1.0 - smoothstep(0.18, 0.34, partType);
                float eyeMask  = smoothstep(0.32, 0.46, partType) * (1.0 - smoothstep(0.58, 0.72, partType));
                float finMask  = smoothstep(0.75, 0.90, partType);

                // Kilau sisik halus hanya di badan dan memudar saat jauh agar tidak berkedip
                float scaleFade = saturate(1.0 - dist / 18.0) * bodyMask;
                float scalePat  = FishScalePattern(i.posOS.zy * float2(34.0, 44.0));
                float scaleMod  = lerp(1.0, 0.88 + scalePat * 0.24, _ScaleStrength * scaleFade);

                float3 albedo = i.color.rgb * scaleMod;

                // Pencahayaan utama lembut (wrapped diffuse agar bentuk organik membulat halus)
                float ndl     = saturate(dot(N, L));
                float ndlWrap = saturate(dot(N, L) * 0.62 + 0.38);

                // Ambient langit + pantulan lembut cahaya biru-toska dari dasar laut
                float3 ambient = SampleSH(N) * 0.75 + saturate(-N.y * 0.5 + 0.5) * float3(0.06, 0.22, 0.30);

                float3 diffuse = albedo * (lightCol * ndlWrap * 0.92 + ambient);

                // Kilau basah (specular): tajam berkilau pada mata, berkilau sisik pada tubuh, satin pada sirip
                float3 H   = normalize(L + V);
                float  ndh = saturate(dot(N, H));

                float bodySpec = pow(ndh, lerp(24.0, 76.0, _Gloss)) * _SpecStrength * (0.75 + 0.55 * scalePat) * bodyMask;
                float eyeSpec  = pow(ndh, 150.0) * 1.45 * eyeMask;
                float finSpec  = pow(ndh, 22.0) * (_SpecStrength * 0.45) * finMask;
                float3 specular = (bodySpec + eyeSpec + finSpec) * lightCol;

                // Efek tembus cahaya tipis (subsurface scattering) pada sirip dan ekor
                float backLight = pow(saturate(dot(-V, L)), 3.0);
                float3 finSSS   = albedo * lightCol * (0.28 + 0.55 * backLight) * finMask * 0.55;

                // Fresnel rim kebiruan tipis mengikuti cahaya air
                float  fresnel = pow(1.0 - saturate(dot(N, V)), 3.2);
                float3 rimCol  = lerp(albedo, float3(0.55, 0.90, 1.00), 0.55);
                float3 rim     = rimCol * fresnel * _RimStrength * (0.45 + 0.55 * ndl);

                // Caustics bawah air halus di punggung ikan
                float caustics = CausticsWave(i.positionWS.xz, _Time.y) * saturate(N.y * 0.8 + 0.2);
                float3 causticsAdd = float3(0.35, 0.82, 0.95) * caustics * _CausticsStrength * (1.0 - eyeMask);

                float3 col = diffuse + specular + finSSS + rim + causticsAdd;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // ─────────────────────────────────────────────────────────────────
        //  PASS 1 — Shadow Caster (inline, selaras dengan animasi renang)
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
                float _Gloss;
                float _SpecStrength;
                float _RimStrength;
                float _ScaleStrength;
                float _CausticsStrength;
                float _WaveFreq;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _SwimSpeed)
                UNITY_DEFINE_INSTANCED_PROP(float, _SwimAmp)
                UNITY_DEFINE_INSTANCED_PROP(float, _PhaseOffset)
            UNITY_INSTANCING_BUFFER_END(Props)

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

                float swimSpeed = UNITY_ACCESS_INSTANCED_PROP(Props, _SwimSpeed);
                float swimAmp   = UNITY_ACCESS_INSTANCED_PROP(Props, _SwimAmp);
                float phase     = UNITY_ACCESS_INSTANCED_PROP(Props, _PhaseOffset);

                float3 posOS = input.positionOS.xyz;
                float t      = max(0.0, input.uv.x);
                float isFin  = step(0.75, input.uv.y);
                float waveArg = _Time.y * swimSpeed + phase - t * _WaveFreq;
                float flex    = (0.04 * (1.0 - saturate(t * 3.5)) + pow(t, 1.85)) * swimAmp;
                posOS.x += sin(waveArg) * flex + isFin * 0.010 * sin(waveArg * 1.35 + posOS.y * 14.0) * saturate(t + 0.20);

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
                float _Gloss;
                float _SpecStrength;
                float _RimStrength;
                float _ScaleStrength;
                float _CausticsStrength;
                float _WaveFreq;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _SwimSpeed)
                UNITY_DEFINE_INSTANCED_PROP(float, _SwimAmp)
                UNITY_DEFINE_INSTANCED_PROP(float, _PhaseOffset)
            UNITY_INSTANCING_BUFFER_END(Props)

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

                float swimSpeed = UNITY_ACCESS_INSTANCED_PROP(Props, _SwimSpeed);
                float swimAmp   = UNITY_ACCESS_INSTANCED_PROP(Props, _SwimAmp);
                float phase     = UNITY_ACCESS_INSTANCED_PROP(Props, _PhaseOffset);

                float3 posOS = input.positionOS.xyz;
                float t      = max(0.0, input.uv.x);
                float isFin  = step(0.75, input.uv.y);
                float waveArg = _Time.y * swimSpeed + phase - t * _WaveFreq;
                float flex    = (0.04 * (1.0 - saturate(t * 3.5)) + pow(t, 1.85)) * swimAmp;
                posOS.x += sin(waveArg) * flex + isFin * 0.010 * sin(waveArg * 1.35 + posOS.y * 14.0) * saturate(t + 0.20);

                o.positionCS = TransformObjectToHClip(posOS);
                return o;
            }

            half4 DepthFrag(DepthVaryings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }

    FallBack Off
}
