// Saturated soil, moss and shallow visual puddles on the existing marsh overlay.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

#include "res://WORLD/WORLD_PAINT/OrganicPaintBoundary.gdshaderinc"
#include "res://VISUALS/RENDERING/BattlefieldSurfaceLighting.gdshaderinc"

uniform sampler2D ground_detail : repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec4 mud_color : source_color = vec4(0.39, 0.34, 0.25, 1.0);
uniform vec4 moss_color : source_color = vec4(0.40, 0.46, 0.27, 1.0);
uniform vec4 shallow_color : source_color = vec4(0.29, 0.37, 0.32, 1.0);
uniform vec4 pool_color : source_color = vec4(0.19, 0.27, 0.25, 1.0);
uniform float pool_scale : hint_range(0.06, 0.6) = 0.22;
uniform float pool_threshold : hint_range(0.35, 0.8) = 0.54;
uniform float moss_strength : hint_range(0.0, 1.0) = 0.55;
uniform float edge_width : hint_range(0.08, 0.48) = 0.43;
uniform float corner_rounding : hint_range(0.0, 0.45) = 0.37;
uniform float edge_irregularity : hint_range(0.0, 0.8) = 0.55;
uniform float ripple_strength : hint_range(0.0, 0.08) = 0.018;
uniform float ripple_speed : hint_range(0.0, 1.0) = 0.20;
uniform float wet_glint : hint_range(0.0, 0.20) = 0.055;

global uniform vec3 battlefield_surface_light;
global uniform vec3 battlefield_light_direction;
varying vec2 world_xz;

void vertex() {
    world_xz = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

float marsh_hash(vec2 p) {
    vec3 h = fract(vec3(p.xyx) * 0.1031);
    h += dot(h, h.yzx + 33.33);
    return fract((h.x + h.y) * h.z);
}

float marsh_noise(vec2 p) {
    vec2 cell = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(marsh_hash(cell), marsh_hash(cell + vec2(1.0, 0.0)), f.x),
        mix(marsh_hash(cell + vec2(0.0, 1.0)), marsh_hash(cell + vec2(1.0)), f.x), f.y);
}

void fragment() {
    // Isotropic, stationary broad pools with a second irregular scale.
    // Only subtle normals animate; puddles never crawl across the ground.
    float broad = marsh_noise(world_xz * pool_scale);
    float broken = marsh_noise(world_xz * (pool_scale * 2.6) + vec2(12.7, 8.1));
    float grit = texture(ground_detail, world_xz * 0.16).r;
    float field = broad * 0.73 + broken * 0.27;
    float wet = smoothstep(pool_threshold - 0.065, pool_threshold + 0.045, field);
    float deep = smoothstep(pool_threshold + 0.035, pool_threshold + 0.22, field);

    float fade = 1.0;
    if (UV.y > 0.5) {
        float width = clamp(edge_width * (1.0 + edge_irregularity *
            (broken * 0.65 + grit * 0.35 - 0.5) * 2.0), 0.06, 0.48);
        fade = smoothstep(0.0, width, organic_boundary_distance(UV2, int(UV.y + 0.5), corner_rounding));
    }
    // Wetness tapers at the actual paint boundary; no hard pool cutoffs.
    wet *= smoothstep(0.10, 0.95, fade);
    float moss = smoothstep(0.34, 0.70, broken * 0.72 + grit * 0.28) * moss_strength;
    vec3 earth = mix(mud_color.rgb, moss_color.rgb, moss) * mix(0.83, 1.12, grit);
    vec3 water = mix(shallow_color.rgb, pool_color.rgb, deep);
    vec3 color = mix(earth, water, wet);

    // Baked exposure path, with a small directional reflection only over wet areas.
    // No screen/depth reads, real lights, extra passes or liquid geometry.
    float detail = 1.0 - smoothstep(0.22, 0.70, length(fwidth(world_xz)));
    if (wet_glint > 0.0 && wet > 0.01) {
        float time = TIME * ripple_speed;
        vec2 ripple = vec2(cos(dot(world_xz, vec2(1.1, 1.7)) + time),
            sin(dot(world_xz, vec2(-1.8, 1.2)) - time));
        vec3 normal = normalize(vec3(ripple.x * ripple_strength * detail, 1.0,
            ripple.y * ripple_strength * detail));
        vec3 light = normalize(battlefield_light_direction);
        vec3 view = normalize(mat3(INV_VIEW_MATRIX) * VIEW);
        float facing = max(dot(normal, light), 0.0);
        float glint = battlefield_highlight_lobe(normal, light, view, 24.0) * facing;
        color += vec3(0.65, 0.78, 0.73) * glint * wet_glint * wet;
    }
    ALBEDO = color * battlefield_surface_light;
    ALPHA = fade;
}
