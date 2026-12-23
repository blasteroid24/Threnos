// The streak behind a strike: air smeared by speed, brightest in the middle and gone toward its old end. Soft, because a flat
// band with an edge looks drawn.
Shader "Threnos/Ribbon"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 0.6, 0.12, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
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
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half fresh = 1 - saturate(input.uv.x);
                half middle = 1 - abs(input.uv.y * 2 - 1);
                half core = middle * middle * fresh;
                // Rounds off the front, which would end in a straight cut.
                half front = smoothstep(0.0h, 0.12h, input.uv.x * middle);
                half opacity = middle * middle * fresh * fresh * front * 0.6h;
                return half4(lerp(_BaseColor.rgb, half3(1, 0.96, 0.9), 0.35h + 0.5h * core), opacity * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
