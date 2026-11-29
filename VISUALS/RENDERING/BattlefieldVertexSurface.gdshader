// Existing baked vertex color, modulated by the shared battlefield environment.
shader_type spatial;
render_mode unshaded, cull_disabled;
global uniform vec3 battlefield_surface_light;

void fragment() {
    ALBEDO = COLOR.rgb * battlefield_surface_light;
}
