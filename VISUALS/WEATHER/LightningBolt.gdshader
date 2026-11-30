// Thin hot core and soft blue halo in one depth-tested ribbon material.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled, shadows_disabled;
uniform float bolt_strength = 1.0;

void fragment() {
    float edge = abs(UV.x * 2.0 - 1.0);
    float halo = (1.0 - smoothstep(0.0, 1.0, edge)) * 0.26;
    float core = 1.0 - smoothstep(0.06, 0.23, edge);
    ALBEDO = mix(vec3(0.28, 0.54, 1.0), vec3(0.95, 0.98, 1.0), core);
    ALPHA = (halo + core * 0.74) * bolt_strength;
}
