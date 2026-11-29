// Soft faction-tinted cone drawn on the ground ahead of the Hexagon infantry.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
global uniform float battlefield_darkness;

void fragment() {
    float distance_along = 1.0 - UV.y;
    float half_width = mix(0.065, 0.49, distance_along);
    float across = abs(UV.x - 0.5) / half_width;
    float beam = (1.0 - smoothstep(0.10, 1.0, across)) *
        smoothstep(0.0, 0.065, distance_along) * (1.0 - smoothstep(0.18, 1.0, distance_along));
    ALBEDO = mix(vec3(0.64, 0.76, 1.0), COLOR.rgb, 0.45);
    ALPHA = beam * smoothstep(0.25, 0.95, battlefield_darkness) * 0.31;
}
