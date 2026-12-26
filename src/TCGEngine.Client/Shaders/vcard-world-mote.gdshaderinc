// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// A mote of a World's air (the particle scenes of Scenes/Match/VCardWorlds/particles): a small picture drawn by
// numbers, never a texture, facing the camera and turned by the particle's angle. COLOR is the particle's colour and
// fade; `palette` takes one of the World's colours instead of the scene's own (-1 keeps the scene's).
#include "res://Shaders/vcard-world.gdshaderinc"

uniform int shape = 0;      // 0 dot, 1 bubble, 2 streak, 3 square, 4 petal, 5 leaf, 6 shard, 7 sparkle, 8 heart, 9 flake, 10 coin, 11 lantern
uniform vec4 colour : source_color = vec4(1.0);
uniform float palette = -1.0;
uniform float energy = 1.0;
uniform float flicker = 0.0;  // how much each mote blinks on its own clock

varying vec4 tone;
varying float mote_seed;

void vertex() {
    mat4 placed = mat4(normalize(INV_VIEW_MATRIX[0]), normalize(INV_VIEW_MATRIX[1]), normalize(INV_VIEW_MATRIX[2]), MODEL_MATRIX[3]);
    float a = INSTANCE_CUSTOM.x;
    placed = placed * mat4(vec4(cos(a), -sin(a), 0.0, 0.0), vec4(sin(a), cos(a), 0.0, 0.0), vec4(0.0, 0.0, 1.0, 0.0), vec4(0.0, 0.0, 0.0, 1.0));
    MODELVIEW_MATRIX = VIEW_MATRIX * placed;
    MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0), vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0),
        vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0), vec4(0.0, 0.0, 0.0, 1.0));
    MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
    vec3 own = colour.rgb;
    if (palette >= 0.0) own = palette < 0.45 ? world_to_a.rgb : palette < 0.8 ? world_to_b.rgb : world_to_c.rgb;
    float blink = 1.0 - flicker * (0.5 + 0.5 * sin(TIME * (5.0 + 3.0 * fract(float(INSTANCE_ID) * 0.37)) + float(INSTANCE_ID) * 1.7));
    mote_seed = fract(float(INSTANCE_ID) * 0.618);
    tone = vec4(own * COLOR.rgb, COLOR.a * colour.a * blink);
}

// Coverage of the shape at a point of the quad (-1..1).
float mote(vec2 p) {
    float r = length(p);
    if (shape == 0) return exp(-r * r * 4.0);
    if (shape == 1) return smoothstep(0.12, 0.0, abs(r - 0.78)) * 0.9 + smoothstep(0.30, 0.0, length(p - vec2(-0.3, 0.32))) * 0.8 + 0.06 * (1.0 - smoothstep(0.78, 0.82, r));
    if (shape == 2) return exp(-p.y * p.y * 60.0) * (1.0 - smoothstep(0.2, 1.0, abs(p.x)));
    if (shape == 3) return step(max(abs(p.x), abs(p.y)), 0.62) * (0.75 + 0.25 * step(max(abs(p.x), abs(p.y)), 0.4));
    if (shape == 4) { vec2 q = vec2(p.x * 1.6, p.y + 0.15); float d = length(q) - 0.62 + 0.35 * q.y; return smoothstep(0.06, -0.06, d) * (0.75 + 0.25 * (1.0 - r)); }
    if (shape == 5) { float d = abs(p.x) * 1.9 - (1.0 - p.y * p.y) * 0.75; float vein = smoothstep(0.06, 0.0, abs(p.x)) * 0.35; return smoothstep(0.05, -0.05, d) * (0.85 - vein); }
    if (shape == 6) { float d = max(abs(p.x) * 1.7 + p.y * 0.55, -p.y) - 0.55; return smoothstep(0.05, -0.05, d) * (0.65 + 0.35 * step(0.0, p.x)); }
    if (shape == 7) { float star = pow(max(0.0, 1.0 - abs(p.x) * 7.0) * max(0.0, 1.0 - abs(p.y) * 1.1), 1.0) + pow(max(0.0, 1.0 - abs(p.y) * 7.0) * max(0.0, 1.0 - abs(p.x) * 1.1), 1.0); return min(1.0, star + exp(-r * r * 18.0)); }
    if (shape == 8) { vec2 q = vec2(abs(p.x), p.y + 0.25); float d = length(q - vec2(0.32, 0.32)) - 0.36; float v = q.y + q.x * 1.05 - 0.62; return smoothstep(0.05, -0.05, min(d, max(v, -q.y + 0.05) > 0.0 ? 1.0 : -1.0) ) * 0.95; }
    if (shape == 9) return exp(-(p.x * p.x * 2.5 + p.y * p.y * 9.0));
    if (shape == 10) { vec2 q = vec2(p.x * (1.2 + 0.8 * abs(sin(mote_seed * 40.0))), p.y); float rr = length(q); return smoothstep(0.75, 0.70, rr) * (0.6 + 0.4 * smoothstep(0.55, 0.65, rr)) + exp(-length(p - vec2(-0.25, 0.25)) * 9.0); }
    return exp(-r * r * 1.6) * 0.45 + smoothstep(0.62, 0.55, max(abs(p.x) * 1.2, abs(p.y))) * 0.8;
}
