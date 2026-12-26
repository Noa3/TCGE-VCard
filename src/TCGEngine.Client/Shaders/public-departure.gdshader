// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;

// Project-original dissolving ground sigil. No face texture or card identity is sampled.
uniform vec4 tint : source_color = vec4(0.8, 0.69, 0.47, 1.0);
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float style = 0.0;

void fragment() {
    vec2 p = (UV - vec2(0.5)) * 2.0;
    float angle = atan(p.y, p.x);
    float radius = length(p);
    if (style > 0.5) {
        float sides = style > 1.5 ? 4.0 : 6.0;
        float sector = 6.2831853 / sides;
        radius *= cos(floor(0.5 + angle / sector) * sector - angle);
    }
    float edge = mix(0.83, 0.28, progress);
    float ring = 1.0 - smoothstep(0.014, 0.04, abs(radius - edge));
    float breaks = smoothstep(0.10, 0.17, abs(sin(angle * (style > 1.5 ? 2.0 : 3.0))));
    float echo = (1.0 - smoothstep(0.008, 0.025, abs(radius - edge * 1.13))) * 0.32;
    float fade = pow(1.0 - progress, 1.4);
    // Burn only an anonymous trace. A public departure is not proof of destruction.
    vec2 cell = floor(p * 33.0);
    float ash = fract(sin(dot(cell,vec2(13.71,81.37))) * 16341.31);
    float front = edge - radius + .145 * (ash-.5);
    float cinder = (1.0-smoothstep(.012,.062,abs(front)))*smoothstep(.36,.89,ash);
    ALBEDO = mix(tint.rgb, vec3(1.0,.44,.12), cinder);
    EMISSION = ALBEDO * (.65 + cinder);
    ALPHA = max(max(ring * breaks, echo), cinder) * fade * 0.85;
}
