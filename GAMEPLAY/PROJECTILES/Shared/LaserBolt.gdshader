// Shared bright laser core. Keep the daytime bolt and lengthen its silhouette at night.
shader_type spatial;
render_mode unshaded, cull_disabled;
global uniform float battlefield_darkness;
varying vec3 faction_tint;

void vertex() {
    faction_tint = COLOR.rgb;
    VERTEX *= mix(vec3(1.0), vec3(1.18, 1.18, 1.8), battlefield_darkness);
}

void fragment() {
    vec3 bolt = mix(vec3(0.91, 0.95, 1.0), faction_tint, mix(0.40, 0.66, battlefield_darkness));
    ALBEDO = bolt;
    EMISSION = bolt * mix(0.20, 0.80, battlefield_darkness);
}
