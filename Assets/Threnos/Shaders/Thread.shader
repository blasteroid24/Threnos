// A thin thread of light that shows a sound on its way: a bright core in a soft glow, gone at both ends. It only adds light, so
// it is readable in front of dark clothes as well as in front of a fire.
Shader "Threnos/Thread"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.62, 0.72, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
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
                half middle = 1 - abs(input.uv.y * 2 - 1);
                half core = smoothstep(0.55h, 0.85h, middle);
                half ends = saturate(input.uv.x * 6) * saturate((1 - input.uv.x) * 6);
                half opacity = (middle * middle * 0.55h + core) * ends;
                return half4(lerp(_BaseColor.rgb, half3(1, 1, 1), core * 0.7h), saturate(opacity) * _BaseColor.a);
            }
            ENDHLSL
        }

        // The part behind an arm or the chest, fainter, so the way of the sound never breaks off.
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            ZTest Greater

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
                half middle = 1 - abs(input.uv.y * 2 - 1);
                half core = smoothstep(0.55h, 0.85h, middle);
                half ends = saturate(input.uv.x * 6) * saturate((1 - input.uv.x) * 6);
                half opacity = (middle * middle * 0.55h + core) * ends;
                return half4(lerp(_BaseColor.rgb, half3(1, 1, 1), core * 0.7h), saturate(opacity) * _BaseColor.a * 0.45h);
            }
            ENDHLSL
        }
    }
}
