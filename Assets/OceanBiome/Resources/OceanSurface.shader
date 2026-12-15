Shader "Ocean/Surface"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float crest : TEXCOORD2; float fog : TEXCOORD3; };

            // gelombang Gerstner: arah, panjang, kecuraman
            void Wave(float2 dir, float length, float steep, float3 p, inout float3 offset, inout float3 t, inout float3 b)
            {
                float k = 6.2831853 / length;
                float2 d = normalize(dir);
                float f = k * (dot(d, p.xz) - sqrt(9.8 / k) * _Time.y);
                float a = steep / k;
                offset += float3(d.x * a * cos(f), a * sin(f), d.y * a * cos(f));
                t += float3(-d.x * d.x * steep * sin(f), d.x * steep * cos(f), -d.x * d.y * steep * sin(f));
                b += float3(-d.x * d.y * steep * sin(f), d.y * steep * cos(f), -d.y * d.y * steep * sin(f));
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 off = 0, t = float3(1,0,0), b = float3(0,0,1);
                Wave(float2(1, 0.3), 34, 0.13, p, off, t, b);
                Wave(float2(0.6, 1), 19, 0.12, p, off, t, b);
                Wave(float2(-0.4, 0.8), 11, 0.10, p, off, t, b);
                Wave(float2(0.9, -0.6), 6, 0.08, p, off, t, b);
                p += off;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = normalize(cross(b, t));
                o.crest = off.y;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float time = _Time.y;
                float2 g = 0;
                g += float2(0.8, 0.6) * cos(dot(p, float2(0.8, 0.6)) * 2.1 + time * 2.0) * 0.06;
                g += float2(-0.5, 0.86) * cos(dot(p, float2(-0.5, 0.86)) * 3.7 + time * 2.6) * 0.045;
                g += float2(0.97, -0.25) * cos(dot(p, float2(0.97, -0.25)) * 6.3 + time * 3.3) * 0.025;
                float3 n = normalize(i.normalWS + float3(-g.x, 0, -g.y));
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight();
                float3 color;
                float alpha;

                if (_WorldSpaceCameraPos.y > i.positionWS.y)
                {
                    float fresnel = 0.02 + 0.98 * pow(1 - saturate(dot(n, v)), 5);
                    float3 r = reflect(-v, n);
                    float3 sky = lerp(float3(0.72, 0.84, 0.95), float3(0.20, 0.42, 0.78), saturate(r.y * 1.6));
                    float3 body = lerp(float3(0.004, 0.05, 0.11), float3(0.02, 0.22, 0.30), saturate(i.crest * 0.6 + 0.35));
                    float spec = pow(saturate(dot(r, light.direction)), 300) * 4;
                    color = lerp(body, sky, fresnel) + light.color * spec;
                    float foam = smoothstep(1.0, 1.9, i.crest) * saturate(0.5 + (g.x + g.y) * 8);
                    color = lerp(color, float3(0.9, 0.95, 0.97), foam);
                    alpha = saturate(0.72 + fresnel * 0.28 + foam);
                }
                else
                {
                    // dari bawah: jendela langit di atas kepala, pantulan total di sekelilingnya
                    float facing = saturate(dot(-n, v));
                    float window = smoothstep(0.62, 0.80, facing);
                    float spec = pow(saturate(dot(-v, light.direction)), 40);
                    color = lerp(float3(0.01, 0.12, 0.20), float3(0.45, 0.80, 0.92), window) + light.color * spec * 0.8;
                    alpha = lerp(0.9, 0.55, window);
                }
                color = MixFog(color, i.fog);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
