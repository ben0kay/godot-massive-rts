// Soft irregular soot with no texture lookup or light.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

varying flat vec3 mark_data;

void vertex() {
    mark_data = INSTANCE_CUSTOM.xyz;
}

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float phase = mark_data.y * 6.283185;
    float radius = length(p + 0.07 * vec2(sin(p.y * 13.0 + phase), cos(p.x * 11.0 - phase)));
    float edge = 1.0 - smoothstep(0.20, 0.92, radius);
    float grain = fract(sin(dot(floor(UV * 37.0), vec2(12.9898, 78.233)) + phase) * 43758.5453);
    float soot = edge * mix(0.72, 1.0, grain);
    ALBEDO = mix(vec3(0.023, 0.019, 0.017), vec3(0.105, 0.080, 0.056), radius);
    ALPHA = soot * clamp(mark_data.x, 0.0, 1.0) * 0.74;
    if (mark_data.z > 0.5) {
        float bowl = 1.0 - smoothstep(0.38, 0.67, radius);
        float rim = smoothstep(0.45, 0.62, radius) * (1.0 - smoothstep(0.65, 0.84, radius));
        float directional = smoothstep(-0.65, 0.65, p.x - p.y);
        float fragments = step(0.84, grain) * smoothstep(0.55, 0.75, radius)
            * (1.0 - smoothstep(0.84, 0.99, radius));
        vec3 soil = mix(vec3(0.067, 0.036, 0.020), vec3(0.018, 0.010, 0.007), bowl);
        ALBEDO = mix(soil, vec3(0.22, 0.13, 0.065), rim * directional * 0.7 + fragments * 0.25);
        ALPHA = max(max(bowl * 0.86, rim * 0.56), max(soot * 0.41, fragments * 0.36)) * mark_data.x;
    }
}
