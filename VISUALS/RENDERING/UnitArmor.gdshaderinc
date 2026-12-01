// UV.x = 0 legacy, 1 steel, 2 paint, 3 emissive trim; UV.y = baked face brightness.
// VISUALPASS1: fractional offsets .125 (charcoal/secondary paint) and .25 (exposed steel)
// preserve integer animation tags. Authored Tank Destroyer and enhanced deployable airframes use them.
// Negative kinds mark the Circle sword arm; +4 marks boots. Both retain the base armor kind.
#include "res://VISUALS/RENDERING/ShieldReactor.gdshaderinc"

vec3 unit_armor_albedo(vec3 tint, vec2 mask) {
    if (shield_reactor_surface(mask)) {
        if (min(tint.r, min(tint.g, tint.b)) > 0.99) return vec3(1.0);
        return shield_reactor_albedo(tint, mask, TIME);
    }
    float kind = mod(abs(mask.x), 4.0);
    if (kind < 0.5) return tint;
    float shade = mask.y;
    // The existing hit-feedback path writes white RGB for one flash.
    if (min(tint.r, min(tint.g, tint.b)) > 0.99) return vec3(shade);
    // Fractional variants stay inside the original steel/paint class bands.
    float variant = fract(kind);
    if (kind < 1.5) {
        if (variant > 0.1875) return vec3(0.53, 0.57, 0.62) * shade;
        if (variant > 0.0625) return vec3(0.067, 0.082, 0.102) * shade;
        return vec3(0.12, 0.15, 0.19) * shade;
    }
    if (kind < 2.5) {
        if (variant > 0.0625) return mix(tint * 0.52, vec3(0.08, 0.10, 0.14), 0.18) * shade;
        return tint * shade;
    }
    return mix(tint, vec3(1.0), 0.32) * shade;
}

vec3 unit_armor_emission(vec3 tint, vec2 mask) {
    if (shield_reactor_surface(mask)) {
        if (min(tint.r, min(tint.g, tint.b)) > 0.99) return vec3(0.0);
        return shield_reactor_emission(tint, mask, TIME);
    }
    if (mod(abs(mask.x), 4.0) < 2.5 || min(tint.r, min(tint.g, tint.b)) > 0.99) return vec3(0.0);
    return tint * mask.y * 0.75;
}
