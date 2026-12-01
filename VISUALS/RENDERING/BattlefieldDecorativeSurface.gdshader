// Opaque decorative scenery uses the same directional and moonlight response as trees.
shader_type spatial;
render_mode cull_disabled, ambient_light_disabled, shadows_disabled;

#include "res://VISUALS/RENDERING/SceneryLighting.gdshaderinc"

global uniform float battlefield_ambient_fill;

void fragment() {
    ALBEDO = COLOR.rgb;
    EMISSION = battlefield_ambient(ALBEDO, battlefield_ambient_fill, 0.58);
}
