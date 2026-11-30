// Shared charcoal finish for unit UV masks and structure vertex-color masks.
shader_type spatial;
render_mode unshaded;

uniform bool structure_masks = false;
global uniform vec3 battlefield_surface_light;

const vec3 STEEL = vec3(0.12, 0.14, 0.17);
const vec3 PLATE = vec3(0.20, 0.21, 0.23);
const vec3 INACTIVE_TRIM = vec3(0.09, 0.10, 0.11);

void fragment() {
    vec3 armor;
    if (structure_masks) {
        // RGB carries baked steel, paint and trim weights respectively.
        armor = STEEL * COLOR.r + PLATE * COLOR.g + INACTIVE_TRIM * COLOR.b;
    } else if (UV.x >= 31.99 && UV.x <= 33.01) {
        // Reactor UV.y is height, not face brightness.
        armor = INACTIVE_TRIM;
    } else {
        // Decode arm, foot and turret tags like UnitArmor. Legacy faces use
        // baked vertex brightness instead of the two-tone UV mask.
        float kind = mod(abs(UV.x), 4.0);
        if (kind < 0.5) {
            armor = PLATE * COLOR.rgb;
        } else if (kind < 1.5) {
            armor = STEEL * UV.y;
        } else if (kind < 2.5) {
            armor = PLATE * UV.y;
        } else {
            armor = INACTIVE_TRIM * UV.y;
        }
    }
    // Keep baked panels readable at the full-night preset without emission.
    ALBEDO = armor * mix(vec3(0.20), vec3(1.0), battlefield_surface_light);
}
