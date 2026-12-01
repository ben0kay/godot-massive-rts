// Blend per-instance opacity so troops under a canopy stay visible.
shader_type spatial;
render_mode depth_prepass_alpha, ambient_light_disabled, shadows_disabled;

uniform vec4 tree_color : source_color;
uniform bool foliage = false;
uniform bool snowy = false;
uniform bool bare_snow = false;
uniform bool oak = false;
uniform bool wood = false;
varying float opacity;

void vertex() {
    opacity = COLOR.a;
    if (foliage && INSTANCE_CUSTOM.b > 0.0) {
        vec2 world_push = INSTANCE_CUSTOM.rg * 2.0 - 1.0;
        // Crowns have individual yaw; keep heavy-unit sway pointing along world travel.
        vec2 push = vec2(dot(world_push, normalize(MODEL_MATRIX[0].xz)),
                         dot(world_push, normalize(MODEL_MATRIX[2].xz)));
        float tip = smoothstep(-0.4, 0.75, VERTEX.y);
        float sway = 0.60 + 0.40 * sin(TIME * 13.0 + MODEL_MATRIX[3].x);
        VERTEX.xz += push * tip * sway * INSTANCE_CUSTOM.b * 0.20;
    }
}

#include "res://VISUALS/RENDERING/NaturalSurfaceLighting.gdshaderinc"

global uniform float battlefield_ambient_fill;

void fragment() {
    ALBEDO = tree_color.rgb * (wood ? vec3(1.0) : COLOR.rgb);
    if (foliage && snowy) {
        // Each whorl has its own snow cap, with green lower branches exposed.
        float edge = 0.32 + 0.09 * sin(UV.y * 18.8496) + 0.05 * sin(UV.y * 43.9823);
        float cap = smoothstep(edge - 0.035, edge + 0.035, UV.x);
        float shade = dot(COLOR.rgb, vec3(0.3333));
        vec3 pine = ALBEDO * vec3(0.72, 0.86, 0.93);
        vec3 snow = vec3(0.83, 0.90, 0.95) * mix(0.78, 1.0, shade);
        ALBEDO = mix(pine, snow, cap);
    }
    if (bare_snow) ALBEDO = mix(ALBEDO, vec3(0.83, 0.90, 0.95), smoothstep(0.42, 0.75, UV.x));
    EMISSION = battlefield_ambient(ALBEDO, battlefield_ambient_fill, MATTE_AMBIENT_GAIN);
    ALPHA = opacity;
}

void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    vec3 sun_color = foliage && !snowy && !oak && natural_moonlight_gain < 0.0 ? ALBEDO * vec3(1.15, 1.85, 1.02) : ALBEDO;
    DIFFUSE_LIGHT += battlefield_diffuse(sun_color, LIGHT_COLOR, facing, ATTENUATION, MATTE_DIFFUSE_GAIN);
    DIFFUSE_LIGHT += natural_surface_moonlight(ALBEDO, LIGHT_COLOR, facing, ATTENUATION);
}
