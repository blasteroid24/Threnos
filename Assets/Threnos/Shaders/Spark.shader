// Glowing splinters: thin streaks, brightest at the front end. Every color comes from the mesh, so all of them are one draw.
Shader "Threnos/Spark"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+1" }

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

            struct Attributes
            {
                float4 position : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // x runs from the tail to the front, y across.
                half middle = 1 - abs(input.uv.y * 2 - 1);
                half along = input.uv.x * smoothstep(1.0h, 0.9h, input.uv.x);
                half4 color = input.color;
                color.rgb = lerp(color.rgb, half3(1, 1, 1), smoothstep(0.55h, 1.0h, middle) * along * 0.6h);
                color.a *= smoothstep(0.0h, 0.5h, middle) * along;
                return color;
            }
            ENDHLSL
        }
    }
}
