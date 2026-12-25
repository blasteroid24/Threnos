// Folded paper: every facet is flat, its folds are a little lighter, and it lets some light through. For Oriel's copies, which are her own
// body with few flat faces and fold shut like a fan, and for loose sheets, which are one mesh that is already in world space.
// Corners of loose sheets: color as painted, with alpha 0 when the back is coral, and uv = which corner of its facet.
Shader "Threnos/Paper"
{
    Properties
    {
        [Toggle] _InWorld ("The corners are places in the world", Float) = 0
        _Fold ("How much lighter the folds are", Range(0, 1)) = 0.3
        _Through ("How much light comes through", Range(0, 1)) = 0.35
        _Smoothness ("Shine", Range(0, 1)) = 0.12
        [NoScaleOffset] _BaseMap ("What a copy looks like", 2D) = "white" {}
        _Paper ("The color of the sheet a copy is made of", Color) = (0.87, 0.85, 0.8, 1)
        _PaperShare ("How much of it shows through", Range(0, 1)) = 0.12
        [HideInInspector] _Pleat ("Where a copy stands, and which way it looks", Vector) = (0, 0, 0, 1)
        [HideInInspector] _Open ("0 is folded shut, 1 is all of it", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Pleat;
            half4 _Paper;
            float _Open;
            half _PaperShare;
            half _InWorld;
            half _Fold;
            half _Through;
            half _Smoothness;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        struct Attributes
        {
            float4 position : POSITION;
            half4 color : COLOR;
            float2 uv : TEXCOORD0;
        };

        // A folding screen that stands: it gets thin along the way it looks, and its folds go left and right.
        float3 Pleated(float3 world)
        {
            float shut = 1 - _Open;
            float2 ahead = _Pleat.zw;
            float2 across = float2(ahead.y, -ahead.x);
            float2 from = world.xz - _Pleat.xy;
            float deep = dot(from, ahead);
            float wide = dot(from, across);
            float fold = abs(frac(deep * 2.5) * 2 - 1) - 0.5;
            deep *= 1 - 0.97 * shut;
            wide = wide * (1 - 0.65 * shut) + fold * 0.16 * shut * min(1, _Open * 4 + 0.3);
            world.xz = _Pleat.xy + ahead * deep + across * wide;
            return world;
        }

        float3 PlaceOf(Attributes input)
        {
            return _InWorld > 0.5h ? input.position.xyz : Pleated(TransformObjectToWorld(input.position.xyz));
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = PlaceOf(input);
                output.position = TransformWorldToHClip(output.world);
                output.uv = input.uv;
                output.color = half4(SRGBToLinear(input.color.rgb), input.color.a);
                return output;
            }

            half4 Frag(Varyings input, bool isFront : SV_IsFrontFace) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(input.world);
                float3 normal = normalize(cross(ddy(input.world), ddx(input.world)));
                normal = dot(normal, view) < 0 ? -normal : normal;

                half3 albedo;
                if (_InWorld > 0.5h)
                {
                    float3 toEdge = float3(input.uv, 1 - input.uv.x - input.uv.y);
                    float3 wide = fwidth(toEdge) * 1.3 + 0.012;
                    float3 near = smoothstep(0, wide, toEdge);
                    half fold = 1 - min(near.x, min(near.y, near.z));
                    albedo = isFront || input.color.a > 0.5h ? input.color.rgb : half3(0.672, 0.065, 0.069);
                    albedo = lerp(albedo, sqrt(albedo), fold * _Fold);
                }
                else
                {
                    albedo = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb, _Paper.rgb, _PaperShare);
                }

                InputData place = (InputData)0;
                place.positionWS = input.world;
                place.positionCS = input.position;
                place.normalWS = normal;
                place.viewDirectionWS = view;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                place.shadowCoord = TransformWorldToShadowCoord(input.world);
                #endif
                place.bakedGI = SampleSH(normal);
                place.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.position);
                place.shadowMask = half4(1, 1, 1, 1);
                place.preExposureMultiplier = 1;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);
                Light sun = GetMainLight();
                surface.emission = surface.albedo * sun.color * (saturate(-dot(normal, sun.direction)) * _Through);
                return half4(UniversalFragmentPBR(place, surface).rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 Vert(Attributes input) : SV_POSITION
            {
                return ApplyShadowClamping(
                    TransformWorldToHClip(ApplyShadowBias(PlaceOf(input), _LightDirection, _LightDirection)));
            }

            half4 Frag() : SV_Target
            {
                return 0;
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

            float4 Vert(Attributes input) : SV_POSITION
            {
                return TransformWorldToHClip(PlaceOf(input));
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
