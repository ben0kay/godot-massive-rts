// Opaque decorative scenery uses the same directional and moonlight response as trees.
shader_type spatial;
render_mode cull_disabled, ambient_light_disabled, shadows_disabled;

global uniform float battlefield_ambient_fill;

void fragment() {
    ALBEDO = COLOR.rgb;
    EMISSION = ALBEDO * 0.58 * battlefield_ambient_fill;
}

#include "res://VISUALS/RENDERING/MoonlightTint.gdshaderinc"

void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * (0.72 / PI) * facing * ATTENUATION;
    DIFFUSE_LIGHT += moonlight_tint(ALBEDO, LIGHT_COLOR, facing, ATTENUATION);
}
