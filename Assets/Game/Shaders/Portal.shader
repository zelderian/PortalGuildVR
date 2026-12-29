// Turning spiral on a quad.
Shader "Guild/Portal"
{
    Properties
    {
        _BaseColor("Edge", Color) = (0.45, 0.15, 0.95, 1)
        _Core("Middle", Color) = (0.85, 0.75, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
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
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Core;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformObjectToHClip(input.position.xyz);
                o.uv = input.uv * 2 - 1;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float r = length(input.uv);
                float angle = atan2(input.uv.y, input.uv.x);
                float t = _Time.y;
                float arms = sin(angle * 3 + r * 9 - t * 2.5) * 0.5 + 0.5;
                float fine = sin(angle * 7 - r * 16 + t * 3.7) * 0.5 + 0.5;
                float glow = saturate(1 - r) * 0.9 + arms * 0.35 + fine * 0.15;
                float edge = r + sin(angle * 5 + t * 2) * 0.03;
                half alpha = smoothstep(1.0, 0.86, edge);
                half3 color = lerp(_BaseColor.rgb * 0.35, _BaseColor.rgb, saturate(glow * 1.4));
                color = lerp(color, _Core.rgb, saturate(glow * glow - 0.35));
                color += _BaseColor.rgb * smoothstep(0.75, 0.93, edge) * 0.9;
                return half4(color, alpha * 0.96);
            }
            ENDHLSL
        }
    }
}
