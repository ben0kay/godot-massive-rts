// Independently aging, world-space smoke billows; no projectile-relative scrolling.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform;

uniform float smoke_clock = 0.0;
varying flat vec4 modulation;
uniform vec3 smoke_wind = vec3(1.0, 0.0, 0.0);
varying flat float age;
varying flat float seed;

void vertex() {
    float lifetime = max(0.001, INSTANCE_CUSTOM.w);
    modulation = COLOR;
    age = max(0.0, (smoke_clock - INSTANCE_CUSTOM.x) / lifetime);
    seed = INSTANCE_CUSTOM.z;
    float t = clamp(age, 0.0, 1.0);
    float seconds = t * lifetime;
    float phase = seed * 6.283185;
    float diameter = INSTANCE_CUSTOM.y;
    float size = max(0.62, diameter * 1.65) * mix(1.0, 2.7, sqrt(t)) * mix(0.83, 1.18, seed) * length(MODEL_MATRIX[2].xyz);
    // Cloud centers remain at their emission point except for independent drift.
    vec3 drift = smoke_wind * seconds * mix(0.19, 0.42, seed);
    drift += vec3(sin(phase + t * 2.3), 0.45 + seed * 0.35, cos(phase - t * 2.1)) * seconds * (0.14 + diameter * 0.22);
    drift.xz *= length(MODEL_MATRIX[0].xyz);
    drift.y *= length(MODEL_MATRIX[1].xyz);
    vec2 p = UV - 0.5;
    float rotation = phase + t * mix(-1.4, 1.4, seed);
    p = mat2(vec2(cos(rotation), sin(rotation)), vec2(-sin(rotation), cos(rotation))) * p;
    if (age >= 1.0) size = 0.0;
    VERTEX = MODELVIEW_MATRIX[3].xyz + mat3(VIEW_MATRIX) * drift + vec3(p * size, 0.0);
}

float lobe(vec2 p, vec2 center, float radius) {
    return 1.0 - smoothstep(0.12, 1.0, length(p - center) / radius);
}

void fragment() {
    if (age >= 1.0) discard;
    vec2 p = (UV - 0.5) * 2.0;
    float phase = seed * 6.283185;
    float t = age;
    p += 0.075 * vec2(sin(p.y * 10.0 + phase + t * 3.8), cos(p.x * 11.0 - phase + t * 3.1));
    vec2 roll = vec2(cos(phase + t * 4.0), sin(phase + t * 4.0)) * 0.14;
    float density = lobe(p, vec2(0.0), 0.72);
    density = max(density, lobe(p, vec2(-0.38, 0.21) + roll, 0.44) * 0.85);
    density = max(density, lobe(p, vec2(0.38, -0.18) - roll, 0.43) * 0.85);
    density = max(density, lobe(p, vec2(0.08, -0.43) + roll * 0.5, 0.39) * 0.72);
    float light = clamp(0.5 - p.y * 0.22 + seed * 0.12, 0.0, 1.0);
    ALBEDO = mix(vec3(0.28, 0.29, 0.31), vec3(0.58, 0.59, 0.61), light) * modulation.rgb;
    ALPHA = density * mix(0.65, 1.0, seed) * (1.0 - smoothstep(0.16, 1.0, t)) * smoothstep(0.0, 0.035, t) * 0.27 * modulation.a;
}
