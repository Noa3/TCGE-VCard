// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode blend_mix, unshaded, depth_draw_never;

// The glass inside a spot's light frame: nearly nothing on an ordinary spot, a field of the frame's colour that is
// strongest at the rim while the spot answers a question (mint) or is chosen (gold).

uniform vec4 tint : source_color = vec4(0.03, 0.10, 0.17, 1.0);
uniform float body = 0.30;                  // cover in the middle
uniform float rim = 0.0;                    // extra light along the edge
uniform float glow = 1.0;

void fragment() {
    vec2 p = abs(UV * 2.0 - 1.0);
    float edge = pow(max(p.x, p.y), 5.0);
    ALBEDO = tint.rgb * glow * (0.55 + 0.75 * edge);
    ALPHA = clamp(body + rim * edge, 0.0, 1.0);
}
