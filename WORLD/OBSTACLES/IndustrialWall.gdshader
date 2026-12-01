// Modular steel panels and inset lights shared by walls and basin trim.
shader_type spatial;
render_mode cull_disabled, ambient_light_disabled, shadows_disabled;

#include "res://VISUALS/RENDERING/MoonlightTint.gdshaderinc"
#include "res://WORLD/BUILDINGS/RENDERING/TowerSatinHighlight.gdshaderinc"

uniform bool basin_trim = false;
uniform bool faction_wall = false;
uniform vec4 lamp_tint : source_color = vec4(1.0, 0.43, 0.12, 1.0);
varying float profile_height;
varying vec3 world_point;
varying vec3 world_normal;
varying float wall_height_from_center;

void vertex() {
    world_point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    profile_height = VERTEX.y + 0.5;
    if (faction_wall) {
        float recess = smoothstep(0.12, 0.32, profile_height) * (1.0 - smoothstep(0.68, 0.88, profile_height));
        vec2 dimensions = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[2].xyz));
        VERTEX.xz *= 1.0 - recess * 0.28 / max(dimensions, vec2(0.1));
    }
    wall_height_from_center = world_point.y - MODEL_MATRIX[3].y;
    world_normal = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

// Integer hash keeps a panel's light stable while neighbouring cells are repainted.
float panel_random(ivec3 cell) {
    uint hash = uint(cell.x) * 1597334677u ^ uint(cell.y) * 3812015801u ^ uint(cell.z) * 2798796415u;
    hash = (hash ^ (hash >> 16u)) * 2246822519u;
    return float(hash & 65535u) / 65536.0;
}

global uniform float battlefield_ambient_fill;
global uniform vec3 battlefield_surface_light;

void fragment() {
    vec3 n = normalize(world_normal);
    bool top = n.y > 0.5;
    float run = abs(n.x) > 0.5 ? world_point.z : world_point.x;
    vec2 panel = top ? world_point.xz / 2.0 : vec2(run / 2.0, (wall_height_from_center + 1.0) / 2.0);
    if (basin_trim && !top) {
        panel.y = UV.y;
    }
    vec2 local = fract(panel);
    vec2 edge = min(local, 1.0 - local);
    float distance_to_edge = min(edge.x, edge.y);
    float aa = clamp(fwidth(distance_to_edge), 0.006, 0.05);
    float seam = 1.0 - smoothstep(0.025 - aa, 0.025 + aa, distance_to_edge);
    float bevel = smoothstep(0.025, 0.065, distance_to_edge) *
        (1.0 - smoothstep(0.068, 0.12, distance_to_edge));
    float lit_edge = step(edge.x, edge.y) * (1.0 - step(0.5, local.x)) +
        step(edge.y, edge.x) * (1.0 - step(0.5, local.y));
    vec2 tile = floor((world_point.xz - n.xz * 0.05) / 2.0);
    float panel_seed = panel_random(ivec3(int(tile.x), int(tile.y), 7));
    vec3 steel = top ? vec3(0.15, 0.19, 0.26) : vec3(0.047, 0.067, 0.104);
    if (!top || basin_trim) steel *= mix(0.84, 1.10, panel_seed);
    if (basin_trim) {
        steel *= 0.75 + 0.25 * max(dot(n, normalize(vec3(-0.5, 0.7, 0.5))), 0.0);
    }
    if (!top || basin_trim) steel = steel * (1.0 - 0.59 * seam) + mix(vec3(-0.035), vec3(0.12, 0.15, 0.20), clamp(lit_edge, 0.0, 1.0)) * bevel;

    if (faction_wall && !basin_trim) {
        // Wide armor plates and recessed seams, using the tower gunmetal palette.
        // Keep the panel pitch and lamp placement aligned to the existing grid.
        vec3 armor = vec3(0.12, 0.15, 0.19);
        float variation = mix(0.86, 1.12, panel_seed);
        float shoulder = min(profile_height, 1.0 - profile_height);
        float collar = 1.0 - smoothstep(0.09, 0.19, shoulder);
        float chamfer = smoothstep(0.08, 0.15, shoulder)
            * (1.0 - smoothstep(0.18, 0.25, shoulder));
        float face = smoothstep(0.055, 0.10, distance_to_edge);
        steel = armor * variation * (top ? 1.18 : 0.74);
        if (!top) {
            steel = mix(steel, armor * 1.12, collar);
            steel += armor * 0.48 * chamfer;
        }
        // Recesses and lit bevels read as physical panel edges without new geometry.
        steel *= 1.0 - 0.68 * seam;
        steel += armor * mix(-0.20, 0.80, clamp(lit_edge, 0.0, 1.0)) * bevel;
        // Localized faction paint on roof plates and upper side armor, not the chassis.
        float paint = top
            ? smoothstep(0.13, 0.19, edge.x) * (1.0 - smoothstep(0.22, 0.28, edge.x))
                * smoothstep(0.10, 0.16, edge.y)
            : smoothstep(0.70, 0.75, profile_height) * (1.0 - smoothstep(0.84, 0.89, profile_height))
                * smoothstep(0.08, 0.14, edge.x);
        steel = mix(steel, lamp_tint.rgb * (top ? 0.58 : 0.48) * variation, paint * face * 0.86);
    }

    vec3 glow = vec3(0.0);
    float light_row = 1.0 - step(0.5, abs(floor(panel.y)));
    if (!top && (basin_trim ? UV.x > 0.5 : panel_seed < 0.10)) {
        vec2 center = basin_trim ? vec2(0.5, 0.79) : vec2(0.5, 0.65);
        vec2 size = basin_trim ? vec2(0.24, 0.05) : vec2(0.20, 0.035);
        vec2 offset = abs(local - center) - size;
        float distance_to_strip = max(offset.x, offset.y);
        float lamp_visibility = basin_trim ? 1.0 : light_row;
        float slot = 1.0 - smoothstep(0.022, 0.044, distance_to_strip);
        float lamp = 1.0 - smoothstep(-aa, aa, distance_to_strip);
        float halo = exp(-max(distance_to_strip, 0.0) * 10.0);
        vec3 tint = basin_trim ? vec3(0.08, 0.65, 1.0) : (faction_wall ? lamp_tint.rgb : vec3(1.0, 0.43, 0.12));
        steel = mix(steel, vec3(0.018, 0.026, 0.04), slot * lamp_visibility * 0.9);
        steel += tint * halo * lamp_visibility * 0.49;
        steel = mix(steel, mix(tint, vec3(1.0), 0.70), lamp * lamp_visibility);
        glow = tint * lamp * lamp_visibility * 2.2;
    }
    ALBEDO = basin_trim ? vec3(0.0) : steel;
    float fill = faction_wall && !basin_trim ? 0.78 * sqrt(max(battlefield_ambient_fill, 0.0)) : 0.58 * battlefield_ambient_fill;
    EMISSION = steel * (basin_trim ? battlefield_surface_light : vec3(fill)) + glow;
}

// Neutral scenery retains its original matte response. Only faction armor gets satin.
void light() {
    float facing = max(dot(NORMAL, LIGHT), 0.0);
    DIFFUSE_LIGHT += battlefield_diffuse(ALBEDO, LIGHT_COLOR, facing, ATTENUATION, STRUCTURE_DIFFUSE_GAIN);
    DIFFUSE_LIGHT += moonlight_tint(ALBEDO, LIGHT_COLOR, facing, ATTENUATION);
    if (faction_wall && !basin_trim) {
        SPECULAR_LIGHT += tower_satin_highlight(ALBEDO, NORMAL, LIGHT, VIEW, LIGHT_COLOR, facing, ATTENUATION);
    }
}
