// Soft, slightly faction-tinted repair cone, visible only on real healing ticks.
shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, shadows_disabled;
uniform vec4 beam_tint : source_color = vec4(0.7, 0.9, 1.0, 1.0);
void fragment() {
    float wave = 0.5 + 0.5 * sin(UV.y * 24.0 + TIME * 8.0);
    ALBEDO = beam_tint.rgb;
    ALPHA = (0.11 + 0.08 * wave) * (0.8 + 0.2 * sin(TIME * 4.0));
}
