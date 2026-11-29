// A soft cool tint on faces lit by the actual battlefield directional light.
global uniform float battlefield_darkness;

vec3 moonlight_tint(vec3 albedo, vec3 light_color, float facing, float attenuation) {
    vec3 tint = mix(albedo, vec3(0.34, 0.48, 0.78), 0.35);
    return tint * light_color * (0.42 / PI) * facing * facing * attenuation * battlefield_darkness;
}
