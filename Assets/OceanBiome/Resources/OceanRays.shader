Shader "Ocean/Rays"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float edge = sin(i.uv.x * 3.14159);
                float flicker = 0.6 + 0.4 * sin(_Time.y * 0.9 + i.positionWS.x * 0.7 + i.positionWS.z * 0.4);
                float near = saturate((distance(_WorldSpaceCameraPos, i.positionWS) - 3) / 12);
                float under = step(_WorldSpaceCameraPos.y, 0);
                float a = edge * edge * i.uv.y * i.uv.y * flicker * near * under * 0.11;
                return half4(float3(0.45, 0.80, 0.90) * a, 1);
            }
            ENDHLSL
        }
    }
}
