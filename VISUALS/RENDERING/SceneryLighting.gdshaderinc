// Matte sun response for batched scenery. Materials provide their own ambient floor.
#include "res://VISUALS/RENDERING/BattlefieldSurfaceLighting.gdshaderinc"
#include "res://VISUALS/RENDERING/MoonlightTint.gdshaderinc"

void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    DIFFUSE_LIGHT += battlefield_diffuse(ALBEDO, LIGHT_COLOR, facing, ATTENUATION, 0.72);
    DIFFUSE_LIGHT += moonlight_tint(ALBEDO, LIGHT_COLOR, facing, ATTENUATION);
}
