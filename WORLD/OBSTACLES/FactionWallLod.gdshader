// Distant painted walls. The full industrial shader remains shared with basin trim.
shader_type spatial;
render_mode cull_disabled, ambient_light_disabled, shadows_disabled;

#include "res://WORLD/BUILDINGS/RENDERING/TowerSatinHighlight.gdshaderinc"

uniform vec4 faction_tint : source_color = vec4(0.4, 0.6, 1.0, 1.0);
uniform int quality = 1;
global uniform float battlefield_ambient_fill;
varying vec3 world_point;
varying vec3 world_normal;
varying float profile_height;

void vertex() {
    profile_height = VERTEX.y + 0.5;
    if (quality == 3) {
        // A thin strip at the existing visible wall top stays readable across slopes.
        VERTEX.y = 0.47 + VERTEX.y * 0.04;
    } else if (quality == 1) {
        float recess = smoothstep(0.12, 0.32, profile_height) * (1.0 - smoothstep(0.68, 0.88, profile_height));
        vec2 dimensions = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[2].xyz));
        VERTEX.xz *= 1.0 - recess * 0.28 / max(dimensions, vec2(0.1));
    }
    world_point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_normal = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
    vec3 n = normalize(world_normal);
    bool top = n.y > 0.5;
    vec3 armor = vec3(0.12, 0.15, 0.19);
    ALBEDO = mix(armor, faction_tint.rgb, top ? 0.61 : 0.23);
    EMISSION = ALBEDO * (0.55 * battlefield_ambient_fill);
    if (quality == 3) {
        ALBEDO = vec3(0.0);
        EMISSION = mix(armor, faction_tint.rgb, 0.85);
    } else if (quality == 1) {
        float run = abs(n.x) > 0.5 ? world_point.z : world_point.x;
        float panel = abs(fract(run * 0.5) - 0.5);
        float seam = smoothstep(0.45, 0.49, panel);
        float band = smoothstep(0.56, 0.61, profile_height) * (1.0 - smoothstep(0.69, 0.74, profile_height));
        float lamp = band * (1.0 - smoothstep(0.14, 0.18, panel));
        ALBEDO = mix(armor, faction_tint.rgb, top ? 0.47 : 0.20 + 0.20 * band) * (1.0 - 0.48 * seam);
        EMISSION = ALBEDO * (0.55 * battlefield_ambient_fill) + faction_tint.rgb * lamp * 0.70;
    }
}

void light() {
    if (quality == 3) return;
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    DIFFUSE_LIGHT += battlefield_diffuse(ALBEDO, LIGHT_COLOR, facing, ATTENUATION, STRUCTURE_DIFFUSE_GAIN);
    if (quality == 1) {
        SPECULAR_LIGHT += tower_satin_highlight(ALBEDO, NORMAL, LIGHT, VIEW, LIGHT_COLOR, facing, ATTENUATION);
    }
}
