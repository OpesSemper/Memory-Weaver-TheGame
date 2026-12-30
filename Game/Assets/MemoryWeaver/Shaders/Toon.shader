Shader "MemoryWeaver/Toon"
{
    // One toon family for the whole frame: banded light, tinted shadow, rim, inked outline.
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shadow Tint", Color) = (0.55, 0.56, 0.78, 1)
        _DeepShadeColor ("Deep Shadow Tint", Color) = (0.36, 0.36, 0.58, 1)
        _RampThreshold ("Light Edge", Range(0, 1)) = 0.5
        _RampSoftness ("Light Edge Softness", Range(0.001, 0.3)) = 0.03
        _Ambient ("Ambient Light", Range(0, 4)) = 1
        _LightLimit ("Brightest Light", Range(0.5, 8)) = 8
        _RimColor ("Rim Color", Color) = (0.75, 0.80, 1, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.25
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        _OutlineColor ("Outline Color", Color) = (0.10, 0.09, 0.16, 1)
        _OutlineFromBase ("Outline From Base Color", Range(0, 1)) = 0.6
        _OutlineWidth ("Outline Width (pixels at 1080p)", Range(0, 6)) = 2
        _Vanish ("Vanish", Range(0, 1)) = 0
        [HDR] _VanishColor ("Vanish Edge", Color) = (2.2, 2.3, 2.6, 1)
        _Flash ("Hit Flash", Range(0, 1)) = 0
        [HDR] _FlashColor ("Hit Flash Color", Color) = (1.3, 1.28, 1.2, 1)
        _Contact ("Contact Shade", Range(0, 1)) = 1
        _Grain ("Grain Of Stone", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Toggle(_PIECES)] _Pieces ("Shade In Vertex Colors", Float) = 0
        [KeywordEnum(None, Ground, Grass)] _Land ("Land", Float) = 0
        _Straw ("Land: Dry Grass", Color) = (0.37, 0.47, 0.38, 1)
        _Earth ("Land: Bare Earth", Color) = (0.37, 0.35, 0.30, 1)
        [HideInInspector] _HairMiddle ("Hair Middle", Vector) = (0, 0, 0, 0)
        [HideInInspector] _HairTip ("Hair Tip", Vector) = (0, 0, 0, 0)
        [HideInInspector] _CoatMiddle ("Coat Middle", Vector) = (0, 0, 0, 0)
        [HideInInspector] _CoatTip ("Coat Tip", Vector) = (0, 0, 0, 0)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    #include "Scenery.hlsl"

    #pragma shader_feature_local _ _LAND_GROUND _LAND_GRASS
    #pragma shader_feature_local _PIECES

    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor, _ShadeColor, _DeepShadeColor, _RimColor, _EmissionColor, _OutlineColor, _VanishColor, _FlashColor, _Straw, _Earth;
        float4 _HairMiddle, _HairTip, _CoatMiddle, _CoatTip;
        half _RampThreshold, _RampSoftness, _Ambient, _LightLimit, _RimStrength, _OutlineWidth, _OutlineFromBase, _Vanish, _Flash, _Contact, _Grain, _Cull, _Pieces, _Land;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float2 along : TEXCOORD3;
        #if defined(_LAND_GRASS)
        float3 uv : TEXCOORD0; // where the blade stands
        #else
        float2 uv : TEXCOORD0;
        #endif
        #if defined(_PIECES) || defined(_LAND_GRASS)
        half4 shade : COLOR;
        #endif
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    // Bends hair (x) and coat tails (y) along a curve through their middle and tip. 0 is the root, 1 the tip.
    float3 Swayed(float4 positionOS, float3 normalOS, float2 along)
    {
        float3 positionWS = TransformObjectToWorld(positionOS.xyz);
        float2 middle = 2.0 * along * (1.0 - along), tip = along * along;
        float3 coat = _CoatMiddle.xyz * middle.y + _CoatTip.xyz * tip.y;
        // The legs are behind the cloth, so it moves outward freely and inward only a little.
        float3 outward = TransformObjectToWorldNormal(normalOS);
        coat -= outward * min(dot(coat, outward), 0.0) * 0.75;
        return positionWS + _HairMiddle.xyz * middle.x + _HairTip.xyz * tip.x + coat;
    }

    float3 PlaceInWorld(Attributes v)
    {
        #if defined(_LAND_GRASS)
        return BentBlade(v.positionOS.xyz, v.uv, v.shade.g);
        #else
        return Swayed(v.positionOS, v.normalOS, v.along);
        #endif
    }

    // Moss, dry patches, and bare earth beside the path. One pattern for the ground and for the grass on it.
    half3 LandColor(float2 xz, half worn)
    {
        float wide = Fbm(xz * 0.22 + 60, 4), near = Fbm(xz * 0.9 + 60, 3);
        half3 color = lerp(_BaseColor.rgb, _Straw.rgb, smoothstep(0.47, 0.52, wide * 0.6 + near * 0.4));
        half walked = exp(-max(abs(xz.x) - 1.5, 0) * 1.7) * step(9.0, xz.y) + 0.3 * smoothstep(0.52, 0.66, wide) * step(abs(xz.x), 8.6);
        color = lerp(color, _Earth.rgb, smoothstep(0.38, 0.66, walked * worn + (near - 0.5) * 0.7));
        return color * (0.82 + 0.36 * Fbm(xz * 4.0 + 60, 3));
    }

    // Cuts the surface away as the object is forgotten. Returns the glowing edge amount.
    half ClipVanish(float3 positionWS)
    {
        if (_Vanish <= 0.001) return 0;
        half n = Noise(positionWS * 9.0) * 0.7 + Noise(positionWS * 31.0) * 0.3;
        half left = n - _Vanish * 1.1 + 0.05;
        clip(left);
        return 1.0 - smoothstep(0.0, 0.07, left);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                #if defined(_PIECES) || defined(_LAND_GRASS)
                half3 paint : TEXCOORD3;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = PlaceInWorld(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_LAND_GRASS)
                // A blade takes the colour and the light of the ground it stands on. With its own it turns to noise.
                o.paint = LandColor(v.uv.xz, 0) * v.shade.r * 2.0;
                o.positionWS = v.uv + float3(0, 0.03, 0);
                o.normalWS = float3(0, 1, 0);
                #else
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                #if defined(_PIECES)
                o.paint = v.shade.rgb * 1.5;
                #endif
                #endif
                return o;
            }

            half Band(half value)
            {
                return smoothstep(_RampThreshold - _RampSoftness, _RampThreshold + _RampSoftness, value);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half vanishEdge = ClipVanish(i.positionWS);
                #if defined(_LAND_GRASS)
                half3 albedo = i.paint;
                #elif defined(_LAND_GROUND)
                half3 albedo = LandColor(i.positionWS.xz, 1);
                #else
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                #if defined(_PIECES)
                albedo *= i.paint * (1.0 + _Grain * (Fbm(i.positionWS * 3.5, 3) + 0.5 * Noise(i.positionWS * 23.0) - 0.75));
                #endif
                #endif
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

                Light main = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half wrapped = dot(n, main.direction) * 0.5 + 0.5;
                half lit = Band(wrapped) * smoothstep(0.35, 0.65, main.shadowAttenuation);
                half deep = 1.0 - Band(wrapped + 0.28);
                half3 shade = lerp(_ShadeColor.rgb, _DeepShadeColor.rgb, deep);

                half3 ambient = SampleSH(n);
                half3 light = ambient * _Ambient * lerp(shade, 1.0, lit) + main.color * lit;

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = v;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    half reach = lamp.distanceAttenuation * lamp.shadowAttenuation;
                    half facing = smoothstep(0.42 - 0.05, 0.42 + 0.05, dot(n, lamp.direction) * 0.5 + 0.5);
                    // The painted steps reach further than real light, so a lamp made for the scenery is too strong here.
                    half3 tint = lamp.color / max(1.0, Max3(lamp.color.r, lamp.color.g, lamp.color.b) / 1.6);
                    // Painted steps with uneven edges, so lantern pools read as drawn light.
                    half level = sqrt(saturate(reach)) * 5.0;
                    level = max(level + (Noise(i.positionWS * float3(5.0, 1.6, 5.0)) - 0.5) * 0.5 * saturate(level), 0.0);
                    half steps = floor(level) + smoothstep(0.25, 0.75, frac(level));
                    light += tint * facing * lerp(level, steps, 0.6) * 0.2;
                LIGHT_LOOP_END
                #endif

                // Several lights at once must not wash out a painted face.
                half peak = Max3(light.r, light.g, light.b), knee = _LightLimit * 0.7, room = _LightLimit - knee;
                if (peak > knee) light *= (knee + room * (1.0 - exp((knee - peak) / room))) / peak;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                light *= lerp(1.0, SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS)), _Contact);
                #endif
                half3 color = albedo * light;

                half rim = smoothstep(0.62, 0.70, 1.0 - saturate(dot(n, v))) * max(saturate(wrapped + 0.15), 0.35);
                color += rim * _RimStrength * _RimColor.rgb * (ambient + main.color * 0.5);
                color += _EmissionColor.rgb;
                color = lerp(color, _FlashColor.rgb, _Flash);
                color = lerp(color, _VanishColor.rgb, vanishEdge);
                return half4(ThroughAir(color, i.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 color : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                // A dark version of the surface colour reads as drawn; plain black does not.
                half3 base = _BaseColor.rgb * SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, v.uv.xy, 0).rgb;
                o.color = lerp(_OutlineColor.rgb, base * _ShadeColor.rgb * 0.42, _OutlineFromBase);
                o.positionWS = PlaceInWorld(v);
                float4 clip = TransformWorldToHClip(o.positionWS);
                float3 normalCS = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(v.normalOS));
                float2 dir = normalCS.xy / max(length(normalCS.xy), 1e-4);
                // Constant on screen up close, thinner far away so distant shapes stay clean.
                float pixels = _OutlineWidth * lerp(1.0, 0.35, saturate((clip.w - 6.0) / 30.0));
                clip.xy += dir * pixels * (2.0 / 1080.0) * clip.w * float2(_ScreenParams.y / _ScreenParams.x, 1);
                o.positionCS = clip;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(_OutlineWidth - 0.01);
                ClipVanish(i.positionWS);
                return half4(ThroughAir(i.color, i.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = PlaceInWorld(v);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - o.positionWS);
                #else
                float3 lightDirection = _LightDirection;
                #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, normalWS, lightDirection)));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                ClipVanish(i.positionWS);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = PlaceInWorld(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half Frag(Varyings i) : SV_Target
            {
                ClipVanish(i.positionWS);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // Contact shade reads this.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = PlaceInWorld(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                #if defined(_LAND_GRASS)
                o.normalWS = float3(0, 1, 0);
                #else
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                ClipVanish(i.positionWS);
                return half4(normalize(i.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
