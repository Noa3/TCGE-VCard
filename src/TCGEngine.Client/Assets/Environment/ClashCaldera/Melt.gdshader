// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
uniform sampler2D minerals : repeat_enable, filter_linear_mipmap;
uniform float cycle = 0.;
varying vec3 p;
void vertex() { p=VERTEX; }
void fragment() {
    // At a fixed texture feature, increasing cycle decreases Z: advection toward the board.
    float run=smoothstep(-1.25,-.97,-p.z);
    vec2 uv=vec2(mix(p.x*1.68,UV.x*.57,run),-p.z*.69-cycle);
    vec2 warp=texture(minerals,uv+vec2(.31,.73)).rg-.5;
    vec3 field=texture(minerals,uv+warp*.24).rgb;
    vec3 skin=texture(minerals,uv*2.+warp*.45+vec2(.19,.53)).rgb;
    float bank=run*smoothstep(.27,.51,abs(UV.x-.5));
    // Broad sheets of incandescent melt carry clinker islands; not a luminous wire grid.
    float chill=.32*field.b+.68*field.r+.27*skin.g+bank*.32;
    float crust=smoothstep(.57,.79,chill);
    float heat=(1.-crust)*(.50+.50*(1.-smoothstep(.01,.53,field.b)));
    vec3 coal=mix(vec3(.038,.018,.023),vec3(.21,.052,.023),skin.g);
    ALBEDO=mix(vec3(.68,.16,.017),coal,crust);
    EMISSION=heat*mix(vec3(1.65,.145,.009),vec3(2.15,.84,.09),heat*heat);
    ROUGHNESS=mix(.46,.89,crust);
}
