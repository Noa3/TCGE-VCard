// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled;
uniform vec4 tint : source_color;
varying float shimmer;
void vertex() {
    float seed = float(INSTANCE_ID)*2.39996;
    float phase = TIME*(.54+.11*sin(seed))+seed;
    shimmer = pow(.5+.5*cos(phase), 3.0);
    vec3 drift = vec3(.31*sin(phase),.38*sin(phase*1.4),.24*cos(phase*.7));
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0],INV_VIEW_MATRIX[1],INV_VIEW_MATRIX[2],MODEL_MATRIX[3]+vec4(drift,0.0));
}
void fragment() {
    float d = length(UV-.5)*2.0;
    ALBEDO = tint.rgb*1.8;
    ALPHA = shimmer*pow(max(0.0,1.0-d),2.1);
}
