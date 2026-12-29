// Land. Vertex colour: r dirt, g rock, b sand, a snow, the rest is grass tinted by the second set of coordinates.
Shader "Guild/Ground"
{
    Properties
    {
        [NoScaleOffset] _Grass("Grass", 2D) = "white" {}
        [NoScaleOffset] _Moss("Moss", 2D) = "white" {}
        [NoScaleOffset] _Dirt("Dirt", 2D) = "white" {}
        [NoScaleOffset] _Rock("Rock", 2D) = "white" {}
        [NoScaleOffset] _Sand("Sand", 2D) = "white" {}
        _Scale("Tiles per metre", Float) = 0.22
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Scale;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "GuildLight.hlsl"
            TEXTURE2D(_Grass); SAMPLER(sampler_Grass);
            TEXTURE2D(_Moss); TEXTURE2D(_Dirt); TEXTURE2D(_Rock); TEXTURE2D(_Sand);

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                half3 tint : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 color : COLOR;
                half4 tint : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.position.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normal = TransformObjectToWorldNormal(input.normal);
                o.color = input.color;
                o.tint = half4(input.tint, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            #define TAKE(map, at) SAMPLE_TEXTURE2D(map, sampler_Grass, at).rgb

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal = normalize(input.normal);
                float2 at = input.positionWS.xz * _Scale;
                half3 grass = TAKE(_Grass, at), moss = TAKE(_Moss, at * 0.63);
                half patch = saturate(TAKE(_Moss, at * 0.041).g * 3 - 0.9); // large spots hide the tiles
                half dark = dot(grass, half3(0.3, 0.6, 0.1));
                half3 color = lerp(grass, moss, 0.3 + 0.5 * patch);
                color = lerp(dot(color, half3(0.3, 0.6, 0.1)).xxx, color, 0.45) * input.tint.rgb * 3.1;
                // The lighter spots of a layer win first, so borders look torn and not blurred.
                half4 w = saturate((input.color - 0.5 + (dark - 0.25) * 0.8) * 3 + 0.5) * step(0.02, input.color);
                color = lerp(color, TAKE(_Dirt, at) * 1.5, w.r);
                color = lerp(color, TAKE(_Sand, at * 0.8) * half3(0.95, 0.9, 0.8), w.b);
                half3 blend = abs(normal);
                half3 rock = TAKE(_Rock, input.positionWS.zy * _Scale * 0.6) * blend.x + TAKE(_Rock, input.positionWS.xy * _Scale * 0.6) * blend.z + TAKE(_Rock, at * 0.6) * blend.y;
                color = lerp(color, rock * half3(0.85, 0.88, 0.95), w.g);
                color = lerp(color, half3(0.86, 0.9, 0.97) * (0.9 + 0.25 * dark), w.a);
                color *= GuildLight(input.positionWS, input.positionCS, normal, 0.1, 0);
                return half4(MixFog(color, input.tint.a), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 world = TransformObjectToWorld(input.position.xyz);
                float4 clip = TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(input.normal), _LightDirection));
                return ApplyShadowClamping(clip);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformObjectToHClip(input.position.xyz);
                return o;
            }

            half Frag(Varyings input) : SV_Target { return input.position.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformObjectToHClip(input.position.xyz);
                o.normal = TransformObjectToWorldNormal(input.normal);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target { return half4(normalize(input.normal), 0); }
            ENDHLSL
        }
    }
}
