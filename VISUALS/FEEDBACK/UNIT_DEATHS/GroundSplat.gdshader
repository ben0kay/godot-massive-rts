// Modulates faction-colored ground marks with the shared day/night exposure.
shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled;
global uniform vec3 battlefield_surface_light;
varying vec4 tint;

void vertex() {
    tint = COLOR;
}

void fragment() {
    ALBEDO = tint.rgb * battlefield_surface_light;
    ALPHA = tint.a;
}
