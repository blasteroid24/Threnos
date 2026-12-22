// Unlit seams that light up from V = 0 to V = 1 as _Power rises.
Shader "Threnos/PowerSeams"
{
    Properties
    {
        [HDR] _Lit ("Lit", Color) = (0.08, 0.85, 0.75, 1)
        [HDR] _Edge ("Edge", Color) = (0.7, 1, 0.95, 1)
        _Dark ("Dark", Color) = (0.03, 0.12, 0.12, 1)
        _Power ("Power", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Lit;
            half4 _Edge;
            half4 _Dark;
            half _Power;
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
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                // A little past the ends, so 0 is fully dark and 1 is fully lit.
                half level = _Power * 1.04h - 0.02h;
                half lit = smoothstep(-0.02h, 0.02h, level - input.uv.y);
                half edge = lit * smoothstep(0.1h, 0.0h, level - input.uv.y) * step(_Power, 0.995h);
                return half4(lerp(lerp(_Dark, _Lit, lit), _Edge, edge).rgb, 1);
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
