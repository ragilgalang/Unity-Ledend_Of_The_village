Shader "PaleGarden/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _PaleFogColor;
            float4 _PaleZenith;
            float4 _PaleMoonDir;
            float _PaleNight;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash(float3 p) { return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453); }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 color = lerp(_PaleFogColor.rgb, _PaleZenith.rgb, smoothstep(0.02, 0.7, d.y));
                float m = saturate(dot(d, normalize(_PaleMoonDir.xyz)));
                float disc = smoothstep(0.9993, 0.9996, m);
                float3 tint = lerp(float3(0.95, 0.92, 0.86), float3(0.75, 0.82, 1.0), _PaleNight);
                color += tint * (disc * lerp(0.6, 2.2, _PaleNight) + pow(m, 90) * 0.25);
                float star = step(0.9975, Hash(floor(d * 260)));
                color += star * _PaleNight * saturate(d.y * 2) * 0.8;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
