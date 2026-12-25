// Puffs of stone dust, all in one mesh. Each corner knows the middle of its puff and turns to the camera here. Drawn like the
// dust in Effect.shader, from the same picture of smooth bumps.
Shader "Threnos/StoneDust"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Smooth random bumps", 2D) = "gray" {}
        _BaseColor ("Color", Color) = (0.6, 0.58, 0.52, 1)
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

            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 middle : POSITION;
                // x and y: which corner, from -1 to 1. z: half the size in meters.
                float3 corner : NORMAL;
                // x: a random number. Unused: y.
                float2 seed : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 bumps : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 place = input.middle.xyz + (right * input.corner.x + up * input.corner.y) * input.corner.z;
                output.position = TransformWorldToHClip(place);
                output.uv = input.corner.xy;
                float turn = input.seed.x * 6.283;
                float2 turned = float2(
                    input.corner.x * cos(turn) - input.corner.y * sin(turn), input.corner.x * sin(turn) + input.corner.y * cos(turn));
                output.bumps = (turned * 1.5 + input.seed.x * 37) * 0.09;
                output.color = input.color * half4(_BaseColor.rgb, 1);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half radius = length(input.uv);
                half bumps = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, input.bumps).r * 0.6h
                    + SAMPLE_TEXTURE2D(_Noise, sampler_Noise, input.bumps * 2.7 + 0.4).r * 0.4h;
                half thick = smoothstep(0.95h, 0.1h, radius + (bumps - 0.5h) * 1.0h) * smoothstep(1.0h, 0.75h, radius);
                return half4(input.color.rgb * lerp(0.72h, 1.12h, bumps), thick * input.color.a);
            }
            ENDHLSL
        }
    }
}
