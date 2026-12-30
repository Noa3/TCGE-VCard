// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// A status that sits on a VCard spot, drawn on a flat sheet round the card (VCardStage3D.Statuses): Burn as flames that
// lick outward from the card's edge with a warm pool on the floor, Fracture as glowing cracks in the spot's frame. The
// pictures are finished assets (Assets/VCardStage/show/status-*.png, the art tools' VCardStage/status.py); this shader
// only colours and moves them. Nothing is drawn inside `card_half`: the card lies there and stays untouched. With `motion` 0
// the flames stand still as an ember edge.

uniform sampler2D flames : filter_linear_mipmap, repeat_enable;
uniform sampler2D cracks : filter_linear_mipmap, repeat_enable;
uniform vec2 card_half = vec2(0.65, 0.9);      // the card's half size: nothing inside it
uniform float corner = 0.06;
uniform float reach = 0.42;                    // how far the flames lick past the edge
uniform float frame_width = 0.17;              // the frame's rail round the card, where cracks run
uniform float burn = 0.0;                      // 0 none, 1 one Burn, more for more
uniform float flare = 0.0;                     // the moment it is applied
uniform float smoke = 0.0;                     // the moment it goes out
uniform float fracture = 0.0;
uniform float motion = 1.0;
uniform float cheap = 0.0;                     // 1 at the lowest quality and on phones: one picture, no second layer
uniform float seed = 0.0;
uniform vec4 crack_tone : source_color = vec4(0.70, 0.52, 1.0, 1.0);

varying vec2 p;

// In table units round the sheet's middle: the sheet is a unit plane scaled to the card.
void vertex() { p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz - MODEL_MATRIX[3].xz; }

float edge_distance(vec2 q) {
    vec2 d = abs(q) - card_half + corner;
    return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - corner;
}

// Where along the card's edge a point lies, in table units round the rim, starting at the middle of the top edge.
float along_edge(vec2 q) {
    vec2 a = abs(q);
    float perimeter = 4.0 * (card_half.x + card_half.y);
    float s;
    if (a.x * card_half.y > a.y * card_half.x) s = q.x > 0.0 ? card_half.x + card_half.y + q.y : 3.0 * card_half.x + 3.0 * card_half.y - q.y;
    else s = q.y > 0.0 ? 2.0 * card_half.x + 2.0 * card_half.y - q.x : q.x;
    return mod(s, perimeter);
}

vec3 fire_ramp(float x) {
    vec3 deep = vec3(0.55, 0.05, 0.01), hot = vec3(1.0, 0.38, 0.06), white = vec3(1.0, 0.86, 0.52);
    return x < 0.5 ? mix(deep, hot, x * 2.0) : mix(hot, white, (x - 0.5) * 2.0);
}

void fragment() {
    float d = edge_distance(p);
    float t = TIME * motion;
    // Derivatives before any branch: the flame picture is read with its mipmaps.
    float perimeter = 4.0 * (card_half.x + card_half.y);
    float tiles = max(1.0, floor(perimeter / 0.9 + 0.5));
    float u = along_edge(p) / perimeter * tiles + seed;
    float v = clamp(d / reach, 0.0, 1.0);
    float lift = 0.85 + 0.6 * flare;
    vec4 near = texture(flames, vec2(u, v / lift - t * 0.55));
    vec4 far = texture(flames, vec2(u * 1.37 + 0.31, v / lift - t * 0.83));
    vec4 puff = texture(flames, vec2(u * 0.7 + 0.5 * seed, v * 0.8 - t * 0.35));
    vec2 crack_at = p * 0.62 + seed * 3.1;
    vec4 crack = texture(cracks, crack_at);

    vec3 light = vec3(0.0);
    float cover = 0.0;
    float outside = smoothstep(0.0, 0.015, d);
    float heat = clamp(burn, 0.0, 2.0);
    if (heat + flare + smoke > 0.0 && d > 0.0) {
        // Tongues that flicker as two layers run outward at different speeds; at rest one still layer, an ember edge.
        float tongues = motion > 0.0 && cheap < 0.5 ? max(near.r, far.r * 0.85) : near.r;
        float strength = min(heat, 1.0) * (0.75 + 0.25 * min(heat, 2.0)) + flare;
        float body = smoothstep(0.18, 0.75, tongues * strength * (1.0 - v));
        float embers = near.g * smoothstep(0.30, 0.0, v) * min(heat + flare, 1.0) * (0.6 + 0.4 * sin(t * 3.1 + u * 9.0));
        float still = motion > 0.0 ? 0.0 : smoothstep(0.22, 0.0, v) * min(heat, 1.0) * (0.55 + 0.45 * near.g);
        float pool = exp(-d * d / (reach * reach * 0.9)) * min(heat + flare, 1.5) * 0.18;
        light = fire_ramp(clamp(body * 1.2, 0.0, 1.0)) * (body * 1.9 + embers * 1.4 + still * 1.1)
              + vec3(1.0, 0.45, 0.12) * pool;
        // The smoke of a fire that went out: dark, rising and thinning.
        float fume = smoke * puff.b * smoothstep(1.0, 0.2, v) * smoothstep(0.0, 0.08, d);
        cover = fume * 0.55;
        light = light * (1.0 - cover) + vec3(0.06, 0.055, 0.05) * cover;
    }
    if (fracture > 0.0 && d > -0.01 && d < frame_width + 0.02) {
        // Cracks only in the frame's rail; they glow slowly, a little brighter for more Fracture.
        float rail = smoothstep(-0.01, 0.02, d) * smoothstep(frame_width + 0.02, frame_width - 0.03, d);
        float pulse = 0.75 + 0.25 * sin(t * 1.3 + seed * 5.0);
        float level = min(fracture, 2.0);
        light += crack_tone.rgb * (crack.r * 2.2 + crack.g * 0.6) * rail * pulse * (0.7 + 0.3 * level);
    }
    // Below the glow's threshold: no glow from the flames spreads over the cards.
    // The flames cover what lies under them instead of adding to it, so floor and flame together stay below it as well.
    vec3 shown = min(light * outside, vec3(0.92));
    ALBEDO = shown;
    ALPHA = max(cover * outside, clamp(max(shown.r, max(shown.g, shown.b)) / 0.92, 0.0, 1.0));
}
