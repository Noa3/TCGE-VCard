// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// What the VCard stage's shaders know about the music (VCardStage3D.Beat sets it once a frame, StageRhythm works it out).
// Without music `beat.y` is 0, `mood` and `show` hold their calm values, and every shader moves as it does without them.

#ifndef VCARD_BEAT
#define VCARD_BEAT

uniform vec4 beat = vec4(0.0);                  // x beats, folded at 64, y how far the music leads (0..1), z bass, w energy
uniform vec4 mood = vec4(1.0, 0.0, 0.0, 0.0);   // x light sticks that are on, y bounce, z swing, w other colours
uniform vec4 show = vec4(1.0, 1.0, 0.0, 0.0);   // x beams, y light in the house, z lights on the live stages, w both halves
uniform vec4 finale = vec4(0.0);                // the winner's colour (linear) and how far it has taken over

float beat_hash(float n) { return fract(sin(n * 12.9898) * 43758.5453); }

// The show's own colours beside the two seats' (linear).
vec3 show_colour(float pick) {
    if (pick < 0.25) return vec3(0.36, 0.16, 1.0);
    if (pick < 0.50) return vec3(1.0, 0.52, 0.12);
    if (pick < 0.75) return vec3(0.20, 0.87, 0.62);
    return vec3(0.95, 0.24, 0.86);
}

// A light that runs round the rail once a bar: from the emblem's end along both long sides, to meet behind the World.
float rail_run(vec2 p, vec2 half_size) {
    float way = abs(atan(p.y / half_size.y, p.x / half_size.x)) / PI;
    float head = fract(beat.x * 0.25) * 1.3;
    float behind = head - way;
    return beat.y * step(0.0, behind) * exp(-behind * 8.0) * (1.0 - smoothstep(1.0, 1.3, head));
}

// A level per bar of light, 0..1: the bass stands at `place` 0 and thins out towards 1, the rest dances with the energy.
float bar_level(float bar, float place) {
    float dance = abs(sin(bar * 0.37 + beat.x * PI * 0.5) * sin(bar * 0.113 + 1.1 - beat.x * PI * 0.25));
    return clamp(0.08 + 0.72 * beat.z * exp(-place * 3.2) + beat.w * (0.16 + 0.62 * dance), 0.06, 1.0);
}

#endif
