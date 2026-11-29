// Satin highlights on batched units under the battlefield sun.
shader_type spatial;

#define BATTLEFIELD_LIT
#include "res://VISUALS/FEEDBACK/UNIT_HITS/UnitSurface.gdshaderinc"

void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    vec3 halfway = normalize(LIGHT + VIEW);
    float highlight = pow(max(dot(NORMAL, halfway), 0.0), 18.0) * step(0.01, facing);
    DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * (0.50 / PI) * facing * ATTENUATION;
    SPECULAR_LIGHT += mix(ALBEDO, vec3(0.78, 0.88, 1.0), 0.4) *
        LIGHT_COLOR * (0.36 / PI) * highlight * ATTENUATION;

    // Neutral highlights reveal armor facets under the blue directional key.
    float night_glint = pow(max(dot(NORMAL, halfway), 0.0), 8.0) * smoothstep(0.02, 0.32, facing);
    float key_strength = max(LIGHT_COLOR.r, max(LIGHT_COLOR.g, LIGHT_COLOR.b));
    SPECULAR_LIGHT += vec3(0.94, 0.97, 1.0) * key_strength * (3.1 / PI) *
        night_glint * battlefield_darkness * ATTENUATION;
}
