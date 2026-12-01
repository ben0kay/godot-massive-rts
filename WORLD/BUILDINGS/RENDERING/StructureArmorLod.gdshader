// Affordable armor shading for small structure silhouettes.
shader_type spatial;
render_mode ambient_light_disabled;

#include "res://WORLD/BUILDINGS/RENDERING/TowerSatinHighlight.gdshaderinc"

uniform bool reduced = false;
// Shared material variants; 1 = Railgun coil charge, 2 = Barrage socket ammo.
uniform int status_mode = 0;
global uniform float battlefield_ambient_fill;
varying vec3 armor_mask;
varying flat vec3 faction_tint;
varying flat float status_value;
varying vec3 local_point;
varying float local_top;

void vertex() {
    armor_mask = COLOR.rgb;
    faction_tint = INSTANCE_CUSTOM.rgb;
    status_value = COLOR.a;
    local_point = VERTEX;
    local_top = NORMAL.y;
}

void fragment() {
    vec3 steel = vec3(0.12, 0.15, 0.19) * armor_mask.r;
    vec3 paint = faction_tint * armor_mask.g;
    ALBEDO = steel + paint;
    // Match the full armor's neutral steel lift and painted panel fill.
    EMISSION = steel * (0.78 * sqrt(max(battlefield_ambient_fill, 0.0)))
        + paint * (0.55 * battlefield_ambient_fill);
    if (reduced) {
        vec3 trim = mix(faction_tint, vec3(1.0), 0.32) + faction_tint * 1.15;
        if (status_mode == 1 && armor_mask.b > 0.0) {
            float progress = clamp(0.5 - local_point.z / 3.8, 0.0, 1.0);
            float charge = smoothstep(progress - 0.15, progress + 0.06, status_value);
            trim = vec3(0.22 + charge * 2.2);
        }
        EMISSION += trim * armor_mask.b;
        // Reduced Barrage's twelve flat dark socket faces end at local Y = 1.34.
        // Decode the same existing packed ammo/next-socket byte as the full shader.
        if (status_mode == 2 && local_top > 0.95 && abs(local_point.y - 1.34) < 0.004 && armor_mask.r < 0.25) {
            vec2 p = local_point.xz;
            vec2 cell = vec2(round(p.x / 0.19 + 1.5), round(p.y / 0.22 + 1.0));
            vec2 center = vec2((cell.x - 1.5) * 0.19, (cell.y - 1.0) * 0.22);
            vec2 offset = abs(p - center);
            if (cell.x >= 0.0 && cell.x < 4.0 && cell.y >= 0.0 && cell.y < 3.0 && max(offset.x, offset.y) < 0.043) {
                float packed = round(status_value * 255.0);
                float ammo = min(floor(packed / 12.0), 12.0);
                float next_socket = mod(packed, 12.0);
                float socket = cell.y * 4.0 + cell.x;
                float loaded = 1.0 - step(ammo, mod(socket - next_socket + 12.0, 12.0));
                float glow = (1.0 - smoothstep(0.022, 0.043, max(offset.x, offset.y))) * loaded;
                EMISSION += mix(faction_tint, vec3(1.0), 0.25) * glow * 1.5;
            }
        }
    } else {
        // A static painted accent, not an animated or emissive status light.
        ALBEDO += faction_tint * armor_mask.b * 0.55;
        EMISSION += faction_tint * armor_mask.b * (0.30 * battlefield_ambient_fill);
    }
}

void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    DIFFUSE_LIGHT += battlefield_diffuse(ALBEDO, LIGHT_COLOR, facing, ATTENUATION, STRUCTURE_DIFFUSE_GAIN);
    if (reduced) {
        SPECULAR_LIGHT += tower_satin_highlight(ALBEDO, NORMAL, LIGHT, VIEW, LIGHT_COLOR, facing, ATTENUATION);
    }
}
