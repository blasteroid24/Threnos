// The moon of Vesper's finisher after it broke. Every corner knows the middle, the spin and the speed of its piece, so the whole
// flight follows from the time since the burst and costs the processor nothing.
Shader "Threnos/MoonPieces"
{
    Properties
    {
        [NoScaleOffset] _Surface ("Brightness in red", 2D) = "gray" {}
        _BaseColor ("Stone inside", Color) = (0.5, 0.53, 0.62, 1)
        _LightColor ("Light that is left in it", Color) = (0.45, 0.6, 1, 1)
        _Since ("Seconds since the burst", Float) = 0
        _Shrink ("Size", Range(0, 1)) = 1
        _Glow ("Light", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+11" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Surface);
            SAMPLER(sampler_Surface);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _LightColor;
                float _Since;
                float _Shrink;
                half _Glow;
            CBUFFER_END

            // Below the middle of the ball, in meters. A piece that lies there is half as thick as this is above the floor.
            static const float Floor = -3.2;
            static const float Gravity = 4.9;

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float3 middle : TEXCOORD1;
                float4 spin : TEXCOORD2;
                // How fast it flies, how large it is, and 1 on the outside of the moon.
                float3 own : TEXCOORD3;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 light : TEXCOORD0;
                float3 uv : TEXCOORD1;
            };

            float3 Turned(float3 way, float3 axis, float angle)
            {
                return way * cos(angle) + cross(axis, way) * sin(angle) + axis * (dot(axis, way) * (1 - cos(angle)));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 away = normalize(input.middle);
                float3 speed = (away * float3(2.2, 3.4, 6.2) + float3(-0.6, 3.6, 0)) * input.own.x;
                float3 place = input.middle + speed * _Since;
                place.y -= Gravity * _Since * _Since;
                bool lies = place.y < Floor;
                place.y = max(place.y, Floor);

                // Nothing flies between the camera and the two on the floor. What comes near is gone before it is there.
                float size = input.middle.x > 1.9 ? 0 : input.own.y * _Shrink * saturate((3.4 - place.x) / 1.2);
                float angle = input.spin.w * _Since * (lies ? 0.35 : 1);
                float3 corner = Turned(input.position.xyz, input.spin.xyz, angle) * size;
                float3 normal = TransformObjectToWorldNormal(Turned(input.normal, input.spin.xyz, angle));

                output.position = TransformWorldToHClip(TransformObjectToWorld(place + corner));
                Light sun = GetMainLight();
                output.light = sun.color * saturate(dot(normal, sun.direction)) + SampleSH(normal);
                output.uv = float3(input.uv, input.own.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half bright = SAMPLE_TEXTURE2D(_Surface, sampler_Surface, input.uv.xy).r;
                half3 stone = lerp(_BaseColor.rgb, half3(0.78, 0.78, 0.75) * bright, input.uv.z);
                return half4(stone * input.light + _LightColor.rgb * _Glow, 1);
            }
            ENDHLSL
        }
    }
}
