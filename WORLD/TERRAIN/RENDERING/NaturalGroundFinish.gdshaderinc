// Shared faceted shading, editor grid and boundary for opaque natural ground.

// Same optional editor alignment grid as the slate material, never a soil pattern.
float grid_lines(vec2 position, vec2 pixel_width, float spacing) {
    vec2 distance_to_line = abs(fract(position / spacing + 0.5) - 0.5) * spacing;
    vec2 coverage = 1.0 - smoothstep(pixel_width * 0.3, pixel_width * 1.2, distance_to_line);
    vec2 fade = 1.0 - smoothstep(spacing * 0.15, spacing * 0.4, pixel_width);
    return max(coverage.x * fade.x, coverage.y * fade.y);
}

vec3 natural_ground_face(vec3 world_dx, vec3 world_dy) {
    vec3 normal_cross = cross(world_dx, world_dy);
    float face_length_squared = dot(normal_cross, normal_cross);
    vec3 face = face_length_squared > 0.0 ? normalize(normal_cross) : vec3(0.0, 1.0, 0.0);
    return face * (face.y < 0.0 ? -1.0 : 1.0);
}

vec3 natural_ground_finish(vec3 ground, vec3 face, float height, float slope_strength,
        vec2 p, float editor_grid_size, bool show_map_boundary, float map_half_width) {
    vec3 key = normalize(vec3(-0.48, 0.70, 0.53));
    ground *= 1.0 + clamp((dot(face, key) - key.y) * slope_strength, -0.36, 0.23);
    ground *= 1.0 + 0.13 * clamp(height / 16.0, -1.0, 1.0);

    if (editor_grid_size > 0.0) {
        vec2 pixel_width = max(fwidth(p), vec2(0.0001));
        float minor = grid_lines(p, pixel_width, editor_grid_size);
        float major = grid_lines(p, pixel_width, editor_grid_size * 8.0);
        ground = mix(ground, vec3(0.085, 0.10, 0.13), max(minor * 0.46, major * 0.78));
    }
    if (show_map_boundary) {
        float distance_to_edge = map_half_width - max(abs(p.x), abs(p.y));
        float transition = max(fwidth(distance_to_edge), 0.05);
        float inside = smoothstep(-transition, transition, distance_to_edge);
        ground = mix(vec3(0.065, 0.075, 0.095),
            mix(vec3(0.64, 0.72, 0.81), ground, smoothstep(2.0, 2.0 + transition, distance_to_edge)), inside);
    }
    return ground;
}
