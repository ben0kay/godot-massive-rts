// Receives Benchmark shadow maps while keeping the Steel Slate surface pattern.
shader_type spatial;

#define RECEIVE_BATTLEFIELD_SHADOWS
#include "res://WORLD/TERRAIN/RENDERING/SteelSlateSurface.gdshaderinc"

void light() {
    DIFFUSE_LIGHT += battlefield_diffuse(ALBEDO, LIGHT_COLOR, 1.0, ATTENUATION, 0.52);
}
