// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode cull_disabled, diffuse_burley;

// CPU supplies a pausable phase, never TIME. UV.x is authored stiffness inverse;
// rigid bark, moss and blade roots are zero. UV.y offsets individual sprays.
uniform float breeze = 0.0;
void vertex() {
    float weight = UV.x * UV.x;
    float p = breeze + 4.0 * UV.y + dot(VERTEX.xz, vec2(1.8, 2.2));
    VERTEX.x += weight * (0.009 * sin(p) + 0.003 * sin(2.0 * p + UV.y));
    VERTEX.z += weight * 0.006 * cos(p + 0.7);
}
void fragment() {
    ALBEDO = COLOR.rgb;
    ROUGHNESS = 0.92;
    SPECULAR = 0.22;
}
