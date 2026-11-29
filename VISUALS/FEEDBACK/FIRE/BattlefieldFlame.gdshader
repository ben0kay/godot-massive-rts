// A single compact upright billboard with overlapping animated flame tongues.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform;

varying flat vec2 fire_data;

void vertex() {
    fire_data = INSTANCE_CUSTOM.xy;
    float size = INSTANCE_CUSTOM.z * mix(0.38, 1.0, fire_data.x);
    vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
    VERTEX = MODELVIEW_MATRIX[3].xyz + vec3((UV.x - 0.5) * 1.8 * size, 0.0, 0.0)
        + up * ((1.0 - UV.y) * 2.55 * size);
}

float tongue(vec2 p, float center, float tip, float width, float drift) {
    float y = p.y / tip;
    float offset = center + drift * y;
    return (1.0 - smoothstep(0.42, 1.0, abs(p.x - offset) / (width * max(0.05, 1.0 - y * 0.88))))
        * (1.0 - smoothstep(0.74, 1.0, y));
}

void fragment() {
    vec2 p = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y);
    float phase = TIME * 9.0 + fire_data.y * 42.0;
    p.x += sin(phase - p.y * 13.0) * p.y * 0.16;
    float body = tongue(p, -0.10, 0.91 + 0.08 * sin(phase), 0.48, 0.12 * sin(phase * 0.63));
    body = max(body, tongue(p, 0.27, 0.70 + 0.13 * cos(phase * 1.07), 0.34, -0.19));
    body = max(body, tongue(p, -0.39, 0.52 + 0.10 * sin(phase * 1.3), 0.28, 0.09));
    vec3 edge = vec3(0.84, 0.095, 0.014);
    vec3 core = mix(vec3(1.0, 0.94, 0.57), vec3(1.0, 0.34, 0.026), smoothstep(0.02, 0.65, p.y));
    ALBEDO = mix(edge, core, smoothstep(0.2, 0.96, body));
    ALPHA = body * smoothstep(0.0, 0.055, p.y) * fire_data.x;
}
