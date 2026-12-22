// Fight effects drawn by math instead of pictures: sharp at any size, and each one a little different.
Shader "Threnos/Effect"
{
    Properties
    {
        [KeywordEnum(Burst, Wave, Mark)] _Shape ("Shape", Float) = 0
        _BaseColor ("Color", Color) = (1, 0.6, 0.12, 1)
        _Ink ("Ink", Color) = (0.17, 0.07, 0.16, 1)
        _Age ("Age", Range(0, 1)) = 0
        _Seed ("Seed", Float) = 0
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
            #pragma shader_feature_local_fragment _SHAPE_BURST _SHAPE_WAVE _SHAPE_MARK
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Ink;
                float _Age;
                float _Seed;
                float _Shape;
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
                output.uv = input.uv * 2 - 1;
                return output;
            }

            float Hash(float n)
            {
                return frac(sin(n * 127.1 + 11.7) * 43758.5453);
            }

            // 1 inside, 0 outside, one pixel soft.
            float Inside(float distance, float pixel)
            {
                return saturate(distance / pixel + 0.5);
            }

            // Shards thrown out from the hit, longest toward +X, which is the way the strike goes.
            half4 Burst(float radius, float angle, float pixel)
            {
                const float Shards = 13;
                float cell = (angle / TWO_PI + 0.5) * Shards;
                float id = floor(cell);
                float size = Hash(id + _Seed * 17);
                float off = (Hash(id + _Seed * 31 + 5) - 0.5) * 0.5;
                float toward = 0.6 + 0.4 * cos((id + 0.5) / Shards * TWO_PI - PI);

                float grown = 1 - pow(1 - _Age, 3);
                float tip = lerp(0.4, 0.97, size) * toward * lerp(0.6, 1, grown);
                float tail = tip * 0.96 * pow(_Age, 1.4);
                float along = (radius - tail) / max(tip - tail, 0.001);
                float across = abs(frac(cell) - 0.5 - off) * TWO_PI / Shards * radius;
                float width = 0.1 * toward * (1 - along) * smoothstep(-0.02, 0.25, along) * (1 - 0.5 * _Age);

                float core = 0.13 * (1 - _Age * 2.6);
                float color = max(Inside(width - across, pixel) * step(0, along), Inside(core - radius, pixel));
                float ink = max(
                    Inside(width * 1.3 + 0.018 - across, pixel) * step(0, along) * step(along, 1),
                    Inside(core + 0.022 - radius, pixel) * step(0.001, core));

                half heat = saturate(1 - _Age * 3.5) * saturate(1.1 - radius * 3);
                half3 body = lerp(_BaseColor.rgb, half3(1, 0.98, 0.92), heat);
                return half4(lerp(_Ink.rgb, body, color), max(color, ink));
            }

            // A pressure wave: one sharp front, with thinner ones ringing behind it.
            half4 Wave(float radius, float angle, float pixel)
            {
                float behind = 0.96 - radius;
                float front = Inside(behind, pixel) * pow(saturate(1 - behind / lerp(0.34, 0.09, _Age)), 2);
                float second = Inside(0.012 * (1 - _Age) + pixel * 0.5 - abs(behind - 0.17), pixel) * 0.65;
                float third = Inside(0.008 * (1 - _Age) + pixel * 0.5 - abs(behind - 0.31), pixel) * 0.4;
                return half4(_BaseColor.rgb, max(front, max(second, third)));
            }

            // The figure sand makes on a ringing plate: a ring around a five-petal line.
            half4 Mark(float radius, float angle, float pixel)
            {
                float ring = abs(radius - 0.8);
                float petals = abs(radius - 0.43 - 0.17 * cos(angle * 5 + _Seed)) * 0.75;
                float nearest = min(min(ring - 0.03, petals), radius - 0.05);
                float color = Inside(0.055 - nearest, pixel);
                float ink = Inside(0.1 - nearest, pixel);
                return half4(lerp(_Ink.rgb, _BaseColor.rgb, color), max(color, ink * 0.75));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float radius = length(input.uv);
                float angle = atan2(input.uv.y, input.uv.x);
                float pixel = max(fwidth(input.uv.x), fwidth(input.uv.y));
                #if defined(_SHAPE_WAVE)
                    half4 color = Wave(radius, angle, pixel);
                #elif defined(_SHAPE_MARK)
                    half4 color = Mark(radius, angle, pixel);
                #else
                    half4 color = Burst(radius, angle, pixel);
                #endif
                color.a *= _BaseColor.a;
                return color;
            }
            ENDHLSL
        }
    }
}
