// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
uniform sampler2D minerals : repeat_enable, filter_linear_mipmap;
uniform float lining : hint_range(0,1) = 0.;
varying vec3 p;
void vertex() { p=VERTEX; }
void fragment() {
    // Oblique cut through tilted ash beds; mapping remains continuous across the breach.
    vec2 cut=vec2(p.x+.28*p.z,p.z+.72*p.y);
    vec3 ore=texture(minerals,cut*.75).rgb;
    vec3 grain=texture(minerals,cut*2.34+vec2(p.y*.42,0.)).rgb;
    float layer=fract(p.y*3.8+.58*p.x-.37*p.z+ore.r*1.48+grain.g*.28);
    float scoria=smoothstep(.52,.76,layer)*(1.-smoothstep(.84,1.,layer))*smoothstep(.21,.68,ore.r);
    float pits=smoothstep(.37,.69,grain.g);
    vec3 stone=mix(vec3(.033,.029,.039),vec3(.135,.126,.141),ore.r*.70+pits*.30);
    stone=mix(stone,vec3(.161,.087,.067),scoria*.68);
    stone*=.70+.3*smoothstep(.035,.15,grain.b);
    float wet=lining*(1.-smoothstep(1.01,1.40,p.y+ore.r*.07));
    float seam=wet*(.18+1.05*(1.-smoothstep(.05,.29,ore.b))+.24*scoria);
    ALBEDO=mix(stone,vec3(.18,.045,.024),wet*.7);
    ROUGHNESS=.92-.26*wet-.12*pits;
    EMISSION=vec3(1.03,.115,.012)*seam;
}
