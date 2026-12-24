// Scenery that slides past a train. Every piece goes round by itself: it leaves at one end, far behind the wagons, and comes
// back at the other. The picture holds its colors and its moonlight.
Shader "Threnos/PassingScenery"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Baked color", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Speed ("Speed: 1 is as built, 0 stands still", Range(0, 2)) = 1
        _HazeColor ("Haze", Color) = (0.1, 0.15, 0.25, 1)
        _HazeLength ("Meters until the haze takes about two thirds. Near things stay clear", Float) = 88
        _MistTop ("Slope where the valley mist begins", Float) = 0.05
        _MistFull ("Slope where only mist is left", Float) = -0.07
        _EyeHeight ("Height the far pieces are drawn nearer from", Float) = 1.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _HazeColor;
            half _Speed;
            float _HazeLength;
            float _MistTop;
            float _MistFull;
            float _EyeHeight;
        CBUFFER_END

        struct Attributes
        {
            float4 position : POSITION;
            float2 uv : TEXCOORD0;
            float2 move : TEXCOORD1; // where the piece's middle is along the track, and its speed in meters a second
            float2 loop : TEXCOORD2; // the length after which it comes back, and the farthest it may be drawn
        };

        struct Varyings
        {
            float4 position : SV_POSITION;
            float2 uv : TEXCOORD0;
            half haze : TEXCOORD1;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            float3 world = TransformObjectToWorld(input.position.xyz);

            // The train drives toward +X, so the world goes the other way.
            float lap = input.loop.x;
            float turns = frac((input.move.x - _Time.y * _Speed * input.move.y) / lap + 0.5);
            float middle = (turns - 0.5) * lap;
            world.x += middle - input.move.x;

            // At the ends a piece sinks away, so nothing tall appears or vanishes at once.
            float end = smoothstep(0.38, 0.49, abs(turns - 0.5));
            world.y = lerp(world.y, min(world.y, -8), end);

            float3 eye = float3(0, _EyeHeight, 0);
            float3 ray = world - eye;
            float far = length(ray);
            half mist = (half)smoothstep(_MistTop, _MistFull, ray.y / far);
            output.haze = saturate(1 - (1 - mist) * (half)exp(-far * far / (_HazeLength * _HazeLength)));

            // From the deck a far piece looks the same when it is drawn smaller and nearer, and the camera reaches it.
            world = eye + ray * min(1, input.loop.y / far);
            output.position = TransformWorldToHClip(world);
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
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                return half4(lerp(color, _HazeColor.rgb, input.haze) * _BaseColor.rgb, 1);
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
