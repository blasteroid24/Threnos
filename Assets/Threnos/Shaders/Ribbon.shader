// The streak behind a strike: a bright core in a dark edge, thinning out toward its old end.
Shader "Threnos/Ribbon"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 0.6, 0.12, 1)
        _Ink ("Ink", Color) = (0.17, 0.07, 0.16, 1)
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
                half4 _Ink;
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
                half core = smoothstep(0.3h, 0.55h, middle) * smoothstep(0.1h, 0.6h, fresh);
                // Rounds off the front, which would end in a straight cut.
                half front = smoothstep(0.0h, 0.12h, input.uv.x * middle);
                half opacity = smoothstep(0.0h, 0.22h, middle) * fresh * lerp(0.6h, 1.0h, core) * front;
                return half4(lerp(_Ink.rgb, _BaseColor.rgb, core), opacity * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
