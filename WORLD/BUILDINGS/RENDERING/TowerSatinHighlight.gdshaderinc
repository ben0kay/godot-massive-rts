// Shared restrained satin armor highlight for towers and faction walls.
vec3 tower_satin_highlight(vec3 albedo, vec3 normal, vec3 light_dir, vec3 view_dir,
    vec3 light_color, float facing, float attenuation) {
    vec3 halfway = normalize(light_dir + view_dir);
    float highlight = pow(max(dot(normal, halfway), 0.0), 20.0) * step(0.01, facing);
    return mix(albedo, vec3(0.78, 0.88, 1.0), 0.40) *
        light_color * (0.23 / PI) * highlight * attenuation;
}
