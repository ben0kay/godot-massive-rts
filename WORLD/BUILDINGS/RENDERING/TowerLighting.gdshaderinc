// Directional shading and a restrained satin highlight for tower armor.
render_mode ambient_light_disabled;

#include "res://VISUALS/RENDERING/MoonlightTint.gdshaderinc"
#include "res://WORLD/BUILDINGS/RENDERING/TowerSatinHighlight.gdshaderinc"

void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * (0.72 / PI) * facing * ATTENUATION;
    SPECULAR_LIGHT += tower_satin_highlight(ALBEDO, NORMAL, LIGHT, VIEW, LIGHT_COLOR, facing, ATTENUATION);
    DIFFUSE_LIGHT += moonlight_tint(ALBEDO, LIGHT_COLOR, facing, ATTENUATION);
}
