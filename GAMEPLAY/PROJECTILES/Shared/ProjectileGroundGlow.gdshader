shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

// Default retains the existing travelling projectile glow strength.
uniform float intensity : hint_range(0.0, 1.0) = 0.20;
global uniform float battlefield_darkness;
varying vec4 glow_tint;

void vertex() {
    glow_tint = COLOR;
    VERTEX.xz *= mix(vec2(1.0), vec2(1.6, 1.35), battlefield_darkness);
}

void fragment() {
    vec2 centered = UV * 2.0 - 1.0;
    float fade = 1.0 - smoothstep(0.04, 1.0, length(centered));
    ALBEDO = glow_tint.rgb;
    ALPHA = fade * fade * glow_tint.a * mix(intensity, 0.62, battlefield_darkness);
}
