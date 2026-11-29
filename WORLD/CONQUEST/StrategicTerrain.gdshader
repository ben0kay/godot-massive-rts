shader_type spatial;
render_mode cull_disabled;

uniform vec4 ownership : source_color = vec4(0.0);
uniform bool ocean = false;
varying vec3 world_position;

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec2 p = world_position.xz;
    float grain = sin(p.x * 0.23 + sin(p.y * 0.51)) * sin(p.y * 0.33 - sin(p.x * 0.65));
    if (ocean) {
        float ripple = sin(p.x * 0.046 + p.y * 0.24 + 2.0 * sin(p.x * 0.06));
        ALBEDO = vec3(0.018, 0.071, 0.101) * (1.0 + ripple * 0.14 + grain * 0.11);
        ROUGHNESS = 0.56;
    } else {
        ALBEDO = mix(COLOR.rgb, ownership.rgb, ownership.a) * (1.0 + grain * 0.12);
        ROUGHNESS = 0.94;
    }
}
