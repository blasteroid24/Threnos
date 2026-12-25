// Folded paper: every facet is flat, its folds are a little lighter, and it lets some light through. For the paper figure, which can be
// crumpled into a ball and torn in two, and for loose sheets, which are one mesh that is already in world space.
// Corners: color as painted, uv = which corner of its facet, uv2 = where it goes in the ball, and which half of a torn sheet it is on.
Shader "Threnos/Paper"
{
    Properties
    {
        [Toggle] _InWorld ("The corners are places in the world", Float) = 0
        _Fold ("How much lighter the folds are", Range(0, 1)) = 0.3
        _Through ("How much light comes through", Range(0, 1)) = 0.35
        _Smoothness ("Shine", Range(0, 1)) = 0.12
        [HideInInspector] _Ball ("Middle of the ball, and how crumpled", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Rip ("How far the halves are apart", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Rustle ("How far the paper trembles, and which way", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Ball;
            float4 _Rip;
            float4 _Rustle;
            half _InWorld;
            half _Fold;
            half _Through;
            half _Smoothness;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            half4 color : COLOR;
            float2 corner : TEXCOORD0;
            float4 ball : TEXCOORD1;
        };

        float3 PlaceOf(Attributes input)
        {
            if (_InWorld > 0.5h) return input.position.xyz;

            float3 world = TransformObjectToWorld(input.position.xyz);
            world += _Rustle.x * sin(input.ball.zxy * 90 + _Rustle.y);
            // The corners do not all give way at once.
            float late = frac(input.ball.x * 57.3 + input.ball.y * 31.7) * 0.35;
            float crumpled = smoothstep(late, 0.65 + late, _Ball.w);
            world = lerp(world, _Ball.xyz + input.ball.xyz, crumpled);
            return world + _Rip.xyz * input.ball.w;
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
                float2 corner : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = PlaceOf(input);
                output.position = TransformWorldToHClip(output.world);
                output.corner = input.corner;
                output.color = half4(SRGBToLinear(input.color.rgb), 1);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(input.world);
                float3 normal = normalize(cross(ddy(input.world), ddx(input.world)));
                normal = dot(normal, view) < 0 ? -normal : normal;

                float3 toEdge = float3(input.corner, 1 - input.corner.x - input.corner.y);
                float3 wide = fwidth(toEdge) * 1.3 + 0.012;
                float3 near = smoothstep(0, wide, toEdge);
                half fold = 1 - min(near.x, min(near.y, near.z));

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
                surface.albedo = lerp(input.color.rgb, sqrt(input.color.rgb), fold * _Fold);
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
