// Cloth and lanterns that sway a little in the wind of the ride. Their light is already in the picture.
Shader "Threnos/SwayingCloth"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Baked color", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Wind ("Wind: 1 is as built, 0 is still air", Range(0, 2)) = 1
        _Beat ("Swings a second, times 2 pi", Float) = 1.7
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Wind;
            float _Beat;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float2 uv : TEXCOORD0;
            float2 sway : TEXCOORD1; // how far this point swings in meters, and where in the swing it begins
        };

        struct Varyings
        {
            float4 position : SV_POSITION;
            float2 uv : TEXCOORD0;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            float3 world = TransformObjectToWorld(input.position.xyz);
            float t = _Time.y * _Beat + input.sway.y;

            // The wind blows toward the end of the train: things lean that way and swing around the lean.
            float along = -0.35 + sin(t) * 0.7 + sin(t * 2.3 + 1.1) * 0.3;
            float across = sin(t * 0.8 + 2.0) * 0.45;
            world += float3(along, 0, across) * (input.sway.x * _Wind);
            output.position = TransformWorldToHClip(world);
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

            half4 Frag(Varyings input) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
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
