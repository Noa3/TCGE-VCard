// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// How the VCard floor answers: rings that run outward from a landed card, and the light under the pointer. Both are shown
// by the floor's hexagons, one by one, wherever the deck has room for them - also where the baked light mask leaves them
// dark. Rings and trail points are told once with the time they began (VCardStage3D.Answers); `clock` does the rest.

const int RINGS = 8;
const int COINS = 6;
const float HEX = 0.235;                        // pitch of the floor's hexagons (the art tools' VCardStage/textures.py)

uniform float clock = 0.0;
uniform float answering = 0.0;                  // 0 while there is nothing to show: the whole part is skipped
uniform vec4 ring_at[8];                        // x, z, start on the clock, table units a second
uniform vec4 ring_look[8];                      // colour (linear) times strength, reach
uniform vec4 coin_at[6];                        // a thrown coin over the deck: x, z, light, radius of its light
uniform vec4 coin_look[6];                      // its colour (linear)
uniform vec4 pointer = vec4(0.0);               // x, z, light, light on the spot below
uniform vec4 pointer_spot = vec4(0.0);          // the spot under the pointer that can be chosen: middle and half size
uniform vec4 pointer_tone : source_color = vec4(0.37, 0.84, 1.0, 1.0);
uniform float trail_fade = 0.5;
uniform vec4 trail_0 = vec4(0.0);               // the way behind it, newest first: x, z, when, 0 for a gap
uniform vec4 trail_1 = vec4(0.0);
uniform vec4 trail_2 = vec4(0.0);
uniform vec4 trail_3 = vec4(0.0);
uniform vec4 trail_4 = vec4(0.0);
uniform vec4 trail_5 = vec4(0.0);
uniform vec4 trail_6 = vec4(0.0);
uniform vec4 trail_7 = vec4(0.0);

// The hexagon a point lies in: its middle (xy), the distance from its edge (z) and a random number of its own (w).
vec4 hexagon(vec2 p) {
    vec2 size = vec2(HEX, HEX * 1.7320508);
    vec2 a = p - floor(p / size + 0.5) * size;
    vec2 b = p - (floor(p / size) + 0.5) * size;
    vec2 local = dot(a, a) < dot(b, b) ? a : b;
    vec2 q = abs(local);
    vec2 middle = p - local;
    float own = fract(sin(dot(floor(middle * 100.0 + 0.5), vec2(12.9898, 78.233))) * 43758.5453);
    return vec4(middle, HEX * 0.5 - max(q.x, q.x * 0.5 + q.y * 0.8660254), own);
}

float trail_part(vec2 p, vec4 newer, vec4 older) {
    if (older.w < 0.5) return 0.0;
    vec2 way = newer.xy - older.xy;
    float h = clamp(dot(p - older.xy, way) / max(dot(way, way), 1e-5), 0.0, 1.0);
    float left = clamp(1.0 - (clock - mix(older.z, newer.z, h)) / trail_fade, 0.0, 1.0);
    return smoothstep(0.30 + 0.35 * left, 0.0, distance(p, older.xy + way * h)) * left * left;
}

// The light of the answers at a point of the deck. `calm` is 1 where cards lie: there they run on, but only as a hint.
// `texel` is the size of a pixel on the deck, taken outside any branch.
vec3 floor_answers(vec2 p, float calm, float texel) {
    vec4 cell = hexagon(p);
    float soft = max(texel * 0.7, 0.002);
    float lens = smoothstep(0.014 - soft, 0.014 + soft, cell.z) * (0.62 + 0.38 * smoothstep(0.0, HEX * 0.5, cell.z));
    vec3 lit = vec3(0.0), under = vec3(0.0);

    for (int i = 0; i < RINGS; i++) {
        float age = clock - ring_at[i].z;
        float radius = age * ring_at[i].w, reach = ring_look[i].w;
        if (age < 0.0 || radius >= reach) continue;
        float thick = 0.15 + 0.020 * reach;
        float fade = pow(1.0 - radius / reach, 0.85) * smoothstep(0.0, 0.35, radius);
        // Every lamp answers a touch early or late, and the lamps the front has passed die away behind it.
        float off = distance(cell.xy, ring_at[i].xy) - radius + (cell.w - 0.5) * 0.24;
        float front = exp(-off * off / (thick * thick));
        float tail = off < 0.0 ? 0.26 * exp(off / (thick * 2.4)) * (0.4 + 0.6 * cell.w) : 0.0;
        lit += mix(ring_look[i].rgb, vec3(max(ring_look[i].r, max(ring_look[i].g, ring_look[i].b))), 0.35 * front) * (2.1 * front + tail) * fade;
        float near = distance(p, ring_at[i].xy) - radius;
        under += ring_look[i].rgb * exp(-near * near / (thick * thick * 2.0)) * fade;
    }

    // The hexagons under a coin light up: a wide faint patch while it is high, a small bright one where it comes down.
    vec3 coins = vec3(0.0);
    for (int i = 0; i < COINS; i++) {
        if (coin_at[i].z <= 0.0) continue;
        float away = (distance(cell.xy, coin_at[i].xy) + (cell.w - 0.5) * 0.28) / max(coin_at[i].w, 0.1);
        float patch_light = 1.0 - smoothstep(0.30, 1.0, away);
        coins = max(coins, coin_look[i].rgb * patch_light * patch_light * coin_at[i].z);
    }

    float touch = pointer.z * smoothstep(1.02, 0.10, distance(cell.xy, pointer.xy) + (cell.w - 0.5) * 0.30);
    if (pointer.z > 0.0 && trail_0.w > 0.5) touch = max(touch, 0.8 * pointer.z * trail_part(cell.xy, vec4(pointer.xy, clock, 1.0), trail_0));
    touch = max(touch, 0.8 * trail_part(cell.xy, trail_0, trail_1));
    touch = max(touch, 0.8 * trail_part(cell.xy, trail_1, trail_2));
    touch = max(touch, 0.8 * trail_part(cell.xy, trail_2, trail_3));
    touch = max(touch, 0.8 * trail_part(cell.xy, trail_3, trail_4));
    touch = max(touch, 0.8 * trail_part(cell.xy, trail_4, trail_5));
    touch = max(touch, 0.8 * trail_part(cell.xy, trail_5, trail_6));
    touch = max(touch, 0.8 * trail_part(cell.xy, trail_6, trail_7));
    vec2 beside = max(abs(cell.xy - pointer_spot.xy) - pointer_spot.zw, 0.0);
    float spot = pointer.w * smoothstep(0.85, 0.0, length(beside) + (cell.w - 0.5) * 0.2);
    vec3 hand = pointer_tone.rgb * (0.95 * touch * touch + 1.25 * spot);

    return (min(lit, vec3(2.4)) + coins * 1.5) * lens * mix(1.0, 0.34, calm) + under * mix(0.10, 0.04, calm)
         + hand * lens * mix(1.0, 0.45, calm * (1.0 - pointer.w));
}
