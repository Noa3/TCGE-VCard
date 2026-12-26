// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type canvas_item;
render_mode unshaded;

uniform vec3 ink_centre = vec3(0.018,0.053,0.067);
uniform vec3 ink_rim = vec3(0.031,0.094,0.107);
uniform float line_strength = 1.0;

// A still ink wash around the table; no screen-texture fetch, blur pass or private scene data.
void fragment() {
    vec2 aspect = vec2(SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x, 1.0);
    vec2 position = (UV - vec2(0.5)) * aspect;
    float edge = smoothstep(0.18, 0.93, length(position));
    vec2 margin = min(UV, 1.0 - UV) * aspect;
    float cut = margin.x + margin.y;
    float aa = max(fwidth(cut), 0.0006);
    float lozenge = 1.0 - smoothstep(0.00055, 0.00055 + aa, abs(cut - 0.205));
    float inset = 1.0 - smoothstep(0.00045, 0.00045 + aa, abs(cut - 0.221));
    float clipped = smoothstep(0.021, 0.06, min(margin.x,margin.y));
    vec3 ink = mix(ink_centre, ink_rim, edge);
    ink = mix(ink, vec3(0.52,0.42,0.25), (lozenge * 0.56 + inset * 0.23) * clipped * line_strength);
    COLOR = vec4(ink, clamp(COLOR.a - 0.12 + edge * 0.18, 0.0, 1.0));
}
