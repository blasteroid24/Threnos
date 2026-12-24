// Fire: soft tongues torn by a moving noise, white-hot inside and red where they die, plus the glow around them. The mesh holds
// only the middle of each one. They are turned to the camera here, so all of them are one draw and cost the processor little.
Shader "Threnos/Flame"
{
    Properties
    {
        _Hot ("Hot", Color) = (1, 0.93, 0.62, 1)
        _Body ("Body", Color) = (1, 0.5, 0.08, 1)
        _Dying ("Dying", Color) = (0.62, 0.1, 0.02, 1)
        [NoScaleOffset] _Noise ("Smooth random bumps", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+1" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            // Adds light where it glows, and covers a little where it is thick, so it also shows in front of a white wall.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                half4 _Hot;
                half4 _Body;
                half4 _Dying;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                // Meters in one tick. A tongue points along it, and a fast one is longer.
                float3 way : NORMAL;
                // Corner in xy, size in z, turn in w.
                float4 shape : TEXCOORD0;
                // Age, seed, strength, kind: 0 is a tongue, 1 a glow in the air, 2 a glow on the floor.
                float4 state : TEXCOORD1;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 state : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.uv = input.shape.xy;
                output.state = input.state;
                float2 corner = input.shape.xy * input.shape.z;
                if (input.state.w > 1.5)
                {
                    float3 floorPlace = input.position.xyz + float3(corner.x, 0, corner.y);
                    output.position = TransformWorldToHClip(floorPlace);
                    return output;
                }

                float3 view = TransformWorldToView(input.position.xyz);
                float2 along = float2(cos(input.shape.w), sin(input.shape.w));
                if (input.state.w < 0.5)
                {
                    float2 way = mul((float3x3)UNITY_MATRIX_V, input.way).xy;
                    float speed = length(way);
                    // Slow ones keep the turn they were given, so they do not all stand in line.
                    along = normalize(lerp(along, way / max(speed, 1e-5), saturate(speed * 60)) + float2(1e-4, 0));
                    corner.x *= 1 + min(speed * 7, 0.9);
                }

                view.xy += along * corner.x + float2(-along.y, along.x) * corner.y;
                output.position = TransformWViewToHClip(view);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float radius = length(input.uv);
                half strength = input.state.z;
                if (input.state.w > 0.5)
                {
                    half near = saturate(1 - radius);
                    half glow = near * near * near * strength;
                    return half4(_Body.rgb * glow, 0);
                }

                half age = input.state.x;
                float2 place = input.uv * float2(1.5, 2.3) + input.state.y * float2(3.1, 7.7) - float2(age * 2.6, 0);
                half torn = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, place * 0.055).r * 0.7h +
                    SAMPLE_TEXTURE2D(_Noise, sampler_Noise, place * 0.14 + 0.37).r * 0.3h;
                // Its front is round and its tail thin, and it is eaten away from the edges as it gets old.
                half thin = input.uv.y * input.uv.y * (1.35h - 0.75h * input.uv.x) + input.uv.x * input.uv.x * 0.8h;
                half heat = saturate(1.12h - thin * 1.25h + (torn - 0.5h) * 1.9h - age * 1.15h);
                heat *= smoothstep(1.0h, 0.72h, radius);
                half cover = smoothstep(0.03h, 0.34h, heat) * strength;
                half bright = heat * (1.0h - 0.45h * age);
                half3 color = lerp(_Dying.rgb, _Body.rgb, smoothstep(0.08h, 0.42h, bright));
                color = lerp(color, _Hot.rgb, smoothstep(0.48h, 0.92h, bright));
                return half4(color * cover, cover * 0.6h);
            }
            ENDHLSL
        }
    }
}
