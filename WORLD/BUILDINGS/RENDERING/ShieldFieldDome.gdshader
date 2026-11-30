// Faction-tinted dome with a seam-free hex lattice and shell contact ripples.
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never, shadows_disabled;

uniform float center_opacity : hint_range(0.0, 0.15) = 0.012;
uniform float rim_opacity : hint_range(0.0, 0.35) = 0.12;
uniform float hex_density : hint_range(3.0, 20.0, 0.5) = 9.0;
uniform float hex_opacity : hint_range(0.0, 0.15) = 0.045;
global uniform float battlefield_darkness;
varying float local_height;
varying vec3 dome_point;
varying flat vec4 contact;

void vertex() {
    local_height = VERTEX.y;
    dome_point = VERTEX;
    contact = INSTANCE_CUSTOM;
}

// Project the unit hemisphere onto a disk without a UV seam or a pole singularity.
// Two offset rectangular lattices form the nearest-center hexagonal grid.
float hex_lines(vec3 point) {
    vec3 p = normalize(point);
    vec2 q = p.xz / (1.0 + max(0.0, p.y)) * hex_density;
    vec2 period = vec2(1.0, 1.7320508);
    vec2 a = mod(q + period * 0.5, period) - period * 0.5;
    vec2 b = mod(q, period) - period * 0.5;
    vec2 h = abs(dot(a, a) < dot(b, b) ? a : b);
    float edge = max(h.x, dot(h, vec2(0.5, 0.8660254)));
    float pixel = max(length(dFdx(q)), length(dFdy(q)));
    float aa = max(0.003, pixel * 0.65);
    float line = smoothstep(0.5 - 0.018 - aa, 0.5 - 0.018 + aa, edge);
    // Fade sub-pixel cells rather than letting the grid shimmer at strategic zoom.
    return line * (1.0 - smoothstep(0.12, 0.35, pixel));
}

void fragment() {
    float grazing = 1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
    float rim = smoothstep(0.60, 0.98, grazing);
    float base_edge = (1.0 - smoothstep(0.0, 0.018, local_height)) * 0.035;
    ALBEDO = mix(COLOR.rgb, vec3(1.0), 0.16 + rim * 0.14);
    // Slow upward-moving faction-tinted bands; the center stays nearly clear.
    float wave = pow(0.5 + 0.5 * cos(6.283185 * (local_height * 3.0 - TIME * 0.32)), 12.0);
    float band = wave * 0.027 * smoothstep(0.06, 0.25, local_height) * (1.0 - smoothstep(0.84, 1.0, local_height));
    float opacity = max(base_edge, mix(center_opacity, rim_opacity, rim)) + band;
    float hex = hex_lines(dome_point);
    // Keep the broad interior transparent; brighten only the thin cell borders.
    opacity += hex * hex_opacity * (0.75 + rim * 0.65);
    ALBEDO = mix(ALBEDO, mix(COLOR.rgb, vec3(1.0), 0.34), hex * 0.65);
    if (contact.w >= 1.0) {
        bool collapsing = contact.w >= 5.0;
        float weight = floor(contact.w) - (collapsing ? 4.0 : 0.0);
        float age = fract(contact.w);
        float angle = acos(clamp(dot(normalize(dome_point), normalize(contact.xyz * 2.0 - 1.0)), -1.0, 1.0));
        float ripple = (1.0 - smoothstep(0.015, 0.035 + weight * 0.012,
            abs(angle - age * (0.22 + weight * 0.20)))) * (1.0 - age);
        if (weight >= 3.0) opacity *= 0.65 + 0.35 * cos(age * 53.0) * (1.0 - age);
        if (collapsing) opacity *= (1.0 - age) * (1.0 - age);
        opacity += ripple * (0.10 + weight * 0.085);
        ALBEDO = mix(ALBEDO, vec3(1.0), ripple * 0.66);
    }
    float hexGlow = hex * hex_opacity * 2.0;
    if (contact.w >= 5.0) hexGlow *= pow(1.0 - fract(contact.w), 2.0);
    EMISSION = COLOR.rgb * (rim * 0.70 + hexGlow) * battlefield_darkness;
    ALPHA = clamp(opacity + battlefield_darkness * rim * 0.18, 0.0, 1.0);
}
