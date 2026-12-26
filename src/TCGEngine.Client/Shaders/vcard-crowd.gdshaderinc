// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// How one figure of the VCard audience moves; the figure (vcard-audience) and the glow of its stick (vcard-halo) ask the
// same function, so the glow stays on the stick. Without music everybody waves in a slow wave of their own. With music
// they bounce on the beat and swing their sticks at half time - a full swing takes two beats - row behind row, each a
// little late. custom: r, g, b the stick's colour (sRGB), a the figure's own number.
#include "res://Shaders/vcard-beat.gdshaderinc"
#include "res://Shaders/vcard-world.gdshaderinc"

// Where the World's surroundings stand the audience steps aside: x, z, radius; `world_clear_on` how far they have.
uniform vec4 world_clear[8];
uniform float world_clear_on = 0.0;

uniform vec2 deck_half = vec2(8.9, 6.7);
uniform float motion = 1.0;
uniform float near_turn = 1.0;
uniform float cheer_near = 0.0;
uniform float cheer_far = 0.0;

struct Fan {
    float sway;     // sideways, per unit of height above the shoulders
    float fore;     // the same towards the stage
    float lean;     // of the whole body
    float hop;
    float eager;
    float cheer;
    float off;      // distance from the deck
    vec3 stick;     // linear; black when the stick is off
    float gone;     // 1 where the World's surroundings stand
    vec3 house;     // the World's light on the figure's front
};

Fan crowd_fan(vec4 custom, vec3 foot, float t) {
    Fan fan;
    float near = smoothstep(-0.6, 0.6, foot.z);
    fan.cheer = mix(cheer_far, cheer_near, near);
    fan.eager = mix(0.55, 1.0, max(mix(1.0 - near_turn, near_turn, near), show.w));
    fan.off = length(max(abs(foot.xz) - deck_half, 0.0));
    float phase = custom.a * 6.2831853;

    float slow = t * 2.6 + foot.z * 0.55 + foot.x * 0.25 + phase * 0.22;
    float calm_sway = sin(slow) * (0.30 + 0.25 * fan.eager) + 0.25 * sin(phase * 3.0);
    float calm_hop = abs(sin(t * 7.0 + phase * 0.6)) * fan.cheer * 0.42 + max(sin(slow * 2.0), 0.0) * 0.035 * fan.eager * motion;

    float own = beat.x - fan.off * 0.085 - fract(custom.a * 7.31) * 0.17;
    float swing = cos(PI * own);
    float jump = fract(own); jump = 4.0 * jump * (1.0 - jump);
    float beat_sway = swing * (1.3 - 0.3 * swing * swing) * (0.36 + 0.26 * fan.eager) * mood.z + 0.12 * sin(phase * 3.0);
    float beat_hop = jump * ((0.045 + 0.085 * fan.eager) * mood.y + 0.40 * fan.cheer);

    fan.sway = mix(calm_sway, beat_sway, beat.y);
    fan.fore = mix(0.18 * cos(slow * 0.5 + phase), 0.10 + 0.10 * jump, beat.y);
    fan.lean = mix(0.05 * sin(slow * 0.5), 0.045 * swing * mood.z, beat.y);
    fan.hop = mix(calm_hop, beat_hop, beat.y);

    float number = fract(custom.a * 3.77);
    vec3 tone = pow(custom.rgb, vec3(2.2));
    tone = mix(tone, show_colour(fract(custom.a * 23.7)), step(fract(custom.a * 11.3), mood.w * 0.55));
    tone = mix(tone, finale.rgb, finale.a);
    World w = world_at(foot.xz);
    tone = mix(tone, world_pick(w, fract(custom.a * 5.13)), w.strength * 0.88);
    fan.hop += w.crest * 0.55;
    // With a World a third of the sticks go out and the rest glow a little lower: the deck stays the brightest place.
    float lit = mix(1.0, step(fract(custom.a * 13.7), 0.66) * 0.7, w.strength);
    fan.stick = tone * smoothstep(number - 0.02, number + 0.02, mood.x * 1.04) * world_level() * lit + w.c * w.crest * 0.8;
    fan.house = w.a * w.strength * 0.5;
    fan.gone = 0.0;
    for (int i = 0; i < 8; i++) {
        vec4 c = world_clear[i];
        fan.gone = max(fan.gone, (1.0 - smoothstep(c.z * 0.85, c.z, distance(foot.xz, c.xy))) * step(0.01, c.z));
    }
    fan.gone *= world_clear_on;
    return fan;
}
