Shader "PaleGarden/Water"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _PaleFogColor;
            float4 _PaleFog;
            float4 _PaleZenith;
            float4 _PaleMoonDir;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float t = _Time.y;
                float2 g = float2(cos(p.x * 1.9 + p.y * 0.7 + t), cos(p.y * 2.3 - p.x * 0.5 - t * 1.2)) * 0.018;
                float3 n = normalize(float3(-g.x, 1, -g.y));
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 r = reflect(-v, n);
                float fresnel = 0.15 + 0.85 * pow(1 - saturate(dot(n, v)), 4);
                float3 sky = lerp(_PaleFogColor.rgb, _PaleZenith.rgb, saturate(r.y));
                float3 color = lerp(float3(0.015, 0.02, 0.022), sky, fresnel);
                color += pow(saturate(dot(r, normalize(_PaleMoonDir.xyz))), 400) * 1.5;
                float fog = 1 - exp(-distance(_WorldSpaceCameraPos, i.positionWS) * _PaleFog.x);
                return half4(lerp(color, _PaleFogColor.rgb, saturate(fog)), 0.94);
            }
            ENDHLSL
        }
    }
}
