// Thin see-through layers: drifting mist, the glow around the singing Muse, and the motes that rise from her.
Shader "Threnos/Haze"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Color ("Color and strength", Color) = (1, 1, 1, 0.5)
        [NoScaleOffset] _Noise ("Noise in blue", 2D) = "gray" {}
        _Drift ("Drift", Vector) = (0.01, 0, -0.016, 0.004)
        _Tiling ("Noise tiling", Vector) = (0.045, 0.16, 0.09, 0.27)
        _Pulse ("Pulse", Range(0, 1)) = 0
        _PulseSpeed ("Pulse speed", Float) = 0.9
        [KeywordEnum(Strip, Round, Motes)] _Shape ("Shape", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _To ("Blend with what is behind", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha [_To]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _SHAPE_STRIP _SHAPE_ROUND _SHAPE_MOTES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Color;
                float4 _Drift;
                float4 _Tiling;
                half _Pulse;
                float _PulseSpeed;
                float _To;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                float2 meters : TEXCOORD1;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 meters : TEXCOORD1;
                half strength : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.position.xyz);
                output.strength = 1 + _Pulse * (half)sin(_Time.y * _PulseSpeed);
                #if defined(_SHAPE_MOTES)
                // All four corners start in one place. Every mote rises, sways and fades by its own number.
                float own = input.meters.x;
                float life = frac(_Time.y * (0.05 + 0.05 * input.meters.y) + own);
                world += float3(sin(_Time.y * 0.5 + own * 40) * 0.25, life * 3.2, cos(_Time.y * 0.4 + own * 60) * 0.2);
                float size = 0.018 + 0.03 * input.meters.y;
                float2 corner = (input.uv - 0.5) * 2 * size;
                world += UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y;
                output.strength *= sin(life * PI) * (0.6 + 0.4 * sin(_Time.y * 2 + own * 90));
                #endif
                output.position = TransformWorldToHClip(world);
                output.uv = input.uv;
                output.meters = input.meters;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(_SHAPE_STRIP)
                half2 side = saturate(min(input.uv, 1 - input.uv) * half2(5, 2.6));
                half shape = side.x * side.y * side.y * (3 - 2 * side.y);
                half a = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, input.meters * _Tiling.xy + _Drift.xy * _Time.y, 4).b;
                half b = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, input.meters * _Tiling.zw + _Drift.zw * _Time.y, 4).b;
                shape *= saturate((a + b - 0.62h) * 1.5h);
                #else
                half shape = saturate(1 - length(input.uv * 2 - 1));
                shape *= shape;
                #endif
                return half4(_Color.rgb * _BaseColor.rgb, saturate(shape * _Color.a * input.strength));
            }
            ENDHLSL
        }
    }
}
