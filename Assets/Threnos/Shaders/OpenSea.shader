// Shallow water between the arena and the horizon. Near the arena its color is baked; farther out waves and foam roll in,
// and at the very end it fades into the far picture, so no edge shows.
Shader "Threnos/OpenSea"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Baked color near the arena", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _Waves ("Slope in red and green, foam in blue", 2D) = "gray" {}
        [NoScaleOffset] _Reflection ("Arena seen from its center", Cube) = "black" {}
        _SeaColor ("Open sea", Color) = (0.15, 0.22, 0.23, 1)
        _FoamColor ("Foam", Color) = (0.8, 0.82, 0.8, 1)
        _ReflectionStrength ("Reflection strength", Range(0, 2)) = 1
        _ReflectionBlur ("Reflection blur", Range(0, 7)) = 1
        _ArenaRadius ("Distance to the walls", Float) = 13
        _ReflectionHeight ("Height the picture was taken at", Float) = 1.1
        _Calm ("Ripple near the arena", Range(0, 1)) = 0.12
        _Rough ("Ripple of the open sea", Range(0, 1)) = 0.2
        _FadeStart ("Where the far picture begins to take over", Float) = 22
        _FadeEnd ("Where only the far picture is left", Float) = 39
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Waves);
        SAMPLER(sampler_Waves);
        TEXTURECUBE(_Reflection);
        SAMPLER(sampler_Reflection);

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _SeaColor;
            half4 _FoamColor;
            half _ReflectionStrength;
            half _ReflectionBlur;
            float _ArenaRadius;
            float _ReflectionHeight;
            half _Calm;
            half _Rough;
            float _FadeStart;
            float _FadeEnd;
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
            float3 world : TEXCOORD1;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.world = TransformObjectToWorld(input.position.xyz);
            output.position = TransformWorldToHClip(output.world);
            output.uv = input.uv;
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.world.xz;
                float out_ = length(p);
                float3 view = input.world - GetCameraPositionWS();
                float distance = length(view);
                view /= distance;
                half open = smoothstep(11.5, 15.5, out_);

                half3 a = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, p * 0.21 + float2(0.013, 0.021) * _Time.y).rgb;
                half3 b = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, p.yx * 0.083 - float2(0.017, 0.009) * _Time.y).rgb;
                half2 slope = (a.rg + b.rg - 1) * lerp(_Calm, _Rough, open) * saturate(1.5 - distance / 30);
                float3 normal = normalize(float3(slope.x, 1, slope.y));
                float3 bounce = reflect(view, normal);
                bounce.y = abs(bounce.y) + 0.01;

                // The picture was taken from one point, so follow the ray to the round wall it would really hit.
                float qa = max(dot(bounce.xz, bounce.xz), 1e-4);
                float qb = dot(p, bounce.xz);
                float qc = out_ * out_ - _ArenaRadius * _ArenaRadius;
                float reach = (-qb + sqrt(max(qb * qb - qa * qc, 0))) / qa;
                float3 seen = lerp(input.world + bounce * reach - float3(0, _ReflectionHeight, 0), bounce * 10, open);
                half3 mirrored = SAMPLE_TEXTURECUBE_LOD(_Reflection, sampler_Reflection, seen, _ReflectionBlur).rgb;
                half grazing = 1 - saturate(dot(-view, normal));
                half amount = (0.05h + 0.95h * grazing * grazing * grazing * grazing) * _ReflectionStrength;

                half3 color = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb, _SeaColor.rgb, open);
                color = lerp(color, mirrored, saturate(amount));

                // Rows of foam roll toward the arena and break up as they come.
                half row = sin(out_ * 1.15 + _Time.y * 0.55 + b.b * 9);
                half foam = smoothstep(0.45, 1, row) * smoothstep(0.42, 0.78, a.b) * open * saturate(1.6 - distance / 26);
                color = lerp(color, _FoamColor.rgb, foam * 0.75h);

                half far = smoothstep(_FadeStart, _FadeEnd, out_);
                half3 horizon = SAMPLE_TEXTURECUBE_LOD(_Reflection, sampler_Reflection, float3(p.x, -out_ * 0.035, p.y), 0).rgb;
                return half4(lerp(color, horizon, far) * _BaseColor.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
