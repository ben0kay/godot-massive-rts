// Darkens existing fake shadow batches and stretches soldier shadows away from the moon.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
global uniform float battlefield_darkness;
uniform bool stretch_at_night = false;
uniform bool use_vertex_alpha = false;
uniform float opacity = 0.52;

void vertex() {
    if (stretch_at_night) {
        vec2 direction = normalize(vec2(0.48, -0.53));
        float along = dot(VERTEX.xz, direction);
        VERTEX.xz += direction * max(0.0, along + 0.35) * battlefield_darkness * 1.7;
    }
}

void fragment() {
    ALBEDO = vec3(0.005, 0.008, 0.012) * (1.0 - battlefield_darkness);
    ALPHA = (use_vertex_alpha ? COLOR.a : 1.0) * mix(opacity, min(0.88, opacity * 2.0), battlefield_darkness);
}
