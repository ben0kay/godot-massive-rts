// Blended mineral-stained ground uses the existing baked battlefield exposure.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
global uniform vec3 battlefield_surface_light;

void fragment() {
    ALBEDO = COLOR.rgb * battlefield_surface_light;
    ALPHA = COLOR.a;
}
