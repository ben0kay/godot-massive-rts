// Draws a chamfered edge and bounded soft halo directly in the menu canvas.
shader_type canvas_item;
render_mode unshaded;

uniform vec2 surface_size = vec2(100.0);
uniform float halo_margin = 0.0;
uniform vec4 accent : source_color = vec4(0.46, 0.85, 0.92, 1.0);
uniform vec4 fill_color : source_color = vec4(0.0);
uniform float chamfer = 8.0;
uniform float border = 1.0;
uniform float halo_radius = 9.0;
uniform float glow = 0.7;
uniform float corner_length = 16.0;
uniform float corner_brightness = 0.8;
uniform float marking = 0.0;
uniform float inner_light = 0.0;
uniform float animation_speed = 0.0;

void fragment() {
    vec2 half_size = max(surface_size * 0.5, vec2(0.5));
    vec2 p = (UV - 0.5) * (surface_size + 2.0 * halo_margin);
    vec2 q = abs(p) - half_size;
    float cut = min(chamfer, min(half_size.x, half_size.y));
    float d = max(max(q.x, q.y), (q.x + q.y + cut) * 0.70710678);
    float edge = 1.0 - smoothstep(max(0.0, border * 0.5 - 0.5), border * 0.5 + 0.5, abs(d));
    float inside = 1.0 - smoothstep(-0.5, 0.5, d);
    float corners = smoothstep(-cut - corner_length - 1.0, -cut + 0.01, q.x + q.y);
    float halo = 1.0 - smoothstep(0.0, max(halo_radius, 0.001), abs(d));
    float technical = marking * (1.0 - smoothstep(0.2, 0.9, abs(q.y + 4.0)))
        * step(-cut - corner_length - 12.0, q.x) * step(q.x, -cut - corner_length - 3.0) * inside;

    float sweep = 0.0;
    if (animation_speed > 0.0) {
        float phase = fract(TIME * animation_speed);
        sweep = (1.0 - smoothstep(0.0, 0.14, abs(UV.x - phase))) * edge * step(p.y, 0.0);
    }

    float lit = clamp(edge * (0.44 + corner_brightness * corners) * glow
        + 0.42 * halo * halo * glow * step(0.01, halo_radius)
        + technical + sweep * 0.52 + inner_light * halo * inside, 0.0, 1.0) * accent.a;
    float bg = fill_color.a * inside;
    float alpha = lit + bg * (1.0 - lit);
    vec3 rgb = (accent.rgb * lit + fill_color.rgb * bg * (1.0 - lit)) / max(alpha, 0.001);
    COLOR = vec4(rgb, alpha);
}
