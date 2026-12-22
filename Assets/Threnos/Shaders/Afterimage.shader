// A ghost of a body that has already moved on: a clear outline with little inside.
Shader "Threnos/Afterimage"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.05, 0.72, 0.68, 1)
        _Fill ("Fill", Range(0, 1)) = 0.22
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            // Writes depth, so arms in front of the chest do not add up to a darker patch.
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Fill;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                half3 view : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(world);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.view = GetWorldSpaceNormalizeViewDir(world);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half edge = 1 - saturate(dot(normalize(input.normal), normalize(input.view)));
                return half4(_BaseColor.rgb, saturate(_Fill + edge * edge) * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
