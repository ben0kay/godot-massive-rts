shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

uniform bool use_concealment = false;
varying flat float concealment;

void vertex() {
    concealment = use_concealment ? INSTANCE_CUSTOM.w : 0.0;
    vec3 center = MODEL_MATRIX[3].xyz;
    vec2 forward_axis = MODEL_MATRIX[2].xz;
    float axis_length = length(forward_axis);
    vec2 back = axis_length > 0.0001 ? forward_axis / axis_length : vec2(0.0, 1.0);
    vec2 right = vec2(back.y, -back.x);
    float pixels_per_unit = abs(PROJECTION_MATRIX[0][0]) * VIEWPORT_SIZE.x * 0.5;
    float radius = axis_length > 0.0001 ? max(1.0, 2.5 / max(0.001, pixels_per_unit)) : 0.0;
    float marker_scale = clamp(length(MODEL_MATRIX[1].xyz), 0.85, 1.65);
    vec2 offset = (VERTEX.x * right + VERTEX.z * back) * radius * marker_scale;
    POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(center + vec3(offset.x, 0.08, offset.y), 1.0);
}

void fragment() {
    float pattern = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
    if (pattern < concealment) discard;
    ALBEDO = COLOR.rgb;
}
