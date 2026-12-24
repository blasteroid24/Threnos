// Electricity: a line with a white core in a colored glow. The mesh holds places in the world and the way of the line, and each
// line is widened here toward the camera. Every color comes from the mesh, so all of them are one draw.
Shader "Threnos/Arc"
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
                float3 way : NORMAL;
                half4 color : COLOR;
                // The side of the line, how far along it, and half its width in meters.
                float3 shape : TEXCOORD0;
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
                float3 place = input.position.xyz;
                float3 across = cross(input.way, GetCameraPositionWS() - place);
                across *= rsqrt(max(dot(across, across), 1e-9));
                output.position = TransformWorldToHClip(place + across * (input.shape.x * input.shape.z));
                output.color = input.color;
                output.uv = input.shape.xy;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half middle = 1 - abs(input.uv.x);
                // The colored edge is nearly solid, or the line would vanish in front of something white.
                half core = smoothstep(0.7h, 0.9h, middle);
                half4 color = input.color;
                color.rgb = lerp(color.rgb, half3(0.8, 0.91, 1), core);
                color.a *= smoothstep(0.0h, 0.5h, middle) * smoothstep(1.0h, 0.85h, input.uv.y);
                return color;
            }
            ENDHLSL
        }
    }
}
