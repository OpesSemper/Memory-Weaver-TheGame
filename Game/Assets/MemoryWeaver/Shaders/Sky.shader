Shader "MemoryWeaver/Sky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.20, 0.27, 0.48, 1)
        _MiddleColor ("Middle", Color) = (0.72, 0.55, 0.60, 1)
        _HorizonColor ("Horizon", Color) = (1.0, 0.74, 0.48, 1)
        _CloudColor ("Cloud", Color) = (1.0, 0.86, 0.76, 1)
        _CloudShade ("Cloud Shade", Color) = (0.55, 0.45, 0.60, 1)
        _CloudRim ("Cloud Edge Toward The Light", Color) = (1, 0.92, 0.80, 1)
        _CloudAmount ("Cloud Amount", Range(0, 1)) = 0.5
        _Glow ("Glow Around The Light", Range(0, 1)) = 0.5
        _Stars ("Stars", Range(0, 1)) = 0
        _Moons ("Moons", Range(0, 1)) = 0
        _Toward ("Direction Of The Light", Vector) = (0, 0.5, 0.8, 0)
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
            #include "Scenery.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor, _MiddleColor, _HorizonColor, _CloudColor, _CloudShade, _CloudRim;
                half _CloudAmount, _Glow, _Stars, _Moons;
                float4 _Toward, _MoonA, _MoonB;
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

            // The sky is painted on a tall cylinder, so clouds keep their shape all the way round.
            float3 OnCylinder(float3 dir, float wide, float high)
            {
                float2 around = normalize(dir.xz + float2(1e-4, 0)) * wide;
                return float3(around.x, dir.y * high, around.y) + 40.0;
            }

            half3 Moon(half3 sky, float3 dir, float3 moonDir, float size, half3 color)
            {
                float d = distance(dir, normalize(moonDir));
                sky += color * exp(-d * 9.0) * 0.30 * _Moons;
                float disc = 1 - smoothstep(size * 0.97, size, d);
                float spots = smoothstep(0.42, 0.62, Fbm(dir.xy * 26 + moonDir.xy * 9, 4)) * 0.18;
                return lerp(sky, color * (1.15 - spots), disc * _Moons);
            }

            float Cloud(float3 dir, half near)
            {
                float3 p = OnCylinder(dir, 2.1, 5.2) + float3(_Time.y * 0.006, 0, 0);
                float fold = Fbm(p * 1.3 + 9.0, 3);
                // It opens toward the light and gathers at the horizon.
                return Fbm(p + float3(1.1, 0.7, 1.1) * fold, 5) - 0.17 * pow(near, 7) + 0.10 * smoothstep(0.35, 0.0, dir.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir), toward = normalize(_Toward.xyz);
                float h = dir.y;
                half near = saturate(dot(dir, toward));
                half3 sky = lerp(_HorizonColor.rgb, _MiddleColor.rgb, smoothstep(-0.02, 0.20, h));
                sky = lerp(sky, _TopColor.rgb, smoothstep(0.12, 0.60, h));

                float2 place = dir.xz / (abs(h) + 0.35) * 110, cell = floor(place);
                float size = Hash(cell + 7.3);
                float star = step(0.9955, Hash(cell)) * smoothstep(0.12 + 0.3 * size, 0.0, distance(frac(place), 0.5)) * (0.4 + size);
                sky += star * _Stars * smoothstep(0.05, 0.4, h) * 0.9;
                sky += _CloudRim.rgb * 0.5 * (pow(near, 6) * _Glow);

                // Two banks far away, one behind the other.
                float bank = Fbm(OnCylinder(dir, 5.0, 16.0), 4);
                half3 far = lerp(_HorizonColor.rgb, _CloudRim.rgb, 0.25);
                sky = lerp(sky, far, smoothstep(0.0, 0.02, bank * 0.26 - h - 0.02) * 0.75);
                sky = lerp(sky, lerp(_HorizonColor.rgb, _CloudColor.rgb, 0.25), smoothstep(0.0, 0.02, bank * 0.20 - h - 0.035) * 0.85);

                sky = Moon(sky, dir, _MoonA.xyz, 0.048, half3(1.0, 0.98, 0.93));
                sky = Moon(sky, dir, _MoonB.xyz, 0.028, half3(0.66, 0.82, 1.0));

                // Painted clouds in three steps, with a lit edge on the side that faces the light.
                float cloud = Cloud(dir, near), edge = lerp(0.56, 0.41, _CloudAmount);
                half cover = smoothstep(edge, edge + 0.03, cloud);
                if (cover > 0)
                {
                    half lit = saturate((cloud - Cloud(normalize(dir + (toward - dir) * 0.07), near)) * 9.0);
                    half3 body = lerp(_CloudColor.rgb, _CloudShade.rgb, smoothstep(edge + 0.095, edge + 0.135, cloud));
                    body = lerp(body, _CloudRim.rgb, smoothstep(0.06, 0.22, lit) * (0.12 + 0.88 * pow(near, 2.5)));
                    sky = lerp(sky, body, cover * 0.94);
                }

                // Below the horizon lies the sea of clouds.
                float below = smoothstep(0.0, -0.06, h);
                float sea = Fbm(dir.xz / max(-h, 0.03) * 0.35 + _Time.y * 0.006, 4);
                sky = lerp(sky, lerp(_CloudShade.rgb, _CloudColor.rgb, smoothstep(0.42, 0.55, sea)) * 0.9, below);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
