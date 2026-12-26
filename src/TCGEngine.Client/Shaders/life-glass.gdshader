// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type canvas_item;
uniform vec4 tint : source_color = vec4(0.12, 0.5, 0.4, 1.0);
uniform float priority = 0.0;
uniform float pulse = 0.0;
uniform vec4 pulse_color : source_color = vec4(0.9, 0.2, 0.1, 1.0);
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r = length(p);
    float mask = 1.0 - smoothstep(0.975, 1.0, r);
    float glass = sqrt(max(0.0, 1.0 - r*r));
    vec3 normal = normalize(vec3(p, glass));
    float light = max(0.0, dot(normal, normalize(vec3(-0.45, -0.7, 0.9))));
    float highlight = pow(light, 22.0);
    float rim = pow(r, 8.0) * 0.22;
    vec3 base = tint.rgb * (0.11 + light * 0.32 + rim * (1.0 + priority));
    base += vec3(0.45, 0.7, 0.7) * highlight * 0.3;
    base = mix(base, pulse_color.rgb * 0.45, pulse * 0.7);
    COLOR = vec4(base, mask);
}
