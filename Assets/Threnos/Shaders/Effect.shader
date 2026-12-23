// Fight effects drawn by math instead of pictures: smooth at any size, and each one a little different.
Shader "Threnos/Effect"
{
    Properties
    {
        [KeywordEnum(Flash, Pulse, Mark, Dust)] _Shape ("Shape", Float) = 0
        _BaseColor ("Color", Color) = (1, 0.6, 0.12, 1)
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
            #pragma shader_feature_local_fragment _SHAPE_FLASH _SHAPE_PULSE _SHAPE_MARK _SHAPE_DUST
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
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

            // Smooth random bumps, for dust.
            float Noise(float2 place)
            {
                float2 cell = floor(place);
                float2 within = place - cell;
                within *= within * (3 - 2 * within);
                float n = cell.x + cell.y * 57;
                return lerp(
                    lerp(Hash(n), Hash(n + 1), within.x), lerp(Hash(n + 57), Hash(n + 58), within.x), within.y);
            }

            // Metal on metal for an instant: a white-hot point, a long glint along +X, which is the way the strike goes,
            // and a few short rays. No outline and no spikes, or it looks drawn.
            half4 Flash(float2 uv, float radius, float angle)
            {
                float core = exp(-radius * radius * 30) * 1.5;
                float glint = exp(-abs(uv.y) * 30) * exp(-abs(uv.x) * 3.4);
                float rays = pow(abs(cos(angle * 2.5 + _Seed)), 24) * exp(-radius * 6.5) * 0.7;
                float light = saturate((core + glint + rays) * smoothstep(1, 0.7, radius));
                return half4(lerp(_BaseColor.rgb, half3(1, 0.98, 0.94), saturate(light * 1.3 - 0.15) * saturate(1.25 - _Age)), light * light);
            }

            // Pressure in the air, only for specials: a soft swell without a line.
            half4 Pulse(float radius)
            {
                float front = (radius - 0.76) / 0.15;
                return half4(_BaseColor.rgb, (exp(-front * front) * 0.34 + 0.05) * smoothstep(1, 0.86, radius));
            }

            // A puff of dust off the floor: ragged, thin, and wider and thinner with time.
            half4 Dust(float2 uv, float radius)
            {
                float2 place = uv * 1.7 + _Seed * 3.1;
                float bumps = Noise(place) * 0.65 + Noise(place * 2.3 + 7) * 0.35;
                float thick = smoothstep(0.95, 0.15, radius + (bumps - 0.5) * 0.8);
                return half4(_BaseColor.rgb * lerp(0.8, 1.1, bumps), thick * lerp(0.3, 0.14, _Age) * smoothstep(1, 0.8, radius));
            }

            // A soft light where the hit landed, white in the middle. No outline, or it looks like a sticker.
            half4 Mark(float radius)
            {
                half core = 1 - smoothstep(0, 0.36, radius);
                half3 light = lerp(_BaseColor.rgb, half3(1, 1, 1), core * 0.9);
                return half4(light, 1 - smoothstep(0, 1, radius));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float radius = length(input.uv);
                #if defined(_SHAPE_PULSE)
                    half4 color = Pulse(radius);
                #elif defined(_SHAPE_MARK)
                    half4 color = Mark(radius);
                #elif defined(_SHAPE_DUST)
                    half4 color = Dust(input.uv, radius);
                #else
                    half4 color = Flash(input.uv, radius, atan2(input.uv.y, input.uv.x));
                #endif
                color.a *= _BaseColor.a;
                return color;
            }
            ENDHLSL
        }
    }
}
