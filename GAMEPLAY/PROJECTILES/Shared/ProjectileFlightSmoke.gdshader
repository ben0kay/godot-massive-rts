// Long, soft grey exhaust following the exact ballistic flight curve.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform;

varying flat float fade_amount;
varying flat float plume_length;
void vertex() {
    float t = UV.x;
    vec3 quadratic = vec3(0.0, -INSTANCE_CUSTOM.w, 0.0);
    mat3 view_basis = mat3(MODELVIEW_MATRIX);
    vec3 offset = view_basis * (t * (INSTANCE_CUSTOM.xyz + quadratic * t));
    vec2 tangent = (view_basis * (INSTANCE_CUSTOM.xyz + 2.0 * quadratic * t)).xy;
    vec2 across = vec2(-tangent.y, tangent.x) / max(length(tangent), 0.0001);
    float diameter = COLOR.r * 2.0;
    fade_amount = COLOR.g;
    plume_length = length(INSTANCE_CUSTOM.xyz);
    float ripple = 0.85 + 0.15 * sin(t * 50.0);
    float width = diameter * mix(0.85, 3.6, sqrt(t)) * ripple;
    VERTEX = MODELVIEW_MATRIX[3].xyz + offset + vec3(across * width * (UV.y - 0.5), 0.0);
}

void fragment() {
    float t = UV.x;
    float wave = t * clamp(plume_length * 2.2, 10.0, 90.0);
    float cross_section = abs((UV.y - 0.5) * 2.0 + sin(wave) * 0.13);
    float billows = mix(0.50, 1.0, sin(wave * 1.25) * 0.5 + 0.5);
    float fade = smoothstep(0.015, 0.12, t) * (1.0 - smoothstep(0.52, 1.0, t));
    ALBEDO = mix(vec3(0.30, 0.31, 0.33), vec3(0.56, 0.57, 0.59), billows);
    ALPHA = (1.0 - smoothstep(0.08, 0.98, cross_section)) * billows * fade * fade_amount * 0.36;
}
