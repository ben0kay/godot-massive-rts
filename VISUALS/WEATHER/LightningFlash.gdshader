// Transient additive lightning illumination from opaque scene depth.
shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, shadows_disabled, cull_disabled, depth_draw_never, depth_test_disabled;
uniform sampler2D scene_depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D scene_color : hint_screen_texture, repeat_disable, filter_nearest;
uniform vec2 strike_xz = vec2(0.0);
uniform float strike_radius = 65.0;
uniform float local_strength = 0.0;
uniform float ambient_strength = 0.0;

void vertex() {
    POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

void fragment() {
    float depth = texture(scene_depth, SCREEN_UV).r;
    float local_light = 0.0;
    if (depth > 0.000001 && local_strength > 0.0) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
        vec3 ndc = vec3(SCREEN_UV, depth) * 2.0 - 1.0;
#else
        vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth);
#endif
        vec4 view_point = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
        vec3 world = (INV_VIEW_MATRIX * vec4(view_point.xyz / view_point.w, 1.0)).xyz;
        float falloff = 1.0 - smoothstep(0.0, strike_radius, distance(world.xz, strike_xz));
        local_light = falloff * falloff * local_strength;
    }
    float strength = local_light + ambient_strength;
    if (strength <= 0.0001) discard;
    // Preserve opaque surface detail instead of compositing a white veil.
    vec3 base_color = texture(scene_color, SCREEN_UV).rgb;
    ALBEDO = vec3(0.76, 0.87, 1.0) * (base_color * 0.85 + vec3(0.10)) * strength;
    ALPHA = 1.0;
}
