// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never;

uniform float tide_phase = 0.0;
varying vec2 metres;

void vertex() {
    metres = VERTEX.xz;
}

void fragment() {
    vec2 p = metres / vec2(2.30, 1.725);
    float a = atan(p.y, p.x + 0.000001);
    float coast = 0.954 + 0.022*cos(3.0*a+0.6) + 0.016*sin(5.0*a) + 0.008*cos(8.0*a);
    float margin = coast - length(p);
    if (margin < 0.0) discard;
    float wave = sin(12.0*metres.y + 2.4*metres.x + 1.6*sin(3.3*metres.x + tide_phase) - 2.0*tide_phase);
    float cross_wave = sin(6.0*metres.x - 4.5*metres.y + tide_phase);
    float glint = smoothstep(0.89, 0.995, wave) * smoothstep(0.1, 0.87, cross_wave);
    float grazing = pow(1.0-clamp(dot(NORMAL, VIEW),0.0,1.0), 3.0);
    ALBEDO = mix(vec3(0.015, 0.16, 0.20), vec3(0.23, 0.56, 0.57), glint);
    ROUGHNESS = 0.36;
    SPECULAR = 0.22;
    ALPHA = smoothstep(0.02, 0.44, margin) * (0.12 + 0.11*grazing + 0.19*glint);
}
