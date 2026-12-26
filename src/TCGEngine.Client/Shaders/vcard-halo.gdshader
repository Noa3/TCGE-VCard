// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;

// The soft glow round each light stick (a second MultiMesh with the audience's own transforms and data, one square each):
// it swings with the stick (vcard-crowd.gdshaderinc) and faces the camera.

#include "res://Shaders/vcard-crowd.gdshaderinc"

uniform vec3 tip = vec3(0.205, 1.68, 0.14);

varying vec3 tone;

void vertex() {
    Fan fan = crowd_fan(INSTANCE_CUSTOM, MODEL_MATRIX[3].xyz, TIME * motion);
    vec3 p = tip;
    float lifted = p.y - 0.98;
    p.x += lifted * fan.sway * 0.75;
    p.z += lifted * fan.fore;
    p.x += p.y * fan.lean;
    p.y += fan.hop;
    vec4 centre = MODELVIEW_MATRIX * vec4(p, 1.0);
    POSITION = PROJECTION_MATRIX * (centre + vec4(VERTEX.xy * (1.0 + 0.5 * fan.cheer) * (1.0 - fan.gone), 0.0, 0.0));
    tone = fan.stick * (0.55 + 0.45 * fan.eager + fan.cheer) * mix(0.12, 1.0, exp(-max(fan.off - 0.9, 0.0) * 0.19));
}

void fragment() {
    float d = length(UV - 0.5) * 2.0;
    ALBEDO = tone * pow(max(1.0 - d, 0.0), 2.4) * 0.40;
}
