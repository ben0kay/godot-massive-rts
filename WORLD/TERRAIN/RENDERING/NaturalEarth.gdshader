// Cold, matte earth for the shared flat and sculpted map surfaces.
// Static world-space samples; no TIME, per-unit data, displacement or extra geometry.
shader_type spatial;
render_mode unshaded;

uniform sampler2D soil_noise : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D gravel_noise : repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec4 earth_color : source_color = vec4(0.37, 0.35, 0.33, 1.0);
uniform vec4 shale_color : source_color = vec4(0.30, 0.32, 0.34, 1.0);
uniform vec4 gravel_color : source_color = vec4(0.48, 0.49, 0.48, 1.0);
// Legacy surface mottling is opt-in. Regional layer masks are independent.
uniform bool surface_noise_enabled = false;
// Fine, low-contrast grass pigment only; independent of legacy mottling.
uniform float grass_grain_scale : hint_range(0.05, 0.5) = 0.14;
uniform float patch_scale : hint_range(0.002, 0.08) = 0.014;
uniform float patch_contrast : hint_range(0.0, 0.5) = 0.18;
uniform float detail_scale : hint_range(0.02, 0.8) = 0.17;
uniform float detail_strength : hint_range(0.0, 0.5) = 0.22;
uniform float gravel_scale : hint_range(0.02, 0.6) = 0.12;
uniform float gravel_amount : hint_range(0.0, 1.0) = 0.32;
uniform float slope_strength : hint_range(0.0, 3.0) = 1.8;
// Visual angles only. Uniforms are shared by Natural Earth and its catalogue variants.
uniform bool slope_material_enabled = false;
uniform float slope_gravel_start_degrees : hint_range(0.0, 88.0, 1.0) = 18.0;
uniform float slope_rock_start_degrees : hint_range(1.0, 89.0, 1.0) = 34.0;
uniform float slope_rock_full_degrees : hint_range(2.0, 90.0, 1.0) = 58.0;
uniform float slope_material_strength : hint_range(0.0, 1.0) = 0.85;
uniform vec4 slope_exposed_rock_color : source_color = vec4(0.31, 0.32, 0.34, 1.0);
uniform bool snowy = false;
uniform bool soft_snow = false;
uniform float snow_coverage : hint_range(0.0, 1.0) = 0.85;

// Optional catalogue palettes and one static data mask (RG visual, BA region).
// Never write ALPHA: this remains an opaque ground surface.
uniform bool profile_override = false;
uniform vec4 profile_earth : source_color = vec4(0.37, 0.35, 0.33, 1.0);
uniform vec4 profile_shale : source_color = vec4(0.30, 0.32, 0.34, 1.0);
uniform vec4 profile_gravel : source_color = vec4(0.48, 0.49, 0.48, 1.0);
uniform float profile_gravel_amount = 0.32;
uniform float profile_grass_grain = 0.0;
uniform bool layers_enabled = false;
uniform sampler2D layer_mask : repeat_disable, filter_linear_mipmap;
uniform vec4 layer1_earth : source_color = vec4(0.37, 0.35, 0.33, 1.0);
uniform vec4 layer1_shale : source_color = vec4(0.30, 0.32, 0.34, 1.0);
uniform vec4 layer1_gravel : source_color = vec4(0.48, 0.49, 0.48, 1.0);
uniform float layer1_gravel_amount = 0.32;
uniform float layer1_grass_grain = 0.0;
uniform vec4 layer2_earth : source_color = vec4(0.37, 0.35, 0.33, 1.0);
uniform vec4 layer2_shale : source_color = vec4(0.30, 0.32, 0.34, 1.0);
uniform vec4 layer2_gravel : source_color = vec4(0.48, 0.49, 0.48, 1.0);
uniform float layer2_gravel_amount = 0.32;
uniform float layer2_grass_grain = 0.0;

uniform bool show_map_boundary = true;
uniform float map_half_width = 2500.0;
uniform float editor_grid_size = 0.0;
instance uniform bool terrain_replaces_ground = false;
varying vec3 ground_world;

void vertex() {
    if (terrain_replaces_ground) VERTEX = vec3(0.0);
    ground_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// Same optional editor alignment grid as the slate material, never a soil pattern.
float grid_lines(vec2 position, vec2 pixel_width, float spacing) {
    vec2 distance_to_line = abs(fract(position / spacing + 0.5) - 0.5) * spacing;
    vec2 coverage = 1.0 - smoothstep(pixel_width * 0.3, pixel_width * 1.2, distance_to_line);
    vec2 fade = 1.0 - smoothstep(spacing * 0.15, spacing * 0.4, pixel_width);
    return max(coverage.x * fade.x, coverage.y * fade.y);
}

global uniform vec3 battlefield_surface_light;

void fragment() {
    vec2 p = ground_world.xz;
    float broad = 0.5;
    float medium = 0.5;
    vec2 rotated = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * p;
    // Winter still needs the existing coverage mask, not surface mottling.
    if (surface_noise_enabled || snowy) {
        broad = texture(soil_noise, p * patch_scale).r;
        medium = texture(soil_noise, rotated * (patch_scale * 2.37) + vec2(0.31, 0.67)).r;
    }
    float tone = surface_noise_enabled ? smoothstep(0.30, 0.70, broad * 0.64 + medium * 0.36) : 0.5;
    vec3 earth = profile_override ? profile_earth.rgb : earth_color.rgb;
    vec3 shale = profile_override ? profile_shale.rgb : shale_color.rgb;
    vec3 gravel = profile_override ? profile_gravel.rgb : gravel_color.rgb;
    float gravel_density = profile_override ? profile_gravel_amount : gravel_amount;
    float grass_grain = profile_override ? profile_grass_grain : 0.0;
    if (layers_enabled) {
        vec2 weights = texture(layer_mask, clamp(p / max(map_half_width * 2.0, 0.001) + 0.5, vec2(0.0), vec2(1.0))).rg;
        earth = mix(mix(earth, layer1_earth.rgb, weights.x), layer2_earth.rgb, weights.y);
        shale = mix(mix(shale, layer1_shale.rgb, weights.x), layer2_shale.rgb, weights.y);
        gravel = mix(mix(gravel, layer1_gravel.rgb, weights.x), layer2_gravel.rgb, weights.y);
        gravel_density = mix(mix(gravel_density, layer1_gravel_amount, weights.x), layer2_gravel_amount, weights.y);
        grass_grain = mix(mix(grass_grain, layer1_grass_grain, weights.x), layer2_grass_grain, weights.y);
    }
    vec3 ground = mix(earth, shale, tone);
    float fine = 0.5;
    float fine_fade = 0.0;
    if (surface_noise_enabled) {
        fine = texture(soil_noise, p * detail_scale + vec2(0.73, 0.19)).r;
        float footprint = length(fwidth(p));
        fine_fade = 1.0 - smoothstep(0.08, 0.48, footprint);
        ground *= 1.0 + (medium - 0.5) * patch_contrast;
        ground *= 1.0 + (fine - 0.5) * detail_strength * fine_fade;

        // Jittered cellular distance texture gives discrete small stones without a lattice.
        // A second offset lookup provides a directional highlight/rim, not a normal map or mesh.
        vec2 gravel_uv = rotated * gravel_scale + vec2(0.17, 0.46);
        float distance = texture(gravel_noise, gravel_uv).r;
        float shifted = texture(gravel_noise, gravel_uv + vec2(-0.0017, 0.0013)).r;
        float threshold = mix(0.08, 0.36, gravel_density);
        float edge = max(fwidth(distance), 0.018);
        float stone = (1.0 - smoothstep(threshold - edge, threshold + edge, distance))
            * smoothstep(0.27, 0.57, medium) * fine_fade * step(0.001, gravel_density);
        float rim = clamp((shifted - distance) * 1.5, -0.18, 0.18);
        ground = mix(ground, gravel * (0.86 + fine * 0.21 + rim), stone * 0.85);
    }

    // A single fine-scale mipmapped sample, with no broad earth/shale
    // contrast, gravel flecks or screen-space noise. The profile strengths
    // blend with the same region weights as the pigments.
    // Sample outside the spatially varying branch so implicit mip gradients
    // remain well-defined at layer edges.
    if (!surface_noise_enabled && !snowy &&
        ((profile_override && profile_grass_grain > 0.0) ||
         (layers_enabled && (layer1_grass_grain > 0.0 || layer2_grass_grain > 0.0)))) {
        float grain = texture(soil_noise, rotated * grass_grain_scale + vec2(0.43, 0.79)).r;
        ground *= 1.0 + (grain - 0.5) * grass_grain;
    }

    // Reuse the existing world-space geometric face normal for both the finish
    // and baked face shading. Degenerate fragments retain flat-ground shading.
    vec3 normal_cross = cross(dFdx(ground_world), dFdy(ground_world));
    float face_length_squared = dot(normal_cross, normal_cross);
    vec3 face = face_length_squared > 0.0 ? normalize(normal_cross) : vec3(0.0, 1.0, 0.0);
    face *= face.y < 0.0 ? -1.0 : 1.0;
    float exposed_weight = 0.0;
    vec3 exposed = ground;
    if (slope_material_enabled && slope_material_strength > 0.0) {
        float gravel_start = clamp(slope_gravel_start_degrees, 0.0, 88.0);
        float rock_start = clamp(slope_rock_start_degrees, gravel_start + 1.0, 89.0);
        float rock_full = clamp(slope_rock_full_degrees, rock_start + 1.0, 90.0);
        // Cosines let the transition compare directly against the normal's up component.
        float steepness = 1.0 - face.y;
        float gravel_weight = smoothstep(1.0 - cos(radians(gravel_start)), 1.0 - cos(radians(rock_start)), steepness);
        float rock_weight = smoothstep(1.0 - cos(radians(rock_start)), 1.0 - cos(radians(rock_full)), steepness);
        vec2 stone_uv = rotated * 0.10 + ground_world.y * vec2(0.038, 0.072);
        vec2 stone_dx = dFdx(stone_uv);
        vec2 stone_dy = dFdy(stone_uv);
        if (gravel_weight > 0.0) {
            float grain = textureGrad(soil_noise, stone_uv, stone_dx, stone_dy).r;
            vec3 scree = mix(shale, gravel, 0.58);
            vec3 rock = mix(slope_exposed_rock_color.rgb, shale, 0.15);
            exposed = mix(scree, rock, rock_weight) * mix(0.88, 1.12, grain);
            exposed_weight = gravel_weight * slope_material_strength;
            ground = mix(ground, exposed, exposed_weight);
        }
    }

    // WINTER1: preserve the broad coverage mask; use clean pigments by default.
    if (snowy) {
        float snow_field = broad * 0.72 + medium * 0.28;
        float cutoff = mix(0.79, 0.21, snow_coverage);
        float cover = snow_coverage <= 0.0 ? 0.0 : (snow_coverage >= 1.0 ? 1.0 : smoothstep(cutoff - 0.035, cutoff + 0.035, snow_field));
        float snow_tone = surface_noise_enabled ? medium : 0.5;
        vec3 substrate = soft_snow ? mix(vec3(0.39, 0.43, 0.47), vec3(0.53, 0.57, 0.61), snow_tone) : ground * vec3(0.80, 0.89, 1.03);
        if (soft_snow) substrate = mix(substrate, exposed * vec3(0.80, 0.89, 1.03), exposed_weight);
        vec3 snow = mix(vec3(0.69, 0.76, 0.82), vec3(0.91, 0.94, 0.96), smoothstep(0.17, 0.83, snow_tone));
        snow *= 1.0 + (fine - 0.5) * 0.09 * fine_fade;
        ground = mix(substrate, snow, cover);
    }

    vec3 key = normalize(vec3(-0.48, 0.70, 0.53));
    ground *= 1.0 + clamp((dot(face, key) - key.y) * slope_strength, -0.36, 0.23);
    ground *= 1.0 + 0.13 * clamp(ground_world.y / 16.0, -1.0, 1.0);

    if (editor_grid_size > 0.0) {
        vec2 pixel_width = max(fwidth(p), vec2(0.0001));
        float minor = grid_lines(p, pixel_width, editor_grid_size);
        float major = grid_lines(p, pixel_width, editor_grid_size * 8.0);
        ground = mix(ground, vec3(0.085, 0.10, 0.13), max(minor * 0.46, major * 0.78));
    }
    ALBEDO = ground;
    if (show_map_boundary) {
        float distance_to_edge = map_half_width - max(abs(p.x), abs(p.y));
        float transition = max(fwidth(distance_to_edge), 0.05);
        float inside = smoothstep(-transition, transition, distance_to_edge);
        ALBEDO = mix(vec3(0.065, 0.075, 0.095),
            mix(vec3(0.64, 0.72, 0.81), ground, smoothstep(2.0, 2.0 + transition, distance_to_edge)), inside);
    }
    ALBEDO *= battlefield_surface_light;
}
