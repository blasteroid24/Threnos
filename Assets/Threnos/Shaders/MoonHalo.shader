// The soft light around the moon of Vesper's finisher: one square that turns to the camera. It lies behind the ball, so only what
// is beside the ball is drawn.
Shader "Threnos/MoonHalo"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.36, 0.47, 0.95, 1)
        _Radius ("Radius of the moon in meters", Float) = 3.2
        _Light ("Light", Range(0, 1)) = 1
        _Depth ("Drawn at this distance. 0: behind the middle of the moon", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Radius;
                float _Depth;
                half _Light;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 radii : TEXCOORD0;
            };

            Varyings Vert(float4 corner : POSITION)
            {
                Varyings output;
                // The square of the mesh goes from -0.5 to 0.5, and the light ends within two radii.
                float2 radii = corner.xy * 4;
                float3 middle = TransformObjectToWorld(float3(0, 0, 0));
                float3 away = normalize(middle - GetCameraPositionWS());
                float3 right = normalize(cross(UNITY_MATRIX_V[1].xyz, away));
                float3 up = cross(away, right);
                float3 world = middle + away * (0.2 * _Radius) + (right * radii.x + up * radii.y) * _Radius;
                output.position = TransformWorldToHClip(world);
                if (_Depth > 0)
                {
                    float4 plane = mul(UNITY_MATRIX_P, float4(0, 0, -_Depth, 1));
                    output.position.z = plane.z / plane.w * output.position.w;
                }
                output.radii = radii;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half near = saturate((1.75 - length(input.radii)) / 0.79);
                return half4(_BaseColor.rgb * (pow(near, 2.6) * _Light * 0.9), 1);
            }
            ENDHLSL
        }
    }
}
