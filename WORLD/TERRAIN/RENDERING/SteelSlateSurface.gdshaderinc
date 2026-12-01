#include "res://VISUALS/RENDERING/BattlefieldSurfaceLighting.gdshaderinc"

uniform sampler2D stone_noise : repeat_enable, filter_linear_mipmap;
uniform sampler2D stone_normal : repeat_enable, filter_linear_mipmap;
uniform vec4 slate_color : source_color = vec4(0.31, 0.34, 0.39, 1.0);
uniform float patch_scale : hint_range(0.005, 0.50) = 0.035;
uniform float grain_scale : hint_range(0.02, 2.0) = 0.21;
uniform float relief : hint_range(0.0, 1.0) = 0.23;
uniform float sheen : hint_range(0.0, 1.0) = 0.25;
uniform vec2 panel_size = vec2(3.8, 2.9);
uniform bool industrial_panels = false;
uniform float seam_strength : hint_range(0.0, 0.5) = 0.13;

uniform bool show_map_boundary = true;
uniform float map_half_width = 2500.0;
uniform float editor_grid_size = 0.0;
instance uniform bool terrain_replaces_ground = false;

varying vec2 ground_xz;
varying float ground_height;

void vertex() {
    if (terrain_replaces_ground) VERTEX = vec3(0.0);
    vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    ground_height = world.y;
    ground_xz = world.xz;
}

float grid_lines(vec2 position, vec2 pixel_width, float spacing) {
    vec2 distance_to_line = abs(fract(position / spacing + 0.5) - 0.5) * spacing;
    vec2 coverage = 1.0 - smoothstep(pixel_width * 0.3, pixel_width * 1.2, distance_to_line);
    vec2 fade = 1.0 - smoothstep(spacing * 0.15, spacing * 0.4, pixel_width);
    return max(coverage.x * fade.x, coverage.y * fade.y);
}

global uniform vec3 battlefield_surface_light;
global uniform float battlefield_darkness;
global uniform vec3 battlefield_light_direction;

void fragment() {
    float stone = texture(stone_noise, ground_xz * patch_scale).r;
    vec3 grain = texture(stone_normal, ground_xz * grain_scale).rgb * 2.0 - 1.0;
    vec3 normal_world = normalize(vec3(grain.x * relief, max(grain.z, 0.2), grain.y * relief));

    // Offset alternating rows and interrupt the joints with the stone pattern.
    vec2 slabs = ground_xz / panel_size + vec2(stone - 0.5) * (industrial_panels ? 0.025 : 0.16);
    slabs.x += mod(floor(slabs.y), 2.0) * 0.5;
    vec2 edge = 0.5 - abs(fract(slabs) - 0.5);
    float seam = 1.0 - smoothstep(0.008, 0.026 + fwidth(ground_xz.x) * 0.18, min(edge.x, edge.y));
    float seam_fade = 1.0 - smoothstep(0.08, 0.45, length(fwidth(ground_xz)));
    seam *= industrial_panels ? 1.0 - smoothstep(0.4, 1.4, length(fwidth(ground_xz))) :
        seam_fade * smoothstep(0.31, 0.65, stone);

    // The world-space sun basis Z points from the surface toward the light.
    vec3 key = normalize(battlefield_light_direction);
    float diffuse = dot(normal_world, key) - key.y;
    float polished = smoothstep(0.43, 0.72, stone);
    float specular = battlefield_highlight_lobe(normal_world, key, INV_VIEW_MATRIX[2].xyz, mix(11.0, 25.0, polished));
    vec3 base = slate_color.rgb * (0.83 + stone * 0.30 + diffuse * 0.55 - seam * (industrial_panels ? 0.24 : seam_strength));
    vec3 ground = base + vec3(0.63, 0.77, 1.0) * specular * sheen * mix(0.10, 0.42, polished);
    // Cool directional sheen stays visible above the dark slate base.
    float moon_facing = dot(normal_world, key);
    vec3 moon_sheen = vec3(0.022, 0.043, 0.095) *
        smoothstep(0.28, 0.62, moon_facing) * mix(0.3, 1.0, polished);
    if (industrial_panels) {
        float ambient = texture(stone_noise, ground_xz * 0.011).r;
        ground *= mix(vec3(0.46, 0.54, 0.75), vec3(0.78, 0.83, 0.96),
            smoothstep(0.18, 0.82, ambient));
    }
    // World-position derivatives recover the terrain face normal separately from slate grain.
    vec3 world_position = vec3(ground_xz.x, ground_height, ground_xz.y);
    vec3 terrain_normal = cross(dFdx(world_position), dFdy(world_position));
    if (dot(terrain_normal, terrain_normal) > 0.0) {
        terrain_normal = normalize(terrain_normal);
        terrain_normal *= terrain_normal.y < 0.0 ? -1.0 : 1.0;
        moon_sheen *= mix(0.22, 1.45, smoothstep(0.16, 0.75, dot(terrain_normal, key)));
        float slope_light = dot(terrain_normal, key) - key.y;
        // Boost shallow grades enough to read through the slate pattern at battle zoom.
        ground *= 1.0 + clamp(slope_light * 2.2, -0.32, 0.18);
    }
    ground *= 1.0 + 0.24 * clamp(ground_height / 16.0, -1.0, 1.0);
    if (editor_grid_size > 0.0) {
        vec2 pixel_width = max(fwidth(ground_xz), vec2(0.0001));
        float minor = grid_lines(ground_xz, pixel_width, editor_grid_size);
        float major = grid_lines(ground_xz, pixel_width, editor_grid_size * 8.0);
        ground = mix(ground, vec3(0.085, 0.10, 0.13), max(minor * 0.46, major * 0.78));
    }
    ALBEDO = ground;
    if (show_map_boundary) {
        float distance_to_edge = map_half_width - max(abs(ground_xz.x), abs(ground_xz.y));
        float transition = max(fwidth(distance_to_edge), 0.05);
        float inside = smoothstep(-transition, transition, distance_to_edge);
        vec3 edge = vec3(0.64, 0.72, 0.81);
        vec3 exterior = vec3(0.065, 0.075, 0.095);
        ALBEDO = mix(exterior, mix(edge, ground, smoothstep(2.0, 2.0 + transition, distance_to_edge)), inside);
    }
#ifdef SLATE_UNSHADED
    float battlefield_edge = map_half_width - max(abs(ground_xz.x), abs(ground_xz.y));
    ALBEDO = ALBEDO * battlefield_surface_light + moon_sheen * battlefield_darkness *
        (show_map_boundary ? smoothstep(0.0, 2.0, battlefield_edge) : 1.0);
#endif
#ifdef RECEIVE_BATTLEFIELD_SHADOWS
    EMISSION = ALBEDO * 0.48 * battlefield_surface_light;
#endif
}
