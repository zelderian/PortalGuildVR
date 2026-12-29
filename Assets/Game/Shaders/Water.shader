// Sea and lakes: moving ripples, reflection of the sky, sun glitter, foam near the shore (vertex red).
Shader "Guild/Water"
{
    Properties
    {
        _Shallow("Shallow", Color) = (0.2, 0.55, 0.55, 0.62)
        _Deep("Deep", Color) = (0.04, 0.2, 0.32, 0.94)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 shore : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(input.position.xyz);
                o.world.y += sin(_Time.y * 0.9 + o.world.x * 0.15) * 0.05;
                o.positionCS = TransformWorldToHClip(o.world);
                o.shore = half3(input.color.r, ComputeFogFactor(o.positionCS.z), input.color.g);
                return o;
            }

            float2 Ripple(float2 p, float2 way, float size, float speed)
            {
                float phase = dot(p, way) * size + _Time.y * speed;
                return way * cos(phase + sin(dot(p, way.yx) * size * 0.7));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.world.xz;
                float2 slope = Ripple(p, float2(0.8, 0.6), 1.1, 1.3) + Ripple(p, float2(-0.5, 0.86), 1.9, 1.7) + 0.7 * Ripple(p, float2(0.3, -0.95), 3.7, 2.3) + 0.5 * Ripple(p, float2(-0.95, -0.3), 6.1, 3.1);
                half3 normal = normalize(half3(slope.x * 0.07, 1, slope.y * 0.07));
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);
                half fresnel = 0.06 + 0.8 * pow(1 - saturate(dot(normal, view)), 4);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.world));
                half4 body = lerp(lerp(_Deep, _Shallow, input.shore.x), half4(0.07, 0.1, 0.045, 0.86), input.shore.z); // green is the swamp
                half3 color = body.rgb * (unity_AmbientSky.rgb + sun.color * 0.7);
                color = lerp(color, lerp(unity_FogColor.rgb, unity_AmbientSky.rgb, 0.45) * 1.1, fresnel);
                color += sun.color * sun.shadowAttenuation * pow(saturate(dot(normal, normalize(sun.direction + view))), 220) * 1.6;
                half foam = (1 - input.shore.z) * smoothstep(0.72, 0.95, input.shore.x + 0.12 * sin(_Time.y * 1.1 + slope.x * 1.5));
                color = lerp(color, (unity_AmbientSky.rgb + sun.color) * 0.75, foam * 0.6);
                return half4(MixFog(color, input.shore.y), saturate(body.a + fresnel * 0.3 + foam * 0.2));
            }
            ENDHLSL
        }
    }
}
