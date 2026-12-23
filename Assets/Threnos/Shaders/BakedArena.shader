// An arena whose light is already in its texture. Optionally wet: it then mirrors a picture of the arena.
Shader "Threnos/BakedArena"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Baked color", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Flicker ("Flicker", Range(0, 0.5)) = 0
        _ShadowColor ("What is left of the light in a fighter's shadow", Color) = (0.3, 0.34, 0.38, 1)
        [Toggle(_WET)] _Wet ("Wet", Float) = 0
        [NoScaleOffset] _WetMap ("Where it is wet", 2D) = "white" {}
        [NoScaleOffset] _Reflection ("Arena seen from its center", Cube) = "black" {}
        _ReflectionStrength ("Reflection strength", Range(0, 2)) = 1
        _ReflectionBlur ("Reflection blur", Range(0, 7)) = 2
        _ArenaRadius ("Distance to the walls", Float) = 13
        _ReflectionHeight ("Height the picture was taken at", Float) = 0.9
        _Ripple ("Ripple", Range(0, 0.2)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_WetMap);
        SAMPLER(sampler_WetMap);
        TEXTURECUBE(_Reflection);
        SAMPLER(sampler_Reflection);

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadowColor;
            half _Flicker;
            half _ReflectionStrength;
            half _ReflectionBlur;
            float _ArenaRadius;
            float _ReflectionHeight;
            half _Ripple;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 position : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 world : TEXCOORD1;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.world = TransformObjectToWorld(input.position.xyz);
            output.position = TransformWorldToHClip(output.world);
            output.uv = input.uv;
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _WET
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // The picture was taken from one point, so follow the ray to the round wall it would really hit.
            float3 TowardWall(float3 from, float3 direction)
            {
                float a = max(dot(direction.xz, direction.xz), 1e-4);
                float b = dot(from.xz, direction.xz);
                float c = dot(from.xz, from.xz) - _ArenaRadius * _ArenaRadius;
                float reach = (-b + sqrt(max(b * b - a * c, 0))) / a;
                return from + direction * reach - float3(0, _ReflectionHeight, 0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                color *= 1 + _Flicker * (half)(sin(_Time.y * 7.3) * 0.5 + sin(_Time.y * 17.9 + input.world.x) * 0.5);

                #if defined(_WET)
                // The arena's own shadows are in the picture. Only the fighters throw theirs now, and only the floor and
                // the water are close enough to catch them.
                half lit = 1;
                #if defined(_MAIN_LIGHT_SHADOWS)
                lit = SampleMainLightRealtimeShadow(TransformWorldToShadowCoord(input.world, false), false);
                color *= lerp(_ShadowColor.rgb, half3(1, 1, 1), lit);
                #endif

                float2 p = input.world.xz;
                float2 wave = float2(
                    sin(p.x * 3.1 + p.y * 1.7 + _Time.y * 0.9) + sin(p.y * 5.3 - p.x * 2.2 - _Time.y * 1.3),
                    sin(p.y * 2.7 - p.x * 1.9 + _Time.y * 1.1) + sin(p.x * 6.1 + p.y * 2.9 + _Time.y * 0.7));
                float3 view = input.world - GetCameraPositionWS();
                float distance = length(view);
                view /= distance;
                // Far ripples are smaller than a pixel and would shimmer, so they flatten out.
                wave *= _Ripple * saturate(1.4 - distance / 12);
                float3 normal = normalize(float3(wave.x, 1, wave.y));
                float3 bounce = reflect(view, normal);
                bounce.y = abs(bounce.y);
                half3 mirrored = SAMPLE_TEXTURECUBE_LOD(
                    _Reflection, sampler_Reflection, TowardWall(input.world, bounce), _ReflectionBlur).rgb;
                half grazing = 1 - saturate(dot(-view, normal));
                half amount = (0.06h + 0.94h * grazing * grazing * grazing) * _ReflectionStrength *
                    SAMPLE_TEXTURE2D(_WetMap, sampler_WetMap, input.uv).r;
                // A real mirror has no shadows, but then the shadow drowns in the shine and the fighters seem to float.
                color += mirrored * amount * (0.35h + 0.65h * lit);
                #endif

                return half4(color * _BaseColor.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
