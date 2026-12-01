// Shared restrained satin armor highlight for towers and faction walls.
#include "res://VISUALS/RENDERING/BattlefieldSurfaceLighting.gdshaderinc"

const float STRUCTURE_DIFFUSE_GAIN = 0.72;

vec3 tower_satin_highlight(vec3 albedo, vec3 normal, vec3 light_dir, vec3 view_dir,
    vec3 light_color, float facing, float attenuation) {
    return battlefield_satin(albedo, normal, light_dir, view_dir, light_color, facing, attenuation,
        0.23, 20.0, vec3(0.78, 0.88, 1.0), 0.40, 0.01);
}
