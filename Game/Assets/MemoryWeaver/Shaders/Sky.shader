Shader "MemoryWeaver/Sky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.20, 0.27, 0.48, 1)
        _MiddleColor ("Middle", Color) = (0.72, 0.55, 0.60, 1)
        _HorizonColor ("Horizon", Color) = (1.0, 0.74, 0.48, 1)
        _CloudColor ("Cloud", Color) = (1.0, 0.86, 0.76, 1)
        _CloudShade ("Cloud Shade", Color) = (0.55, 0.45, 0.60, 1)
        _CloudAmount ("Cloud Amount", Range(0, 1)) = 0.5
        _Stars ("Stars", Range(0, 1)) = 0
        _Moons ("Moons", Range(0, 1)) = 0
        _MoonA ("White Moon Direction", Vector) = (0.35, 0.55, 0.75, 0)
        _MoonB ("Blue Moon Direction", Vector) = (-0.15, 0.68, 0.72, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor, _MiddleColor, _HorizonColor, _CloudColor, _CloudShade;
                half _CloudAmount, _Stars, _Moons;
                float4 _MoonA, _MoonB;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.dir = positionOS.xyz;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0, a = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    v += a * Noise(p);
                    p = p * 2.03 + 17.1;
                    a *= 0.5;
                }
                return v;
            }

            half3 Moon(half3 sky, float3 dir, float3 moonDir, float size, half3 color)
            {
                float d = distance(dir, normalize(moonDir));
                sky += color * exp(-d * 9.0) * 0.30 * _Moons;
                float disc = 1 - smoothstep(size * 0.97, size, d);
                float spots = smoothstep(0.42, 0.62, Fbm(dir.xy * 26 + moonDir.xy * 9)) * 0.18;
                return lerp(sky, color * (1.15 - spots), disc * _Moons);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = dir.y;
                half3 sky = lerp(_HorizonColor.rgb, _MiddleColor.rgb, smoothstep(-0.02, 0.22, h));
                sky = lerp(sky, _TopColor.rgb, smoothstep(0.15, 0.75, h));

                float2 cell = floor(dir.xz / (abs(h) + 0.35) * 130);
                float star = step(0.9965, Hash(cell)) * Hash(cell + 7.3);
                sky += star * _Stars * smoothstep(0.05, 0.4, h) * 0.9;

                sky = Moon(sky, dir, _MoonA.xyz, 0.075, half3(1.0, 0.98, 0.93));
                sky = Moon(sky, dir, _MoonB.xyz, 0.045, half3(0.66, 0.82, 1.0));

                // Painted cloud bands: two hard-edged steps, drifting slowly.
                float2 p = dir.xz / max(h + 0.18, 0.05) * 0.55 + _Time.y * 0.004;
                float n = Fbm(p * 1.6 + Fbm(p * 2.4) * 0.6);
                float edge = lerp(0.74, 0.40, _CloudAmount);
                float cover = smoothstep(edge, edge + 0.03, n) * smoothstep(-0.01, 0.10, h) * (1 - smoothstep(0.55, 0.95, h));
                float light = smoothstep(edge + 0.09, edge + 0.12, n);
                sky = lerp(sky, lerp(_CloudColor.rgb, _CloudShade.rgb, light), cover * 0.85);

                // Below the horizon lies the sea of clouds.
                float below = smoothstep(0.0, -0.06, h);
                float sea = Fbm(dir.xz / max(-h, 0.03) * 0.35 + _Time.y * 0.006);
                sky = lerp(sky, lerp(_CloudShade.rgb, _CloudColor.rgb, smoothstep(0.42, 0.55, sea)) * 0.9, below);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
