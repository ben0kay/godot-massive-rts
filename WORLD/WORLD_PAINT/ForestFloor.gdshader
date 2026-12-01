// World-space texture variation keeps adjoining painted cells visually continuous.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

uniform sampler2D ground_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform bool marsh = false;
uniform bool road = false;
uniform bool snowy = false;
uniform float snow_coverage : hint_range(0.0, 1.0) = 0.85;
varying vec2 world_xz;

// Forest perimeter only; measured in paint-cell fractions. Other shared
// material consumers keep their legacy UV.x opacity.
uniform float forest_edge_width : hint_range(0.08, 0.48) = 0.30;
uniform float forest_corner_rounding : hint_range(0.0, 0.45) = 0.30;
uniform float forest_edge_irregularity : hint_range(0.0, 0.8) = 0.45;

void vertex() {
    world_xz = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

float hash_point(vec2 point) {
    vec3 p = fract(vec3(point.xyx) * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float noise_at(vec2 point) {
    vec2 cell = floor(point);
    vec2 f = fract(point);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash_point(cell), hash_point(cell + vec2(1.0, 0.0)), f.x),
        mix(hash_point(cell + vec2(0.0, 1.0)), hash_point(cell + vec2(1.0)), f.x), f.y);
}

// Smooth minimum rounds convex corners without affecting distant straight
// sections. Distances to missing diagonal cells soften concave corners.
float rounded_edge(float a, float b, float radius) {
    float h = max(radius - abs(a - b), 0.0);
    return min(a, b) - h * h / (4.0 * max(radius, 0.0001));
}

float forest_boundary_distance(vec2 local, int mask) {
    vec2 p = clamp(local, vec2(0.0), vec2(1.0));
    float top = p.y;
    float right = 1.0 - p.x;
    float bottom = 1.0 - p.y;
    float left = p.x;
    bool t = (mask & 1) != 0;
    bool r = (mask & 2) != 0;
    bool b = (mask & 4) != 0;
    bool l = (mask & 8) != 0;
    float d = 1.0;
    if (t) d = min(d, top);
    if (r) d = min(d, right);
    if (b) d = min(d, bottom);
    if (l) d = min(d, left);
    if (t && l) d = min(d, rounded_edge(top, left, forest_corner_rounding));
    if (t && r) d = min(d, rounded_edge(top, right, forest_corner_rounding));
    if (b && r) d = min(d, rounded_edge(bottom, right, forest_corner_rounding));
    if (b && l) d = min(d, rounded_edge(bottom, left, forest_corner_rounding));
    if ((mask & 16) != 0) d = min(d, length(vec2(top, left)));
    if ((mask & 32) != 0) d = min(d, length(vec2(top, right)));
    if ((mask & 64) != 0) d = min(d, length(vec2(bottom, right)));
    if ((mask & 128) != 0) d = min(d, length(vec2(bottom, left)));
    return d;
}

global uniform vec3 battlefield_surface_light;

void fragment() {
    float patch = noise_at(world_xz * 0.52);
    float grit = texture(ground_detail, world_xz * 0.16).r;
    vec2 skew = vec2(world_xz.x + world_xz.y * 0.38, world_xz.y - world_xz.x * 0.20);
    float grass_fiber = texture(ground_detail, skew * vec2(0.32, 0.12) + vec2(0.27, 0.39)).r;
    float grass = smoothstep(0.36, 0.65, patch + (grit - 0.5) * 0.24);
    vec3 dirt = mix(vec3(0.091, 0.064, 0.043), vec3(0.225, 0.174, 0.109), smoothstep(0.18, 0.81, grit));
    vec3 foliage = mix(vec3(0.047, 0.068, 0.028), vec3(0.145, 0.175, 0.067),
        smoothstep(0.22, 0.81, grass_fiber));
    ALBEDO = mix(dirt, foliage, grass);
    if (snowy && !marsh && !road) {
        float cutoff = mix(0.82, 0.18, snow_coverage);
        float cover = snow_coverage <= 0.0 ? 0.0 : (snow_coverage >= 1.0 ? 1.0 : smoothstep(cutoff - 0.08, cutoff + 0.08, patch * 0.65 + grit * 0.35));
        vec3 litter = mix(vec3(0.19, 0.20, 0.21), vec3(0.32, 0.33, 0.34), grit);
        vec3 frost = mix(vec3(0.57, 0.64, 0.70), vec3(0.78, 0.83, 0.86), grit);
        ALBEDO = mix(litter, frost, cover);
    }
    if (marsh) {
        vec2 channels = skew * vec2(0.12, 0.63);
        channels.y += (noise_at(world_xz * 0.13) - 0.5) * 1.3;
        float flow = noise_at(channels);
        float pool = noise_at(world_xz * 0.22);
        float wet = smoothstep(0.41, 0.67, flow * 0.73 + pool * 0.27);
        float ripple = noise_at(channels * vec2(1.7, 3.6) + vec2(TIME * 0.065, -TIME * 0.04));
        vec3 mud = mix(vec3(0.072, 0.063, 0.039), vec3(0.17, 0.155, 0.091), grit);
        vec3 water = mix(vec3(0.044, 0.085, 0.076), vec3(0.14, 0.22, 0.18), ripple);
        float sheen = smoothstep(0.65, 0.88, ripple) * wet;
        ALBEDO = mix(mud, water, wet) + vec3(0.055, 0.075, 0.068) * sheen;
    }
    if (road) {
        vec2 joints = abs(fract(world_xz * vec2(0.25, 0.5) + 0.5) - 0.5);
        float seam = 1.0 - smoothstep(0.008, 0.043, min(joints.x, joints.y));
        float wear = smoothstep(0.28, 0.76, grit * 0.76 + patch * 0.24);
        vec3 pavement = mix(vec3(0.070, 0.079, 0.088), vec3(0.18, 0.19, 0.19), wear);
        ALBEDO = pavement * (1.0 - seam * 0.23);
    }
    ALBEDO *= battlefield_surface_light;
    if (!marsh && !road && UV.y > 0.5) {
        // No new texture lookups. Reuse the continuous existing floor noise
        // to vary the width along the edge, keeping actual outside edges at zero.
        float width = clamp(forest_edge_width *
            (1.0 + forest_edge_irregularity * (patch * 0.65 + grit * 0.35 - 0.5) * 2.0), 0.06, 0.48);
        ALPHA = smoothstep(0.0, width, forest_boundary_distance(UV2, int(UV.y + 0.5)));
    } else {
        // Surrounded forest cells carry full UV.x coverage, and never execute
        // the perimeter calculations. Road and marsh retain the old fade.
        ALPHA = smoothstep(0.03, 0.33, UV.x + (grit - 0.5) * 0.13);
    }
}
