// Dry pressure geyser: one GPU billboard, upward-advection steam, dust and grit.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
uniform float activity = 0.0;
uniform float visual_scale = 1.0;
uniform float visual_power = 1.0;
uniform float variation = 0.0;
uniform bool detail = true;
uniform vec4 dust_tint : source_color = vec4(0.57, 0.52, 0.44, 1.0);
uniform vec4 steam_tint : source_color = vec4(0.86, 0.85, 0.81, 1.0);
global uniform vec3 battlefield_surface_light;

float hash21(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float value_noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
               mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x), f.y);
}

void vertex() {
    vec3 right = normalize(vec3(INV_VIEW_MATRIX[0].x, 0.0, INV_VIEW_MATRIX[0].z));
    // Tilt toward the camera near overhead so the jet remains readable.
    float overhead = smoothstep(0.86, 0.99, abs(INV_VIEW_MATRIX[2].y));
    vec3 up = normalize(mix(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[1].xyz, overhead));
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(right, 0.0), vec4(up, 0.0),
        vec4(cross(right, up), 0.0), MODEL_MATRIX[3]);
    float power = mix(1.0, visual_power, activity);
    VERTEX.y = (VERTEX.y + 1.5) * mix(0.34, 3.0, activity) * visual_scale * power;
    VERTEX.x *= mix(0.48, 2.2, activity) * visual_scale * mix(1.0, visual_power, activity * 0.5);
}

void fragment() {
    float h = 1.0 - UV.y;
    float x = UV.x * 2.0 - 1.0;
    float burst = step(0.9, activity);
    float speed = mix(0.8, 12.0, activity) * visual_power;
    float time = TIME * speed + variation * 17.0;
    vec2 flow = vec2(x * 3.5, h * 9.0 - time);
    float coarse = value_noise(flow);
    float turbulence = coarse;
    if (detail) {
        turbulence = coarse * 0.65 + value_noise(flow * 2.1 + vec2(8.3, 1.7)) * 0.35;
    }
    float bend = sin(h * 11.0 - TIME * (0.8 + activity * 2.0) + variation) * 0.12 * h;
    float width = mix(0.14, 0.82, pow(h, 0.8)) * mix(0.84, 1.0, burst);
    float edge = 1.0 - smoothstep(width * 0.28, width, abs(x + bend + (coarse - 0.5) * h * 0.34));
    float envelope = smoothstep(0.0, 0.045, h) * (1.0 - smoothstep(0.57, 1.0, h));
    float density = edge * envelope * smoothstep(0.12, 0.76, turbulence);
    float jet = density * mix(0.19, 0.82, activity);
    // Broad low dust cloud at the foot, increasing with pressure.
    float dust = (1.0 - smoothstep(0.035, 0.20, h)) *
        (1.0 - smoothstep(0.24, 0.96, abs(x))) *
        smoothstep(0.18, 0.75, value_noise(vec2(x * 7.0, h * 13.0 - time * 0.38))) *
        smoothstep(0.0, 0.04, h) * mix(0.04, 0.52, activity);
    float grit = 0.0;
    if (detail && burst > 0.5) {
        // Sparse moving angular flecks, not physics particles.
        vec2 grain = vec2(x * 10.0, h * 23.0 - time * 1.9);
        vec2 cell = floor(grain);
        float pick = hash21(cell + vec2(variation));
        vec2 offset = vec2(hash21(cell + vec2(3.7, 9.2)), hash21(cell + vec2(7.1, 2.8))) * 0.64 + 0.18;
        vec2 p = abs(fract(grain) - offset);
        grit = step(0.93, pick) * (1.0 - smoothstep(0.07, 0.15, p.x + p.y * 0.7)) *
            smoothstep(0.02, 0.13, h) * (1.0 - smoothstep(0.62, 0.94, h)) *
            (1.0 - smoothstep(0.40, 0.94, abs(x)));
    }
    vec3 pigment = mix(dust_tint.rgb, steam_tint.rgb, smoothstep(0.06, 0.45, h));
    pigment = mix(pigment, dust_tint.rgb * 0.62, grit);
    ALBEDO = pigment * battlefield_surface_light;
    ALPHA = clamp(max(jet, dust) + grit * 0.78, 0.0, 0.88);
}
