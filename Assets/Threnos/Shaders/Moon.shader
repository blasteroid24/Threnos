// The moon of Vesper's finisher. It shines by itself. The picture holds its brightness in red and the way to the nearest crack in
// green, so cracks can grow out from the place of a blow. With a depth it is drawn as if it were flat at that distance from the
// camera: in front of the walls of any arena and still behind the fighters.
Shader "Threnos/Moon"
{
    Properties
    {
        [NoScaleOffset] _Surface ("Brightness, and the way to a crack", 2D) = "gray" {}
        _Light ("Light", Range(0, 1)) = 1
        _Crack ("How far the cracks go, in meters", Float) = 0
        _Glow ("Light in the cracks", Range(0, 1)) = 0
        _Hit ("Where it was struck", Vector) = (0, 0, 0, 0)
        _Depth ("Drawn at this distance. 0: where it is", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Surface);
            SAMPLER(sampler_Surface);

            CBUFFER_START(UnityPerMaterial)
                float4 _Hit;
                float _Crack;
                float _Depth;
                half _Light;
                half _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 place : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(world);
                if (_Depth > 0)
                {
                    float4 plane = mul(UNITY_MATRIX_P, float4(0, 0, -_Depth, 1));
                    output.position.z = plane.z / plane.w * output.position.w;
                }
                output.place = input.position.xyz;
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.view = GetCameraPositionWS() - world;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 surface = SAMPLE_TEXTURE2D(_Surface, sampler_Surface, input.uv).rg;
                half3 pit = half3(0.22, 0.25, 0.36);
                half3 color = lerp(pit, half3(0.94, 0.94, 0.91), saturate((surface.r - 0.25h) / 0.65h));

                float away = distance(input.place, _Hit.xyz);
                color = lerp(color, pit, saturate((0.42 * _Crack - away) * 2.2) * 0.55);
                // Wide where it was struck, and soon thin.
                half width = saturate((_Crack - away) / (_Crack + 0.01));
                width *= width * 0.75;
                half crack = saturate((width - surface.g) * 6);
                color = lerp(color, lerp(half3(0.012, 0.016, 0.03), half3(1.6, 1.9, 2.6), _Glow), crack);

                half facing = pow(saturate(dot(normalize(input.normal), normalize(input.view))), 0.7);
                half light = max(_Light * (0.37 + 0.75 * facing), crack * _Glow);
                return half4(color * light, 1);
            }
            ENDHLSL
        }
    }
}
