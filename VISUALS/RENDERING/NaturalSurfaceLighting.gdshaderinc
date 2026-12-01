// Matte response with explicit legacy and albedo-aware moonlight paths.
#include "res://VISUALS/RENDERING/BattlefieldSurfaceLighting.gdshaderinc"
#include "res://VISUALS/RENDERING/MoonlightTint.gdshaderinc"

uniform float natural_moonlight_gain = -1.0;
const float MATTE_DIFFUSE_GAIN = 0.72;
const float MATTE_AMBIENT_GAIN = 0.58;

vec3 natural_surface_moonlight(vec3 albedo, vec3 light_color, float facing, float attenuation) {
    if (natural_moonlight_gain < 0.0) {
        return moonlight_tint(albedo, light_color, facing, attenuation);
    }
    // The battlefield directional light already supplies the cool tint.
    return albedo * light_color * (natural_moonlight_gain / PI) *
        facing * facing * attenuation * battlefield_darkness;
}
