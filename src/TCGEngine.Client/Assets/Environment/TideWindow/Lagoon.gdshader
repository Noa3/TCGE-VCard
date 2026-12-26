// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back;

// Driven by the local presentation clock, not engine TIME: Reduced Motion
// holds the meniscus, reflection ribbons and submerged swimmers in one pose.
uniform float tide_phase = 0.0;
varying vec2 lagoon;

void vertex() {
    lagoon = VERTEX.xz / vec2(1.109, 0.385);
    float shore = 1.0 - smoothstep(0.79, 1.0, length(lagoon));
    VERTEX.y += shore * 0.0022 * sin(lagoon.x * 11.0 + lagoon.y * 4.0 - tide_phase);
}

void fragment() {
    float r = length(lagoon);
    if (r > 1.0) { discard; }
    float ribbon = lagoon.x * 9.0 + 3.4 * lagoon.y + tide_phase;
    float bends = 1.4 * sin(lagoon.y * 4.0 - tide_phase * 0.5);
    float glint = smoothstep(0.82, 0.985, cos(ribbon + bends)) *
        smoothstep(-0.25, 0.85, sin(4.7 * lagoon.y - lagoon.x * 3.5 + tide_phase));
    float edge = smoothstep(0.88, 0.99, r);
    ALBEDO = mix(vec3(0.022, 0.26, 0.34), vec3(0.62, 0.91, 0.87), glint + edge * (1.0-glint) * 0.4);
    ROUGHNESS = 0.24 + 0.10 * (1.0 - glint);
    SPECULAR = 0.42;
    ALPHA = 0.16 + 0.22 * glint + 0.10 * edge;
}
