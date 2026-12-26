// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// How a moving head of the VCard light rig turns. The lamp (vcard-head) and its beam (vcard-beam) call the same function
// with the same instance data, so light and lamp point the same way without any work on the processor.
// custom: r clock offset, g speed, b resting pan (0..1 = -1..1 radians), a 1 for the near half, 0 for the far one.

// Without music each head wanders on its own clock. With music all of them take a new pose at the start of every bar, as
// one formation, and in a combat they lean inwards to the two live stages (the floor shows where their light falls).
#include "res://Shaders/vcard-beat.gdshaderinc"

const float FORMATIONS[16] = { 0.0, 2.0, 1.0, 3.0, 0.0, 1.0, 2.0, 3.0, 0.0, 3.0, 1.0, 2.0, 0.0, 2.0, 3.0, 1.0 };

// Tilt outwards and pan of a head in a bar's formation; every one of them points away from the deck.
vec2 bar_pose(int bar, vec4 custom) {
    float place = custom.b * 2.0 - 1.0;
    float formation = FORMATIONS[(bar + 16) % 16];
    if (formation < 0.5) return vec2(1.16, place * 1.5);            // opened like a fan
    if (formation < 1.5) return vec2(0.62, 0.0);                    // steep and parallel
    if (formation < 2.5) return vec2(1.02, -place * 1.3);           // crossed
    return vec2(0.92 + 0.62 * place, 0.42 * (custom.a * 2.0 - 1.0)); // a staircase
}

mat3 head_turn(vec4 custom, float t) {
    float phase = custom.r * 6.2831853;
    float speed = 0.22 + 0.30 * custom.g;
    vec2 pose = vec2(0.98 + 0.30 * sin(t * speed + phase), (custom.b * 2.0 - 1.0) + 0.55 * sin(t * speed * 0.73 + phase * 1.7));
    int bar = int(floor(beat.x * 0.25));
    float turned = smoothstep(0.0, 1.5, fract(beat.x * 0.25) * 4.0 - custom.r * 0.25);
    pose = mix(pose, mix(bar_pose(bar - 1, custom), bar_pose(bar, custom), turned), beat.y);
    pose = mix(pose, vec2(-1.42, 0.0), show.z);
    float ct = cos(pose.x), st = sin(pose.x), cp = cos(pose.y), sp = sin(pose.y);
    // First lean the light (+y) outwards (+x), then turn it round the upright axis.
    mat3 lean = mat3(vec3(ct, -st, 0.0), vec3(st, ct, 0.0), vec3(0.0, 0.0, 1.0));
    mat3 turn = mat3(vec3(cp, 0.0, -sp), vec3(0.0, 1.0, 0.0), vec3(sp, 0.0, cp));
    return turn * lean;
}
