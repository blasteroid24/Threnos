// Bako's rock: wet granite with light deep in its cracks. All rocks share one mesh, already in world space. The vertex color
// carries what differs: red is how much light comes out of the cracks, green how bright the stone is (200 of 255 is as in the picture).
Shader "Threnos/Rock"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Color, and in alpha the cracks with light", 2D) = "gray" {}
        [NoScaleOffset] _BumpMap ("Bumps", 2D) = "bump" {}
        _BumpScale ("Strength of the bumps", Range(0, 2)) = 1
        _Smoothness ("How wet", Range(0, 1)) = 0.58
        _Halo ("Glow beside the cracks", Range(0, 2)) = 0.4
        [HDR] _Light ("Light in the cracks", Color) = (0.3, 1.15, 0.1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Light;
            half _BumpScale;
            half _Halo;
            half _Smoothness;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
        };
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

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = input.position.xyz;
                output.position = TransformWorldToHClip(output.world);
                output.normal = input.normal;
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            // Where the picture runs on the surface follows from the neighboring pixels, so the mesh needs no tangents.
            float3 Bumped(Varyings input)
            {
                float3 normal = normalize(input.normal);
                float3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3 acrossX = ddx(input.world), acrossY = ddy(input.world);
                float2 uvX = ddx(input.uv), uvY = ddy(input.uv);
                float3 sideY = cross(acrossY, normal), sideX = cross(normal, acrossX);
                float3 tangent = sideY * uvX.x + sideX * uvY.x;
                float3 upward = sideY * uvX.y + sideX * uvY.y;
                float longest = max(max(dot(tangent, tangent), dot(upward, upward)), 1e-20);
                return normalize((tangent * bump.x + upward * bump.y) * rsqrt(longest) + normal * bump.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 stone = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);

                InputData place = (InputData)0;
                place.positionWS = input.world;
                place.positionCS = input.position;
                place.normalWS = Bumped(input);
                place.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.world);
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                place.shadowCoord = TransformWorldToShadowCoord(input.world);
                #endif
                place.bakedGI = SampleSH(place.normalWS);
                place.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.position);
                place.shadowMask = half4(1, 1, 1, 1);
                place.preExposureMultiplier = 1;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = stone.rgb * (input.color.g * 1.275h);
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);
                // The blurred cracks are the glow on the stone beside them.
                half glow = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, input.uv, 3.5).a;
                surface.emission = _Light.rgb * ((stone.a + glow * _Halo) * input.color.r);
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
                    TransformWorldToHClip(ApplyShadowBias(input.position.xyz, input.normal, _LightDirection)));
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
                return TransformWorldToHClip(input.position.xyz);
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
