// World-anchored wisps and distance haze in one camera pass.
shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled, cull_disabled, depth_draw_never, depth_test_disabled;

uniform sampler2D scene_depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform bool fog_enabled = true;
uniform bool clouds_enabled = false;
global uniform float battlefield_darkness;
uniform sampler2D cloud_noise : hint_default_black, repeat_enable, filter_linear_mipmap;
uniform vec4 cloud_profile = vec4(0.45, 0.25, 120.0, 0.65);
uniform vec2 cloud_origin = vec2(0.0);
uniform vec2 cloud_offset = vec2(0.0);
uniform vec2 cloud_phase = vec2(1.0, 0.0);
uniform float cloud_variation = 0.20;
uniform float mist_density : hint_range(0.0, 1.0) = 0.45;
uniform float haze_density : hint_range(0.0, 1.0) = 0.25;
uniform sampler2D water_mask : repeat_disable, filter_linear;
uniform bool river_mist = true;
uniform vec4 water_bounds = vec4(0.0);
uniform float drift_offset = 0.0;

void vertex() {
    POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

float hash_cell(vec2 cell) {
    vec3 p = fract(vec3(cell.xyx) * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float noise_at(vec2 position) {
    vec2 cell = floor(position);
    vec2 t = fract(position);
    t = t * t * (3.0 - 2.0 * t);
    return mix(mix(hash_cell(cell), hash_cell(cell + vec2(1.0, 0.0)), t.x),
        mix(hash_cell(cell + vec2(0.0, 1.0)), hash_cell(cell + vec2(1.0)), t.x), t.y);
}

float shadow_at(vec2 world_xz) {
    vec2 uv = (world_xz - cloud_offset) / (6.0 * cloud_profile.z) + cloud_origin;
    float shape = texture(cloud_noise, uv).r;
    if (cloud_variation > 0.0) {
        vec2 detail_uv = uv * 1.87 + vec2(0.37, 0.71) + cloud_phase * 0.08;
        float detail = texture(cloud_noise, detail_uv).r;
        shape = mix(shape, detail, cloud_variation * 0.42);
    }
    float edge = mix(0.008, 0.19, cloud_profile.w);
    float threshold = mix(1.0 + edge, -edge, cloud_profile.x);
    return smoothstep(threshold - edge, threshold + edge, shape)
        * cloud_profile.y * (1.0 - battlefield_darkness);
}

float atmosphere_at(vec3 world, float view_depth, mat4 inverse_view, mat4 inverse_projection) {
    // Offset and rotate the layers independently so their shapes never share a grid.
    mat2 turn = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));
    vec2 drifting = world.xz - vec2(0.80, 0.60) * drift_offset;
    float broad = noise_at(drifting * 0.029);
    float fold = noise_at(turn * drifting * 0.071 + vec2(17.4, 9.3));
    vec2 bent = turn * drifting + vec2(broad - 0.5, fold - 0.5) * 12.0;
    float detail = noise_at(bent * vec2(0.060, 0.115) - vec2(3.3, 21.8));
    float cloud = broad * 0.45 + fold * 0.32 + detail * 0.23;

    float mist = 0.0;
    if (mist_density > 0.0) {
        float wisps = smoothstep(0.43, 0.73, cloud);
        float ground_fade = 1.0 - smoothstep(0.35, 4.5, world.y);
        mist = mist_density * wisps * ground_fade * 0.29;
        if (river_mist && water_bounds.z > 0.0) {
            vec2 uv = (world.xz - water_bounds.xy) / water_bounds.zw;
            if (all(greaterThan(uv, vec2(0.0))) && all(lessThan(uv, vec2(1.0)))) {
                float river = texture(water_mask, uv).r;
                float river_wisps = smoothstep(0.29, 0.69, mix(cloud, detail, 0.34));
                mist += mist_density * river * river_wisps * (0.35 + 0.65 * ground_fade) * 0.38;
            }
        }
    }

    // Orthographic depth relative to the ground at the centre of the view.
    float centre_depth = inverse_view[3].y / max(inverse_view[2].y, 0.01);
    float relative_depth = (view_depth - centre_depth) / max(abs(inverse_projection[1][1]), 0.01);
    float depth_fade = smoothstep(-0.65, 0.95, relative_depth);
    float haze = haze_density * (0.32 + 0.68 * depth_fade) * smoothstep(0.25, 0.77, cloud) * 0.20;
    return min(0.50, 1.0 - (1.0 - mist) * (1.0 - haze));
}

void fragment() {
    bool cast_cloud_shadow = clouds_enabled && battlefield_darkness < 1.0;
    if (!fog_enabled && !cast_cloud_shadow) discard;
    float depth = texture(scene_depth, SCREEN_UV).r;
    if (depth <= 0.000001) discard;

#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 ndc = vec3(SCREEN_UV, depth) * 2.0 - 1.0;
#else
    vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth);
#endif
    vec4 view_point = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
    vec3 view_position = view_point.xyz / view_point.w;
    vec3 world = (INV_VIEW_MATRIX * vec4(view_position, 1.0)).xyz;

    float shadow = 0.0;
    if (cast_cloud_shadow) {
        shadow = shadow_at(world.xz);
    }
    float atmosphere = 0.0;
    if (fog_enabled) {
        atmosphere = atmosphere_at(world, -view_position.z, INV_VIEW_MATRIX, INV_PROJECTION_MATRIX);
    }

    // Equivalent to blending neutral shadow first, then fog over the shaded scene.
    float opacity = atmosphere + shadow * (1.0 - atmosphere);
    ALBEDO = vec3(0.69, 0.77, 0.82) * atmosphere / max(opacity, 0.0001);
    ALPHA = opacity;
}
