// Opaque decorative scenery uses the same directional and moonlight response as trees.
shader_type spatial;
render_mode cull_disabled, ambient_light_disabled, shadows_disabled;

#include "res://VISUALS/RENDERING/NaturalSurfaceLighting.gdshaderinc"

global uniform float battlefield_ambient_fill;

void fragment() {
    ALBEDO = COLOR.rgb;
    EMISSION = battlefield_ambient(ALBEDO, battlefield_ambient_fill, MATTE_AMBIENT_GAIN);
}

void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    DIFFUSE_LIGHT += battlefield_diffuse(ALBEDO, LIGHT_COLOR, facing, ATTENUATION, MATTE_DIFFUSE_GAIN);
    DIFFUSE_LIGHT += natural_surface_moonlight(ALBEDO, LIGHT_COLOR, facing, ATTENUATION);
}
