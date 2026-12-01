// Affordable armor shading for small structure silhouettes.
shader_type spatial;
render_mode ambient_light_disabled;

#include "res://WORLD/BUILDINGS/RENDERING/TowerSatinHighlight.gdshaderinc"

uniform bool reduced = false;
global uniform float battlefield_ambient_fill;
varying vec3 armor_mask;
varying flat vec3 faction_tint;

void vertex() {
    armor_mask = COLOR.rgb;
    faction_tint = INSTANCE_CUSTOM.rgb;
}

void fragment() {
    vec3 steel = vec3(0.12, 0.15, 0.19) * armor_mask.r;
    vec3 paint = faction_tint * armor_mask.g;
    ALBEDO = steel + paint;
    EMISSION = ALBEDO * (0.50 * battlefield_ambient_fill);
    if (reduced) {
        EMISSION += mix(faction_tint, vec3(1.0), 0.32) * armor_mask.b;
    }
}

void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * (0.72 / PI) * facing * ATTENUATION;
    if (reduced) {
        SPECULAR_LIGHT += tower_satin_highlight(ALBEDO, NORMAL, LIGHT, VIEW, LIGHT_COLOR, facing, ATTENUATION);
    }
}
