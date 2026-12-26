// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type canvas_item;

// The lesson's dark veil: everything dims except the lit rectangles of the current step.
// Rectangles arrive in the veil's own pixel space as (x, y, width, height); up to eight of them.
uniform vec4 holes[8];
uniform int hole_count = 0;
uniform vec2 veil_size = vec2(1600.0, 900.0);
uniform vec4 shade : source_color = vec4(0.008, 0.03, 0.07, 0.72);
uniform float softness = 10.0;
uniform float radius = 12.0;

// Signed distance to a rounded rectangle; negative inside.
float rounded_box(vec2 point, vec4 rect, float r) {
	vec2 half_size = rect.zw * 0.5;
	vec2 centre = rect.xy + half_size;
	vec2 q = abs(point - centre) - half_size + vec2(r);
	return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
}

void fragment() {
	vec2 point = UV * veil_size;
	float lit = 0.0;
	for (int i = 0; i < 8; i++) {
		if (i >= hole_count) {
			break;
		}
		float d = rounded_box(point, holes[i], radius);
		lit = max(lit, 1.0 - smoothstep(-softness, 0.0, d));
	}
	COLOR = vec4(shade.rgb, shade.a * (1.0 - lit));
}
