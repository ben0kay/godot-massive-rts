// Shared diffuse, ambient and satin terms for battlefield surface shaders.
vec3 battlefield_diffuse(vec3 albedo, vec3 light_color, float facing, float attenuation, float gain) {
    return albedo * light_color * (gain / PI) * facing * attenuation;
}

vec3 battlefield_ambient(vec3 albedo, float fill, float gain) {
    return albedo * gain * fill;
}

// Shared half-vector lobe for surfaces with their own facing and tint policies.
float battlefield_highlight_lobe(vec3 normal, vec3 light, vec3 view, float exponent) {
    vec3 halfway = normalize(light + view);
    return pow(max(dot(normal, halfway), 0.0), exponent);
}

vec3 battlefield_satin(vec3 albedo, vec3 normal, vec3 light, vec3 view, vec3 light_color,
        float facing, float attenuation, float strength, float exponent,
        vec3 tint, float tint_mix, float facing_threshold) {
    float highlight = battlefield_highlight_lobe(normal, light, view, exponent) * step(facing_threshold, facing);
    return mix(albedo, tint, tint_mix) * light_color * (strength / PI) * highlight * attenuation;
}
