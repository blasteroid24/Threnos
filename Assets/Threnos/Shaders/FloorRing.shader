// The floor that was struck like a bell: rings of light that run outward, flat on it, each one fainter than the one before.
// It only adds light, so the floor stays visible under it.
Shader "Threnos/FloorRing"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.62, 0.72, 1, 1)
        _Age ("0 when it is struck, 1 when it is gone", Range(0, 1)) = 0
        _Size ("Meters across", Float) = 3.6
    }
    SubShader
    {
        // Under the soft shadows and everything else that is see-through.
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-15" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Age;
                float _Size;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 way : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.way = (input.uv - 0.5) * _Size;
                return output;
            }

            // A thin bright line with a soft glow around it.
            float Ring(float distance, float radius, float width)
            {
                float off = abs(distance - radius) / width;
                return radius > 0 ? exp(-off * off) + 0.35 * exp(-off * 0.55) : 0;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float distance = length(input.way);
                float left = 1 - _Age;
                // Fast at first, as every wave out of a blow.
                float front = _Size * 0.47 * (1 - left * left * left);
                float width = lerp(0.028, 0.05, _Age);
                float light = Ring(distance, front, width)
                    + 0.6 * Ring(distance, front - 0.24, width)
                    + 0.35 * Ring(distance, front - 0.46, width);
                // The place of the blow glows on for a moment.
                light += 0.9 * exp(-distance * distance * 14) * saturate(1 - _Age * 2.6);
                light *= left * left * saturate((_Size * 0.5 - distance) * 5);
                float core = saturate(light - 0.6);
                return half4(lerp(_BaseColor.rgb, half3(1, 1, 1), core * 0.6), saturate(light) * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
