// A worn plank deck. Its light is already in its picture; a small picture of wood grain that repeats keeps the planks sharp
// close to the camera, and worn iron and polished wood mirror a picture of the arena.
Shader "Threnos/WornDeck"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Baked color", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _ShadowColor ("What is left of the light in a fighter's shadow", Color) = (0.3, 0.34, 0.38, 1)
        [NoScaleOffset] _ShineMap ("Red: where it shines. Green: where there is wood", 2D) = "white" {}
        _ShineSize ("Meters the shine picture covers, around the middle", Float) = 13.2
        _ShineOutside ("Shine and wood outside of it", Vector) = (0.12, 1, 0, 0)
        [NoScaleOffset] _Grain ("Wood grain, two planks wide. Middle gray changes nothing", 2D) = "gray" {}
        _GrainStrength ("Grain strength", Range(0, 2)) = 1
        _PlankWidth ("Width of a plank", Float) = 0.24
        _GrainLength ("Meters of plank in the grain picture", Float) = 0.96
        [NoScaleOffset] _Reflection ("Arena seen from its center", Cube) = "black" {}
        _ReflectionStrength ("Reflection strength", Range(0, 2)) = 1
        _ReflectionBlur ("Reflection blur", Range(0, 7)) = 2
        _ArenaRadius ("Distance to the walls", Float) = 13
        _ReflectionHeight ("Height the picture was taken at", Float) = 0.9
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ShineMap);
        SAMPLER(sampler_ShineMap);
        TEXTURE2D(_Grain);
        SAMPLER(sampler_Grain);
        TEXTURECUBE(_Reflection);
        SAMPLER(sampler_Reflection);

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadowColor;
            half _ReflectionStrength;
            half _ReflectionBlur;
            float _ArenaRadius;
            float _ReflectionHeight;
            half4 _ShineOutside;
            float _ShineSize;
            half _GrainStrength;
            float _PlankWidth;
            float _GrainLength;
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
                float2 p = input.world.xz;
                float2 around = p / _ShineSize + 0.5;
                half2 surface = SAMPLE_TEXTURE2D(_ShineMap, sampler_ShineMap, around).rg;
                surface = all(abs(around - 0.5) < 0.5) ? surface : _ShineOutside.rg;

                // Every plank starts at another place in the grain, so no two look the same. The jump from plank to plank
                // must not count as a change of size, or a blurred line would show there.
                float plank = floor(p.x / _PlankWidth);
                float2 along = float2(p.x / (_PlankWidth * 2), p.y / _GrainLength);
                float2 own = float2(along.x, along.y + frac(plank * 0.6180) + frac(plank * plank * 0.0137));
                half grain = SAMPLE_TEXTURE2D_GRAD(_Grain, sampler_Grain, own, ddx(along), ddy(along)).r;
                color *= 1 + (grain * 2 - 1) * _GrainStrength * surface.g;

                // The arena's own shadows are in the picture. Only the fighters throw theirs now.
                half lit = 1;
                #if defined(_MAIN_LIGHT_SHADOWS)
                lit = SampleMainLightRealtimeShadow(TransformWorldToShadowCoord(input.world, false), false);
                color *= lerp(_ShadowColor.rgb, half3(1, 1, 1), lit);
                #endif

                float3 view = normalize(input.world - GetCameraPositionWS());
                float3 bounce = float3(view.x, abs(view.y), view.z);
                half3 mirrored = SAMPLE_TEXTURECUBE_LOD(
                    _Reflection, sampler_Reflection, TowardWall(input.world, bounce), _ReflectionBlur).rgb;
                half grazing = 1 - saturate((half)-view.y);
                half amount = (0.06h + 0.94h * grazing * grazing * grazing) * _ReflectionStrength * surface.r * (0.6h + 0.8h * grain);
                // A real mirror has no shadows, but then the shadow drowns in the shine and the fighters seem to float.
                color += mirrored * amount * (0.35h + 0.65h * lit);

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
