// Shared organic paint boundary distance; UV.y side/corner mask, UV2 local cell coordinates.
// Smooth minimum rounds convex corners without affecting distant straight
// sections. Distances to missing diagonal cells soften concave corners.
float rounded_edge(float a, float b, float radius) {
    float h = max(radius - abs(a - b), 0.0);
    return min(a, b) - h * h / (4.0 * max(radius, 0.0001));
}

float organic_boundary_distance(vec2 local, int mask, float rounding) {
    vec2 p = clamp(local, vec2(0.0), vec2(1.0));
    float top = p.y;
    float right = 1.0 - p.x;
    float bottom = 1.0 - p.y;
    float left = p.x;
    bool t = (mask & 1) != 0;
    bool r = (mask & 2) != 0;
    bool b = (mask & 4) != 0;
    bool l = (mask & 8) != 0;
    float d = 1.0;
    if (t) d = min(d, top);
    if (r) d = min(d, right);
    if (b) d = min(d, bottom);
    if (l) d = min(d, left);
    if (t && l) d = min(d, rounded_edge(top, left, rounding));
    if (t && r) d = min(d, rounded_edge(top, right, rounding));
    if (b && r) d = min(d, rounded_edge(bottom, right, rounding));
    if (b && l) d = min(d, rounded_edge(bottom, left, rounding));
    if ((mask & 16) != 0) d = min(d, length(vec2(top, left)));
    if ((mask & 32) != 0) d = min(d, length(vec2(top, right)));
    if ((mask & 64) != 0) d = min(d, length(vec2(bottom, right)));
    if ((mask & 128) != 0) d = min(d, length(vec2(bottom, left)));
    return d;
}

