Shader "Sakura/Surface"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.4
        _Wind ("Wind Strength", Float) = 0
        _Translucency ("Translucency", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _Color;
            float _Cutoff;
            float _Wind;
            float _Translucency;
        CBUFFER_END

        // Warna vertex alpha = bobot angin (0 = diam, 1 = paling lentur)
        float3 ApplyWind(float3 positionWS, float weight)
        {
            if (_Wind <= 0.0001 || weight <= 0.0001) return positionWS;
            float t = _Time.y;
            // Gelombang angin utama melintasi hutan + hembusan sekunder + getaran halus daun/ranting
            float wave = t * 1.85 + positionWS.x * 0.16 + positionWS.z * 0.13;
            float gust = 0.65 + 0.35 * sin(t * 0.55 + positionWS.x * 0.045 - positionWS.z * 0.035);
            float mainSway = sin(wave) * gust;
            float flutter = 0.42 * sin(wave * 2.6 + positionWS.y * 0.85) + 0.18 * cos(t * 4.3 + positionWS.x * 0.7 + positionWS.z * 0.6);
            float disp = (mainSway + flutter) * _Wind * weight;
            positionWS.xz += float2(1.0, 0.48) * disp;
            positionWS.y  += 0.22 * sin(wave * 1.9 + positionWS.y * 0.5) * _Wind * weight;
            return positionWS;
        }

        void Clip(float2 uv)
        {
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _Color.a - _Cutoff);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; float3 color : TEXCOORD3; float fog : TEXCOORD4; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = ApplyWind(TransformObjectToWorld(v.positionOS.xyz), v.color.a);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color.rgb;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _Color;
                clip(tex.a - _Cutoff);
                float3 albedo = tex.rgb * i.color;
                float3 n = normalize(i.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = dot(n, light.direction);
                // daun/kelopak tipis: sisi belakang tetap menerima cahaya tembus
                float diffuse = lerp(saturate(ndl), saturate(ndl * 0.5 + 0.5), _Translucency);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float back = pow(saturate(dot(viewDir, -light.direction)), 4.0) * _Translucency;
                float shadow = lerp(light.shadowAttenuation, 1.0, _Translucency * 0.35);
                float3 ambient = SampleSH(n) + _Translucency * 0.12;
                float3 color = albedo * (ambient + light.color * shadow * (diffuse + back * 0.6));
                color = MixFog(color, i.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 positionWS = ApplyWind(TransformObjectToWorld(v.positionOS.xyz), v.color.a);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { Clip(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(ApplyWind(TransformObjectToWorld(v.positionOS.xyz), v.color.a));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { Clip(i.uv); return i.positionCS.z; }
            ENDHLSL
        }
    }
}
