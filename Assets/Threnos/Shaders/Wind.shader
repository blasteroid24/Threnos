// Air that is seen: thin pale lines and rings that Oriel's paper pushes away. The mesh holds places in the world and the way of the line, and
// each line is widened here toward the camera. How much of it is there comes from the mesh, so all of them are one draw.
Shader "Threnos/Wind"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.9, 0.95, 0.97, 1)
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
                float3 way : NORMAL;
                half4 color : COLOR;
                // Meters to the side, and which edge of the line this is.
                float2 shape : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half strength : TEXCOORD0;
                half edge : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 place = input.position.xyz;
                float3 across = cross(input.way, GetCameraPositionWS() - place);
                across *= rsqrt(max(dot(across, across), 1e-9));
                output.position = TransformWorldToHClip(place + across * input.shape.x);
                output.strength = input.color.a;
                output.edge = input.shape.y;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(_BaseColor.rgb, input.strength * _BaseColor.a * (1 - input.edge * input.edge));
            }
            ENDHLSL
        }
    }
}
