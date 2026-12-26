// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_opaque;

// The owner's "face down" mark on a VCard back: a dark pill with an eye in the seat colour, drawn on a small quad
// that lies on the card. Only the owner sees it; the opponent's view of the card has no identity to mark.

uniform vec4 tone : source_color = vec4(0.37, 0.84, 1.0, 1.0);

float box(vec2 p, vec2 b, float r) {
    vec2 q = abs(p) - b + r;
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
}

void fragment() {
    vec2 p = (UV - 0.5) * vec2(2.07, 1.0);           // the quad is about twice as wide as deep
    float pill = box(p, vec2(1.0, 0.48), 0.46);
    float aa = fwidth(pill) * 1.5;
    float inside = 1.0 - smoothstep(-aa, aa, pill);
    float rim = 1.0 - smoothstep(0.0, aa * 2.0, abs(pill + 0.04));
    // The eye: two arcs meeting at the corners, a round iris and a dark pupil.
    vec2 e = p / vec2(0.62, 0.30);
    float lids = abs(e.y) - (1.0 - e.x * e.x) * 0.95;
    float eye_outline = (1.0 - smoothstep(0.0, 0.16, abs(lids))) * step(abs(e.x), 1.0);
    float iris = 1.0 - smoothstep(0.17, 0.2, length(p));
    float pupil = 1.0 - smoothstep(0.07, 0.09, length(p));
    vec3 colour = vec3(0.02, 0.05, 0.09);
    colour = mix(colour, tone.rgb, max(rim * 0.9, eye_outline));
    colour = mix(colour, tone.rgb, iris);
    colour = mix(colour, vec3(0.02, 0.05, 0.09), pupil);
    ALBEDO = colour;
    ALPHA = inside * 0.92;
}
