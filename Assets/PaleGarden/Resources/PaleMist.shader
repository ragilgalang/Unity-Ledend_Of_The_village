Shader "PaleGarden/Mist"
{
    Properties { _Alpha ("Ketebalan", Float) = 0.16 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Alpha;
            CBUFFER_END
            float4 _PaleFogColor;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz * 0.075 + float2(_Time.y * 0.05, _Time.y * 0.02);
                float n = Noise(p) * 0.6 + Noise(p * 2.7 - _Time.y * 0.06) * 0.4;
                float dist = distance(_WorldSpaceCameraPos, i.positionWS);
                float fade = saturate((dist - 2) / 12) * saturate((90 - dist) / 40);
                float level = saturate(abs(_WorldSpaceCameraPos.y - i.positionWS.y) / 0.8);
                float a = smoothstep(0.42, 0.85, n) * fade * level * _Alpha;
                return half4(_PaleFogColor.rgb * 1.15, a);
            }
            ENDHLSL
        }
    }
}
