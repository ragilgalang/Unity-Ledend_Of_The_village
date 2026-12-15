Shader "PaleGarden/Lit"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _Bump ("Tonjolan", Float) = 0
        _Wind ("Angin", Float) = 0
        _Emission ("Pendar", Float) = 0
        _Translucency ("Tembus cahaya", Float) = 0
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
            float _Bump, _Wind, _Emission, _Translucency;
        CBUFFER_END

        // diisi dari C#
        float4 _PaleFogColor;
        float4 _PaleFog;            // x: kerapatan, y: tinggi kabut tanah
        float4 _PaleLightPos[16];   // xyz: posisi, w: jangkauan
        float4 _PaleLightColor[16];

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; float3 color : TEXCOORD3; };

        Varyings vert(Attributes v)
        {
            Varyings o;
            float3 ws = TransformObjectToWorld(v.positionOS.xyz);
            float phase = _Time.y * 0.9 + ws.x * 0.31 + ws.z * 0.27;
            ws.xz += float2(sin(phase) + 0.3 * sin(phase * 2.6), cos(phase * 0.7) * 0.5) * _Wind * v.color.a;
            o.positionWS = ws;
            o.positionCS = TransformWorldToHClip(ws);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            o.color = v.color.rgb;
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

            float Lum(float2 uv) { return dot(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb, float3(0.33, 0.34, 0.33)); }

            // normal dari kecerahan tekstur, tanpa perlu tangent
            float3 Bumped(float3 n, float3 p, float2 uv)
            {
                float2 e = float2(1.0 / 512.0, 0);
                float h = Lum(uv);
                float hu = (Lum(uv + e.xy) - h) * _Bump;
                float hv = (Lum(uv + e.yx) - h) * _Bump;
                float3 dp1 = ddx(p), dp2 = ddy(p);
                float2 du1 = ddx(uv), du2 = ddy(uv);
                float3 c1 = cross(dp2, n), c2 = cross(n, dp1);
                float3 t = c1 * du1.x + c2 * du2.x;
                float3 b = c1 * du1.y + c2 * du2.y;
                float k = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-12));
                return normalize(n - (t * hu + b * hv) * k);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(tex.a - 0.4);
                float3 albedo = tex.rgb * i.color;
                float3 n = normalize(i.normalWS);
                if (_Bump > 0) n = Bumped(n, i.positionWS, i.uv);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = dot(n, sun.direction);
                float diffuse = lerp(saturate(ndl), saturate(ndl * 0.5 + 0.5), _Translucency);
                float shadow = lerp(sun.shadowAttenuation, 1.0, _Translucency * 0.3);
                float3 light = SampleSH(n) + sun.color * diffuse * shadow + _Translucency * 0.06;

                for (int k = 0; k < 16; k++)
                {
                    float3 d = _PaleLightPos[k].xyz - i.positionWS;
                    float range = max(_PaleLightPos[k].w, 0.001);
                    float att = saturate(1 - dot(d, d) / (range * range));
                    light += _PaleLightColor[k].rgb * att * att * saturate(dot(n, normalize(d)) * 0.6 + 0.4);
                }

                float3 color = albedo * light + albedo * _Emission;

                // kabut jarak + kabut yang mengendap di tanah
                float dist = distance(_WorldSpaceCameraPos, i.positionWS);
                float low = exp(-max(0, i.positionWS.y) / max(_PaleFog.y, 0.1));
                float fog = 1 - exp(-dist * _PaleFog.x * (0.55 + 1.6 * low));
                color = lerp(color, _PaleFogColor.rgb, saturate(fog) * (1 - saturate(_Emission * 0.3)));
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
            #pragma fragment frag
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
            half4 frag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - 0.4);
                return 0;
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
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - 0.4);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
}
