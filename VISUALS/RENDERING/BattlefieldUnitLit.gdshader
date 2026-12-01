// Satin highlights on batched units under the battlefield sun.
shader_type spatial;

#define BATTLEFIELD_LIT
const float SATIN_DIFFUSE_GAIN = 0.50;
const float SATIN_AMBIENT_GAIN = 0.58;
const float SATIN_SPECULAR_STRENGTH = 0.36;
const float SATIN_EXPONENT = 18.0;
const vec3 SATIN_TINT = vec3(0.78, 0.88, 1.0);
const float SATIN_TINT_MIX = 0.4;
const float SATIN_FACING_THRESHOLD = 0.01;
#include "res://VISUALS/FEEDBACK/UNIT_HITS/UnitSurface.gdshaderinc"

#include "res://VISUALS/RENDERING/MoonlightTint.gdshaderinc"

void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    DIFFUSE_LIGHT += battlefield_diffuse(ALBEDO, LIGHT_COLOR, facing, ATTENUATION, SATIN_DIFFUSE_GAIN);
    SPECULAR_LIGHT += battlefield_satin(ALBEDO, NORMAL, LIGHT, VIEW, LIGHT_COLOR, facing, ATTENUATION,
        SATIN_SPECULAR_STRENGTH, SATIN_EXPONENT, SATIN_TINT, SATIN_TINT_MIX, SATIN_FACING_THRESHOLD);

    DIFFUSE_LIGHT += moonlight_tint(ALBEDO, LIGHT_COLOR, facing, ATTENUATION);
}
