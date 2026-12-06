// Opaque world-projected sand with optional deterministic regional composition.
shader_type spatial;
render_mode unshaded;

#include "res://WORLD/TERRAIN/RENDERING/NaturalGroundFinish.gdshaderinc"

global uniform vec3 battlefield_surface_light;
global uniform vec3 battlefield_light_direction;

uniform sampler2D profile_tile : repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec4 profile_base : source_color = vec4(0.78, 0.64, 0.42, 1.0);
uniform vec4 profile_secondary : source_color = vec4(0.66, 0.51, 0.31, 1.0);
// Detail: grain UV scale, grain strength, ripple UV scale, ripple strength.
// Finish: regional colour variation, relief, anti-tiling, pebble density.
uniform vec4 profile_detail = vec4(0.42, 0.20, 0.086, 0.20);
uniform vec4 profile_finish = vec4(0.20, 0.13, 0.80, 0.0);
uniform bool layers_enabled = false;
uniform sampler2D layer_mask : repeat_disable, filter_linear_mipmap;
uniform sampler2D layer1_tile : repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec4 layer1_base : source_color;
uniform vec4 layer1_secondary : source_color;
uniform vec4 layer1_detail;
uniform vec4 layer1_finish;
uniform sampler2D layer2_tile : repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec4 layer2_base : source_color;
uniform vec4 layer2_secondary : source_color;
uniform vec4 layer2_detail;
uniform vec4 layer2_finish;

uniform float slope_strength : hint_range(0.0, 3.0) = 1.8;
uniform bool show_map_boundary = true;
uniform float map_half_width = 2500.0;
uniform float editor_grid_size = 0.0;
instance uniform bool terrain_replaces_ground = false;
varying vec3 ground_world;

void vertex() {
    if (terrain_replaces_ground) VERTEX = vec3(0.0);
    ground_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// Use precomputed screen gradients in the conditional projection and profile paths.
vec3 sand_plane(sampler2D tile, vec2 p, vec2 dx, vec2 dy, vec3 base, vec3 secondary,
        vec4 detail, vec4 finish, vec2 key) {
    float region = 0.5;
    if (finish.x > 0.0 || finish.z > 0.0) {
        region = textureGrad(tile, p * 0.009, dx * 0.009, dy * 0.009).b;
    }
    vec2 drift = (region - 0.5) * finish.z * vec2(3.1, -4.9);
    vec2 uv = p + drift;
    vec3 color = mix(base, secondary, clamp(0.28 + (region - 0.5) * finish.x, 0.0, 1.0));
    float footprint = max(length(dx), length(dy));
    float fine = 1.0 - smoothstep(0.035, 0.25, footprint);
    if (fine > 0.0 && (detail.y > 0.0 || finish.w > 0.0)) {
        vec4 grains = textureGrad(tile, uv * detail.x, dx * detail.x, dy * detail.x);
        color *= 1.0 + (grains.r - 0.5) * detail.y * fine;
        if (finish.w > 0.0) {
            float cutoff = mix(0.97, 0.34, finish.w);
            float stone = smoothstep(cutoff - 0.08, cutoff + 0.08, grains.a);
            color = mix(color, secondary * mix(0.78, 1.05, grains.a), stone * fine);
        }
    }
    if (detail.w > 0.0 && footprint < 0.75) {
        float crest = textureGrad(tile, uv * detail.z + vec2(0.17, 0.43), dx * detail.z, dy * detail.z).g - 0.5;
        float relief = finish.y * (0.35 + 0.65 * abs(key.y));
        color *= 1.0 + crest * (detail.w + relief) * (1.0 - smoothstep(0.22, 0.75, footprint));
    }
    return color;
}

vec3 sand_profile(sampler2D tile, vec3 p, vec3 dx, vec3 dy, vec3 weights,
        vec3 base, vec3 secondary, vec4 detail, vec4 finish, vec3 key) {
    vec3 color = vec3(0.0);
    if (weights.y > 0.0) {
        color += weights.y * sand_plane(tile, p.xz, dx.xz, dy.xz, base, secondary, detail, finish, key.xz);
    }
    if (weights.x > 0.0) {
        color += weights.x * sand_plane(tile, p.zy, dx.zy, dy.zy, base, secondary, detail, finish, key.zy);
    }
    if (weights.z > 0.0) {
        color += weights.z * sand_plane(tile, p.xy, dx.xy, dy.xy, base, secondary, detail, finish, key.xy);
    }
    return color;
}

void fragment() {
    vec3 dx = dFdx(ground_world);
    vec3 dy = dFdy(ground_world);
    vec3 face = natural_ground_face(dx, dy);
    // Flat and gently rolling ground use XZ only. Suppress grazing side projections.
    vec3 axes = max(abs(face) - vec3(0.48, 0.22, 0.48), vec3(0.0));
    axes *= axes;
    axes /= axes.x + axes.y + axes.z;

    vec2 layers = vec2(0.0);
    if (layers_enabled) {
        vec2 uv = ground_world.xz / max(map_half_width * 2.0, 0.001) + 0.5;
        layers = texture(layer_mask, clamp(uv, vec2(0.0), vec2(1.0))).rg;
    }
    // Crossfade complete finishes at their authored scales. A changing mask
    // never stretches or slides a grain/ripple pattern across the transition.
    vec3 weights = vec3((1.0 - layers.x) * (1.0 - layers.y), layers.x * (1.0 - layers.y), layers.y);
    vec3 key = battlefield_light_direction;
    vec3 ground = vec3(0.0);
    if (weights.x > 0.0) {
        ground += weights.x * sand_profile(profile_tile, ground_world, dx, dy, axes,
            profile_base.rgb, profile_secondary.rgb, profile_detail, profile_finish, key);
    }
    if (weights.y > 0.0) {
        ground += weights.y * sand_profile(layer1_tile, ground_world, dx, dy, axes,
            layer1_base.rgb, layer1_secondary.rgb, layer1_detail, layer1_finish, key);
    }
    if (weights.z > 0.0) {
        ground += weights.z * sand_profile(layer2_tile, ground_world, dx, dy, axes,
            layer2_base.rgb, layer2_secondary.rgb, layer2_detail, layer2_finish, key);
    }
    ALBEDO = natural_ground_finish(ground, face, ground_world.y, slope_strength, ground_world.xz,
        editor_grid_size, show_map_boundary, map_half_width) * battlefield_surface_light;
}
