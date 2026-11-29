// Support craft use the same baked armor palette as regular aircraft.
shader_type spatial;
render_mode unshaded, cull_disabled;

#include "res://VISUALS/RENDERING/UnitArmor.gdshaderinc"

uniform vec4 faction_tint : source_color = vec4(1.0);

void vertex() {
    // UV kinds 5..7 mark only the tiny drone blades; retain armor kind.
    if (UV.x > 4.5 && UV.x < 7.5) {
        float side = sign(VERTEX.x);
        vec2 pivot = vec2(side * 0.38, 0.0);
        float angle = TIME * 15.0 * side;
        float c = cos(angle), s = sin(angle);
        mat2 rotation = mat2(vec2(c, -s), vec2(s, c));
        VERTEX.xz = pivot + rotation * (VERTEX.xz - pivot);
        NORMAL.xz = rotation * NORMAL.xz;
    }
}

void fragment() {
    ALBEDO = unit_armor_albedo(faction_tint.rgb, UV);
    EMISSION = unit_armor_emission(faction_tint.rgb, UV);
}
