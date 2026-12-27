Shader "MemoryWeaver/Glow"
{
    // Unlit additive ribbon for threads, weak lines, slashes and particles.
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        _Core ("Core Width", Range(0.01, 1)) = 0.35
        [Toggle] _Round ("Round (particles)", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth Test", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend One One
        ZWrite Off
        ZTest [_ZTest]
        Cull Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Core, _Round, _ZTest;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half d = _Round > 0.5 ? length(i.uv - 0.5) * 2.0 : abs(i.uv.y - 0.5) * 2.0;
                half halo = saturate(1.0 - d);
                half core = 1.0 - smoothstep(_Core * 0.6, _Core, d);
                half strength = (core + halo * halo * 0.45) * i.color.a * _Color.a;
                return half4(_Color.rgb * i.color.rgb * strength, 1);
            }
            ENDHLSL
        }
    }
}
