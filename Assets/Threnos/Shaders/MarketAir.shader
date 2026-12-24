// The see-through things of the night market: steam over the pots, smoke from the engine, the glow around lamps, and sparks.
// Every piece is a small square that faces the camera. All four corners start in one place.
Shader "Threnos/MarketAir"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Color ("Color and strength", Color) = (1, 1, 1, 0.5)
        [NoScaleOffset] _Noise ("Clouds", 2D) = "gray" {}
        _Wind ("Wind: 1 is as built, 0 is still air", Range(0, 2)) = 1
        _Lean ("How far the top is blown along, per meter of height", Float) = 0.35
        _Rise ("Clouds rising, in pictures a second", Float) = 0.12
        [KeywordEnum(Steam, Glow, Sparks)] _Shape ("Shape", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _To ("Blend with what is behind", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha [_To]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _SHAPE_STEAM _SHAPE_GLOW _SHAPE_SPARKS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Color;
                half _Wind;
                float _Lean;
                float _Rise;
                float _To;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                float2 size : TEXCOORD1; // width and height in meters
                float2 own : TEXCOORD2; // a number of its own, and its strength
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 cloud : TEXCOORD1;
                half strength : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.position.xyz);
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                output.strength = (half)input.own.y;
                output.cloud = 0;

                #if defined(_SHAPE_STEAM)
                // It stands upright on the pot, widens and leans away with the wind.
                float high = input.uv.y;
                world += right * ((input.uv.x - 0.5) * input.size.x * (0.45 + 0.55 * high));
                world.y += high * input.size.y;
                world.x -= high * high * input.size.y * _Lean * _Wind;
                output.cloud = input.uv * float2(0.32, 0.26 * input.size.y / max(input.size.x, 0.1)) + float2(input.own.x, input.own.x * 0.7);
                #elif defined(_SHAPE_SPARKS)
                float life = frac(_Time.y * (0.10 + 0.09 * frac(input.own.x * 7.3)) + input.own.x);
                world.y += life * input.size.y * (1 - 0.35 * life);
                world.x -= life * life * input.size.y * 1.5 * _Wind;
                world.xz += float2(sin(_Time.y * 1.7 + input.own.x * 40), cos(_Time.y * 1.3 + input.own.x * 60)) * (0.14 * life);
                world += (right * (input.uv.x - 0.5) + up * (input.uv.y - 0.5)) * input.size.x;
                output.strength *= (half)(saturate(life * 8) * (1 - life));
                #else
                world += right * ((input.uv.x - 0.5) * input.size.x) + up * ((input.uv.y - 0.5) * input.size.y);
                // A flame behind paper is never quite still, but it is far from a flicker.
                output.strength *= (half)(1 + 0.07 * sin(_Time.y * 1.3 + input.own.x * 6.3) + 0.04 * sin(_Time.y * 3.1 + input.own.x * 17));
                #endif

                output.position = TransformWorldToHClip(world);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(_SHAPE_STEAM)
                half2 side = half2(1 - abs(input.uv.x * 2 - 1), input.uv.y);
                half shape = saturate(side.x * 1.6h) * saturate(side.y * 7) * (1 - side.y) * (1 - side.y * 0.4h);
                half a = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, input.cloud - float2(0, _Time.y * _Rise)).r;
                half b = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, input.cloud * 1.9 + float2(0.37, -_Time.y * _Rise * 1.6)).r;
                shape *= saturate((a + b - 0.78h) * 2.4h);
                #else
                half shape = saturate(1 - length(input.uv * 2 - 1));
                shape *= shape;
                #endif
                return half4(_Color.rgb * _BaseColor.rgb, saturate(shape * _Color.a * input.strength));
            }
            ENDHLSL
        }
    }
}
