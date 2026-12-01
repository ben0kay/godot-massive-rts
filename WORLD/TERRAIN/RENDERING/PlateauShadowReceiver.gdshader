// Receives Benchmark shadows while retaining the plateau's vertex colors.
shader_type spatial;

#include "res://VISUALS/RENDERING/BattlefieldSurfaceLighting.gdshaderinc"

global uniform vec3 battlefield_surface_light;

void fragment() {
    ALBEDO = COLOR.rgb;
    EMISSION = ALBEDO * 0.48 * battlefield_surface_light;
}

void light() {
    DIFFUSE_LIGHT += battlefield_diffuse(ALBEDO, LIGHT_COLOR, 1.0, ATTENUATION, 0.52);
}
