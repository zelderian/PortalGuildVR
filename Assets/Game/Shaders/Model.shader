// Textured models from the asset packs. Optional: cut-out leaves, wind, normal map, glowing parts.
Shader "Guild/Model"
{
    Properties
    {
        _BaseMap("Texture", 2D) = "white" {}
        _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _Tint("Tint, changed by the game", Color) = (1, 1, 1, 1)
        _Metal("Colour for bronze parts painted by vertices (alpha is strength)", Color) = (1, 1, 1, 0)
        _Root("Tint near the ground (alpha is strength)", Color) = (1, 1, 1, 0)
        _Flash("Flash (alpha is strength)", Color) = (0, 0, 0, 0)
        [NoScaleOffset] _BumpMap("Normal map", 2D) = "bump" {}
        _Bump("Normal strength", Float) = 1
        [NoScaleOffset] _GlowMap("Glow map", 2D) = "black" {}
        [HDR] _Glow("Glow", Color) = (0, 0, 0, 1)
        _Cutoff("Cutoff", Range(0, 1)) = 0.4
        _Gloss("Gloss", Range(0, 1)) = 0
        _Wrap("Soft light", Range(0, 1)) = 0.15
        _Wind("Wind", Float) = 1
        [Toggle(_CUTOUT)] _UseCutout("Cut out by alpha", Float) = 0
        [Toggle(_WIND)] _UseWind("Sways", Float) = 0
        [Toggle(_NORMALMAP)] _UseNormal("Has a normal map", Float) = 0
        [Toggle(_VERTEXCOLOR)] _UseColor("Painted by vertex colours", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _Tint, _Flash, _Glow, _Root, _Metal;
            half _Cutoff, _Gloss, _Wrap, _Wind, _Bump;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_GlowMap); SAMPLER(sampler_GlowMap);

        float3 Sway(float3 world, float3 local)
        {
            #if defined(_WIND)
            // Roots stand still, the higher the stronger. Neighbours move a little later.
            float height = saturate(local.y * 0.5) * _Wind;
            float t = _Time.y * 1.6 + world.x * 0.35 + world.z * 0.27;
            world.x += (sin(t) + 0.4 * sin(t * 2.7 + world.y * 2)) * 0.06 * height;
            world.z += cos(t * 0.8) * 0.04 * height;
            #endif
            return world;
        }

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        void Clip(float2 uv)
        {
            #if defined(_CUTOUT)
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _CUTOUT
            #pragma shader_feature_local _WIND
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _VERTEXCOLOR
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "GuildLight.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float3 uv : TEXCOORD2; // z is the height for the root tint
                half fog : TEXCOORD3;
                #if defined(_NORMALMAP)
                half4 tangent : TEXCOORD4;
                #endif
                #if defined(_VERTEXCOLOR)
                half3 color : COLOR;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = Sway(TransformObjectToWorld(input.position.xyz), input.position.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normal = TransformObjectToWorldNormal(input.normal);
                o.uv = float3(TRANSFORM_TEX(input.uv, _BaseMap), saturate(input.position.y * 2.5));
                #if defined(_NORMALMAP)
                o.tangent = half4(TransformObjectToWorldDir(input.tangent.xyz), input.tangent.w * GetOddNegativeScale());
                #endif
                #if defined(_VERTEXCOLOR)
                o.color = input.color.rgb;
                #endif
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.xy);
                #if defined(_CUTOUT)
                clip(base.a - _Cutoff);
                #endif
                half3 normal = normalize(input.normal);
                #if defined(_NORMALMAP)
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv.xy), _Bump);
                half3 side = cross(normal, input.tangent.xyz) * input.tangent.w;
                normal = normalize(input.tangent.xyz * bump.x + side * bump.y + normal * bump.z);
                #elif defined(_CUTOUT) || defined(_WIND)
                // leaves and grass keep their soft round normals on both sides
                #else
                normal = front ? normal : -normal;
                #endif
                half3 color = base.rgb * _BaseColor.rgb * _Tint.rgb * lerp(1, lerp(_Root.rgb, 1, input.uv.z), _Root.a);
                #if defined(_VERTEXCOLOR)
                // Bronze of the pack becomes stone, iron or steel: bright orange vertices take another colour.
                half3 tone = input.color;
                half bronze = saturate((tone.r - tone.b - 0.35) * 6) * saturate((tone.r - 0.5) * 6) * _Metal.a;
                tone = lerp(tone, _Metal.rgb * max(tone.r, max(tone.g, tone.b)), bronze);
                color *= tone;
                #endif
                color *= GuildLight(input.positionWS, input.positionCS, normal, _Wrap, _Gloss);
                color += SAMPLE_TEXTURE2D(_GlowMap, sampler_GlowMap, input.uv.xy).rgb * _Glow.rgb;
                color = lerp(color, _Flash.rgb, _Flash.a);
                return half4(MixFog(color, input.fog), 1);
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
            #pragma shader_feature_local _CUTOUT
            #pragma shader_feature_local_vertex _WIND
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 world = Sway(TransformObjectToWorld(input.position.xyz), input.position.xyz);
                o.position = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(input.normal), _LightDirection)));
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target { Clip(input.uv); return 0; }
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
            #pragma shader_feature_local _CUTOUT
            #pragma shader_feature_local_vertex _WIND
            #pragma multi_compile_instancing

            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformWorldToHClip(Sway(TransformObjectToWorld(input.position.xyz), input.position.xyz));
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half Frag(Varyings input) : SV_Target { Clip(input.uv); return input.position.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _CUTOUT
            #pragma shader_feature_local_vertex _WIND
            #pragma multi_compile_instancing

            struct Varyings { float4 position : SV_POSITION; half3 normal : TEXCOORD0; float2 uv : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformWorldToHClip(Sway(TransformObjectToWorld(input.position.xyz), input.position.xyz));
                o.normal = TransformObjectToWorldNormal(input.normal);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target { Clip(input.uv); return half4(normalize(input.normal), 0); }
            ENDHLSL
        }
    }
}
