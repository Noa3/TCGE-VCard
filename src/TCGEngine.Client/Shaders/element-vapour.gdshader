// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded,blend_mix,cull_disabled,depth_draw_never;
uniform float salt=0.;
varying float age;
varying float variation;
void vertex(){
    float id=float(INSTANCE_ID); variation=fract(id*.618+salt);age=fract(TIME*.32+id*.271+salt);
    vec3 pt=MODEL_MATRIX[3].xyz;pt.y+=.08+age*(.54+.24*variation);pt.x+=age*.12+.085*sin(age*5.+id);
    float size=.27+.52*age+.12*variation;
    MODELVIEW_MATRIX=VIEW_MATRIX*mat4(vec4(INV_VIEW_MATRIX[0].xyz*size,0.),vec4(INV_VIEW_MATRIX[1].xyz*size,0.),INV_VIEW_MATRIX[2],vec4(pt,1.));
}
void fragment(){
    vec2 v=UV*2.-1.;float lobes=.12*sin(v.y*6.+variation*13.+age*3.)+.095*cos(v.x*8.-age*4.);
    float fog=1.-smoothstep(.12,.90,length(v*vec2(1.06,.91))+lobes);
    ALBEDO=mix(vec3(.36,.48,.51),vec3(.88,.91,.85),age*.65+UV.y*.3);ALPHA=fog*.47*smoothstep(0.,.14,age)*(1.-smoothstep(.47,1.,age));
}
