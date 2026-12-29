// World text that walls can hide, with a dark outline for any background.
Shader "Guild/Text"
{
    Properties
    {
        _MainTex("Font", 2D) = "white" {}
        _Color("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformObjectToHClip(input.position.xyz);
                o.uv = input.uv;
                o.color = input.color * _Color;
                return o;
            }

            half Glyph(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a; }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 e = _MainTex_TexelSize.xy * 1.6;
                half letter = Glyph(input.uv);
                half around = max(max(Glyph(input.uv + float2(e.x, 0)), Glyph(input.uv - float2(e.x, 0))),
                    max(Glyph(input.uv + float2(0, e.y)), Glyph(input.uv - float2(0, e.y))));
                half alpha = max(letter, around * 0.85);
                return half4(input.color.rgb * letter, alpha * input.color.a);
            }
            ENDHLSL
        }
    }
}
