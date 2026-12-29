// Twilight sky. The horizon takes the fog colour, so the far edge of the world is invisible.
Shader "Guild/Sky"
{
    Properties
    {
        _Top("Top", Color) = (0.05, 0.06, 0.16, 1)
        _Middle("Middle", Color) = (0.28, 0.2, 0.38, 1)
        _Moon("Moon", Color) = (0.95, 0.92, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Middle, _Moon;
            CBUFFER_END

            float _GuildDay; // 0 dusk and night, 1 day; set by Atmosphere

            struct Attributes
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformObjectToHClip(input.position.xyz);
                o.direction = input.position.xyz;
                return o;
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                #define H(q) frac(sin(dot(q, float2(127.1, 311.7))) * 43758.5453)
                return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y);
            }

            float Clouds(float2 p)
            {
                float sum = 0, size = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    sum += Noise(p) * size;
                    p = p * 2.1 + 17;
                    size *= 0.5;
                }
                return sum;
            }

            float Hash(float3 p) { return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453); }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                half3 middle = lerp(_Middle.rgb, half3(0.42, 0.66, 0.9), _GuildDay), top = lerp(_Top.rgb, half3(0.12, 0.36, 0.74), _GuildDay);
                half3 color = lerp(middle, top, saturate(d.y * 1.6));
                color = lerp(unity_FogColor.rgb, color, smoothstep(0.02, 0.35, d.y));

                // One star at most in a cell of the direction grid.
                float3 cell = floor(d * 60);
                float star = Hash(cell);
                float3 inside = frac(d * 60) - 0.5;
                float twinkle = 0.7 + 0.3 * sin(_Time.y * 2 + star * 300);
                color += step(0.992, star) * smoothstep(0.35, 0.0, length(inside)) * twinkle * saturate(d.y * 3 - 0.3) * (1 - _GuildDay);

                float moon = dot(d, normalize(float3(-0.45, 0.5, 0.75)));
                color = lerp(color, _Moon.rgb, smoothstep(0.9965, 0.9975, moon) * (1 - 0.8 * _GuildDay));
                color += _Moon.rgb * pow(saturate(moon), 60) * 0.22 * (1 - _GuildDay);

                // The sun shines where the light comes from.
                float sun = dot(d, _MainLightPosition.xyz);
                color += half3(1, 0.9, 0.7) * (smoothstep(0.9975, 0.9985, sun) + pow(saturate(sun), 40) * 0.25) * _GuildDay;

                if (d.y > 0.03)
                {
                    float2 p = d.xz / (d.y + 0.12) * 1.3 + _Time.y * 0.006;
                    float thick = Clouds(p), above = Clouds(p + _MainLightPosition.xz * 0.12);
                    half cover = smoothstep(0.48, 0.72, thick) * smoothstep(0.03, 0.22, d.y);
                    half lit = saturate(0.75 + (thick - above) * 2.5);
                    half3 cloud = lerp(unity_FogColor.rgb * 1.05, _MainLightColor.rgb * 0.8 + unity_AmbientSky.rgb * 0.5, lit * (0.25 + 0.75 * _GuildDay));
                    color = lerp(color, cloud, cover * 0.85);
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
