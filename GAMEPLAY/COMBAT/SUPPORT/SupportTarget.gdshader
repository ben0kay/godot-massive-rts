// Pulsing radial marks and animated chevrons on a baked terrain ribbon.
shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, shadows_disabled;
void fragment() {
    float alpha = COLOR.a;
    if (UV.x < 0.0) {
        alpha *= 0.78 + 0.22 * sin(TIME * 3.6);
    } else {
        float y = abs(UV.y * 2.0 - 1.0);
        float p = mod(UV.x - TIME * 20.0, 18.0);
        float arrow = (1.0 - smoothstep(0.10, 0.32, abs(p - (7.0 - y * 2.4))))
            * (1.0 - smoothstep(0.86, 1.0, y));
        float line = (1.0 - smoothstep(0.06, 0.20, y)) * 0.28;
        alpha *= max(line, arrow);
    }
    ALBEDO = mix(COLOR.rgb, vec3(1.0), 0.18);
    ALPHA = alpha;
}
