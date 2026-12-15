Shader "Ocean/Lit"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _Sway ("Ayunan arus", Float) = 0
        _Swim ("Kibasan renang", Float) = 0
        _Caustics ("Kaustik", Float) = 1
        _Emission ("Pendar", Float) = 0
        _Cutoff ("Cutoff", Range(0,1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Sway, _Swim, _Caustics, _Emission, _Cutoff;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; float3 color : TEXCOORD3; float fog : TEXCOORD4; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 pos = v.positionOS.xyz;
                // alpha warna vertex = bobot gerak
                pos.x += sin(_Time.y * 6.0 + pos.z * 2.2) * _Swim * v.color.a;
                float3 ws = TransformObjectToWorld(pos);
                float phase = _Time.y * 1.1 + ws.x * 0.19 + ws.z * 0.23 + ws.y * 0.35;
                ws.xz += float2(sin(phase), 0.6 * cos(phase * 0.8)) * _Sway * v.color.a;
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color.rgb;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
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
            float Caustic(float2 p)
            {
                float t = _Time.y * 0.7;
                float2 q = p * 0.55;
                q += float2(sin(q.y * 1.3 + t), cos(q.x * 1.1 - t));
                float a = abs(sin(q.x + t) + sin(q.y * 1.2 - t * 0.8));
                float2 r = p * 0.83 + float2(cos(p.y * 0.4 - t), sin(p.x * 0.37 + t));
                float b = abs(sin(r.x - t * 0.6) + sin(r.y + t));
                return pow(saturate(1 - a * 0.6), 4) + pow(saturate(1 - b * 0.6), 4);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(tex.a - _Cutoff);
                float3 albedo = tex.rgb * i.color;
                float3 n = normalize(i.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float diffuse = saturate(dot(n, light.direction) * 0.6 + 0.4);
                float depth = max(0, -i.positionWS.y);
                // air menyerap merah lebih dulu, lalu hijau, lalu biru
                float3 absorb = exp(-depth * float3(0.075, 0.032, 0.020));
                float3 sun = light.color * light.shadowAttenuation * diffuse;
                float caustic = Caustic(i.positionWS.xz) * _Caustics * saturate(n.y + 0.3) * exp(-depth * 0.07) * step(i.positionWS.y, 0);
                float3 color = albedo * (SampleSH(n) + sun + caustic * light.color * 0.9) * absorb;
                color += albedo * _Emission;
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
            #pragma vertex vertShadow
            #pragma fragment fragDepth
            float3 _LightDirection;
            Varyings vertShadow(Attributes v)
            {
                Varyings o = vert(v);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 fragDepth(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return i.positionCS.z;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            half4 fragDepth(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
}
