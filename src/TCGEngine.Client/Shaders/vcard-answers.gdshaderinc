// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// How the VCard floor answers: rings that run outward from a landed card, and the water the pointer stirs. Both are shown
// by the floor's hexagons, one by one, wherever the deck has room for them - also where the baked light mask leaves them
// dark. Rings are told once with the time they began (VCardStage3D.Answers); `clock` does the rest. The water is a small
// picture of height and slope (StageWater): crests light their lamps, troughs leave them dark, the near half in the
// viewer's colour and the far half in the opponent's.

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
uniform vec4 pointer_tone : source_color = vec4(0.37, 0.84, 1.0, 1.0);   // the viewer's colour
uniform vec4 far_tone : source_color = vec4(1.0, 0.37, 0.58, 1.0);       // the opponent's
uniform sampler2D water_map : filter_linear, repeat_disable;             // r height, g and b slope, 0.5 is level
uniform vec2 water_half = vec2(8.9, 6.7);
uniform float water = 0.0;                      // 0 while the water sleeps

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

// The water's light on one lamp, in the colour of the half it lies in.
// Sampled at the lamp's middle without derivatives, so it may be read inside a branch.
vec3 water_light(vec4 cell, vec3 world_tint, float world_share) {
    vec4 field = textureLod(water_map, cell.xy / (water_half * 2.0) + 0.5, 0.0);
    float height = (field.r - 0.50196) * 2.0;
    vec2 slope = (field.gb - 0.50196) * 2.0;
    float tilt = length(slope) * (0.75 + 0.5 * cell.w);
    float facing = max(-slope.y, 0.0);
    float crest = max(height, 0.0);
    // Crests carry the light and the flanks facing the viewer a glint: rings read as bright and dark bands that run on,
    // not as one lit band where the water moves.
    float ridge = smoothstep(0.05, 0.30, crest);
    float glint = smoothstep(0.12, 0.55, facing) * smoothstep(-0.05, 0.05, height);
    float light = 2.2 * ridge * ridge * (0.6 + 0.4 * min(tilt * 3.0, 1.0)) + 0.8 * glint;
    // A soft knee and a cap on the brightest channel: the strongest wave keeps its side's colour instead of going white.
    light = 1.45 * (1.0 - exp(-0.95 * light));
    vec3 seat = mix(far_tone.rgb, pointer_tone.rgb, smoothstep(-0.30, 0.30, cell.y));
    vec3 tint = mix(seat, world_tint, world_share) * light;
    return tint / max(1.0, max(tint.r, max(tint.g, tint.b)) / 1.05) * water;
}

// The light of the answers at a point of the deck. `calm` is 1 where cards lie: there they run on, but only as a hint.
// `texel` is the size of a pixel on the deck, taken outside any branch. Under a World the water takes some of
// `world_tint` (by `world_share`), the halves keep their colours.
vec3 floor_answers(vec2 p, float calm, float texel, vec3 world_tint, float world_share) {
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

    vec3 waves = water > 0.0 ? water_light(cell, world_tint, world_share) : vec3(0.0);
    // The spot under the pointer that answers the open question stays clearly lit, whatever the water does.
    vec2 beside = max(abs(cell.xy - pointer_spot.xy) - pointer_spot.zw, 0.0);
    float spot = pointer.w * smoothstep(0.85, 0.0, length(beside) + (cell.w - 0.5) * 0.2);
    vec3 hand = pointer_tone.rgb * 1.25 * spot;

    return (min(lit, vec3(2.4)) + coins * 1.5) * lens * mix(1.0, 0.34, calm) + under * mix(0.10, 0.04, calm)
         + waves * lens * mix(1.0, 0.22, calm)
         + hand * lens * mix(1.0, 0.45, calm * (1.0 - pointer.w));
}
