Shader "Sakura/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.20,0.48,0.52,0.65)
        _Deep ("Deep", Color) = (0.05,0.18,0.28,0.85)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Shallow;
                float4 _Deep;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float t = _Time.y;
                float2 g = 0;
                g += float2(0.8, 0.6) * cos(dot(p, float2(0.8, 0.6)) * 1.3 + t * 1.4) * 0.05;
                g += float2(-0.4, 0.9) * cos(dot(p, float2(-0.4, 0.9)) * 2.9 + t * 2.1) * 0.035;
                g += float2(0.95, -0.3) * cos(dot(p, float2(0.95, -0.3)) * 5.7 + t * 2.8) * 0.02;
                float3 n = normalize(float3(-g.x, 1, -g.y));

                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fresnel = pow(1 - saturate(dot(n, v)), 4);
                Light light = GetMainLight();
                float spec = pow(saturate(dot(n, normalize(light.direction + v))), 250);

                float3 sky = float3(0.85, 0.66, 0.78);
                float4 body = lerp(_Deep, _Shallow, saturate(1 - v.y));
                float3 color = lerp(body.rgb, sky, fresnel) + light.color * spec * 1.6;
                color = MixFog(color, i.fog);
                return half4(color, saturate(body.a + fresnel * 0.3 + spec));
            }
            ENDHLSL
        }
    }
}
