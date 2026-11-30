shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

uniform bool use_concealment = false;
uniform vec4 ground_sizes = vec4(12.0, 14.0, 16.0, 18.0);
uniform vec4 heavy_air_structure_sizes = vec4(22.0, 16.0, 20.0, 18.0);
uniform vec4 style = vec4(1.0, 1.2, 6.0, 26.0); // scale, outline, min, max
instance uniform float density_scale = 1.0;
varying flat float concealment;

void vertex() {
    concealment = use_concealment ? INSTANCE_CUSTOM.w : 0.0;
    vec4 center = VIEW_MATRIX * MODEL_MATRIX[3];
    vec2 projected_back = (VIEW_MATRIX * vec4(MODEL_MATRIX[2].x, 0.0, MODEL_MATRIX[2].z, 0.0)).xy;
    float heading_length = length(projected_back);
    vec2 back = heading_length > 0.0001 ? projected_back / heading_length : vec2(0.0, -1.0);
    vec2 right = vec2(-back.y, back.x);
    int tier = int(UV2.y + 0.5);
    float nominal = tier < 4 ? ground_sizes[tier] : heavy_air_structure_sizes[tier - 4];
    float marker_scale = tier == 7 ? clamp(length(MODEL_MATRIX[1].xyz), 1.0, 1.65) : 1.0;
    float diameter = clamp(nominal * style.x * density_scale * marker_scale, style.z, style.w);
    float outline = min(style.y, diameter * 0.33);
    vec2 pixel_offset = VERTEX.xz * (diameter * 0.5 - outline) + UV * outline;
    vec2 axes = right * pixel_offset.x + back * pixel_offset.y;
    float alive = step(0.0001, length(MODEL_MATRIX[2].xz));
    vec4 clip = PROJECTION_MATRIX * center;
    clip.xy += axes * (2.0 / VIEWPORT_SIZE) * clip.w * alive;
    // Internal strokes sit just in front of their fill, using the same depth-tested submission.
    clip.z = (PROJECTION_MATRIX * (center + vec4(0.0, 0.0, 0.08 + VERTEX.y, 0.0))).z;
    POSITION = clip;
}

void fragment() {
    if (concealment > 0.0) {
        float pattern = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
        if (pattern < concealment) discard;
    }
    vec3 ink = COLOR.rgb;
    ALBEDO = UV2.x < 0.5 ? ink :
        UV2.x < 1.5 ? vec3(0.018, 0.024, 0.039) : ink * 0.38;
}
