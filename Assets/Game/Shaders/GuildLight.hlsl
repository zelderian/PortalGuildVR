// Light shared by all opaque shaders of the game: soft sun with shadows, sky and ground light, lamps, contact shadows on PC.
#ifndef GUILD_LIGHT
#define GUILD_LIGHT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

half3 GuildAmbient(half3 normal)
{
    half up = normal.y;
    return up > 0 ? lerp(unity_AmbientEquator.rgb, unity_AmbientSky.rgb, up) : lerp(unity_AmbientEquator.rgb, unity_AmbientGround.rgb, -up);
}

half3 GuildShade(Light light, half3 normal, half3 view, half wrap, half gloss)
{
    half lit = saturate((dot(normal, light.direction) + wrap) / (1 + wrap));
    half3 power = light.color * (light.distanceAttenuation * light.shadowAttenuation);
    half shine = gloss > 0 ? pow(saturate(dot(normal, normalize(light.direction + view))), 24) * gloss : 0;
    return power * (lit + shine);
}

/// wrap 0 is hard light, 0.5 suits leaves and grass
half3 GuildLight(float3 positionWS, float4 positionCS, half3 normal, half wrap, half gloss)
{
    half3 view = GetWorldSpaceNormalizeViewDir(positionWS);
    half3 ambient = GuildAmbient(normal);
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    sun.shadowAttenuation = lerp(sun.shadowAttenuation, 1, GetMainLightShadowFade(positionWS));
    float2 screen = GetNormalizedScreenSpaceUV(positionCS);
    #if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screen);
    ambient *= ao.indirectAmbientOcclusion;
    sun.color *= ao.directAmbientOcclusion;
    #endif
    half3 light = ambient + GuildShade(sun, normal, view, wrap, gloss);

    #if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0; // names expected by the clustered light loop
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = screen;
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        light += GuildShade(GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1)), normal, view, wrap, gloss);
    LIGHT_LOOP_END
    #endif
    return light;
}
#endif
