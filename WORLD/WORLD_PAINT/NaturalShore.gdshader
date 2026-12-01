// Terrain-following natural shoreline, using the same baked exposure as ground overlays.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

uniform sampler2D ground_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform float shore_width = 3.0;
uniform float shore_blend = 0.65;
uniform vec4 dry_sand : source_color = vec4(0.68, 0.59, 0.43, 1.0);
uniform vec4 wet_sand : source_color = vec4(0.43, 0.38, 0.28, 1.0);
global uniform vec3 battlefield_surface_light;
varying vec2 world_xz;

void vertex() {
    world_xz = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
    float grit = texture(ground_detail, world_xz * 0.18).r;
    float wet = 1.0 - smoothstep(0.0, min(shore_width, 1.2), UV.x);
    float fade_start = min(shore_width * (1.0 - 0.85 * shore_blend), shore_width - 0.001);
    float distance_to_water = UV.x + (grit - 0.5) * 0.20 * shore_blend;
    ALBEDO = mix(dry_sand.rgb, wet_sand.rgb, wet) *
        mix(0.87, 1.12, grit) * battlefield_surface_light;
    ALPHA = (1.0 - smoothstep(fade_start, shore_width, distance_to_water)) *
        (1.0 - step(shore_width, UV.x));
}
