// Satin highlights on batched units under the battlefield sun.
shader_type spatial;

#define BATTLEFIELD_LIT
#include "res://VISUALS/FEEDBACK/UNIT_HITS/UnitSurface.gdshaderinc"

#include "res://VISUALS/RENDERING/MoonlightTint.gdshaderinc"

void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    DIFFUSE_LIGHT += battlefield_diffuse(ALBEDO, LIGHT_COLOR, facing, ATTENUATION, 0.50);
    SPECULAR_LIGHT += battlefield_satin(ALBEDO, NORMAL, LIGHT, VIEW, LIGHT_COLOR, facing, ATTENUATION,
        0.36, 18.0, vec3(0.78, 0.88, 1.0), 0.4, 0.01);

    DIFFUSE_LIGHT += moonlight_tint(ALBEDO, LIGHT_COLOR, facing, ATTENUATION);
}
