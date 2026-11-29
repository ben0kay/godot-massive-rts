// Warm cosmetic illumination sharing the battlefield's darkness setting.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
global uniform float battlefield_darkness;
varying flat vec2 fire_data;

void vertex() {
    fire_data = INSTANCE_CUSTOM.xy;
}

void fragment() {
    float radial = 1.0 - smoothstep(0.05, 1.0, length(UV * 2.0 - 1.0));
    float pulse = 0.88 + 0.12 * sin(TIME * 10.0 + fire_data.y * 33.0);
    ALBEDO = vec3(1.0, 0.23, 0.035);
    ALPHA = radial * radial * pulse * fire_data.x * mix(0.18, 0.45, battlefield_darkness);
}
