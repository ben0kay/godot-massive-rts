// Shared charcoal finish for unit UV masks and structure vertex-color masks.
shader_type spatial;
render_mode unshaded;

uniform bool structure_masks = false;
global uniform vec3 battlefield_surface_light;
global uniform vec3 battlefield_light_direction;
varying float unit_light_facing;

void vertex() {
    if (!structure_masks) {
        vec3 world_normal = normalize(MODEL_NORMAL_MATRIX * NORMAL);
        unit_light_facing = max(dot(world_normal, normalize(battlefield_light_direction)), 0.0);
    }
}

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
            armor = STEEL * UV.y * mix(0.65, 1.0, UV.y);
        } else if (kind < 2.5) {
            armor = PLATE * UV.y;
        } else {
            armor = INACTIVE_TRIM * UV.y;
        }
    }
    // Keep the baked contrast, with a restrained lift on sun- or moon-facing facets.
    if (!structure_masks) {
        armor *= mix(0.48, 1.12, unit_light_facing);
    }
    // Keep baked panels readable at the full-night preset without emission.
    ALBEDO = armor * mix(vec3(0.20), vec3(1.0), battlefield_surface_light);
}
