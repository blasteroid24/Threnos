// Cracks around a blow on the floor, flat on it. They run outward, light glows out of them, and both fade. All of them share one
// mesh in world space. Vertex color: red is how dark they are, green how much light, blue how far they have run.
Shader "Threnos/FloorCracks"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Red: open, green: light, blue: distance from the middle", 2D) = "black" {}
        _Dark ("Inside of a crack", Color) = (0.03, 0.035, 0.03, 0.92)
        [HDR] _Light ("Light", Color) = (0.3, 1.15, 0.1, 1)
    }
    SubShader
    {
        // Under the soft shadows and everything else that is see-through.
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Dark;
                half4 _Light;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformWorldToHClip(input.position.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 crack = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half there = smoothstep(0, 0.12h, input.color.b * 1.12h - crack.b);
                half dark = crack.r * there * input.color.r * _Dark.a;
                half light = crack.g * there * input.color.g;
                return half4(_Dark.rgb * dark + _Light.rgb * light, dark);
            }
            ENDHLSL
        }
    }
}
