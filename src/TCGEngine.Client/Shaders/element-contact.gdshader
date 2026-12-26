// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode cull_disabled;
// This narrow patch has two banks, a stationary product, and waves travelling IN from both sides.
uniform int plus_kind=2;
uniform int minus_kind=4;
uniform int recipe=1;
uniform float seed=0.0;
uniform float travel=1.0;
uniform float solidified=1.0;
uniform float half_length=3.0;
varying vec2 p;
float hash21(vec2 x){return fract(sin(dot(x,vec2(37.173,93.741)))*18563.37);}
float grit(vec2 x){vec2 c=floor(x),f=fract(x); f=f*f*(3.0-2.0*f);return mix(mix(hash21(c),hash21(c+vec2(1,0)),f.x),mix(hash21(c+vec2(0,1)),hash21(c+vec2(1)),f.x),f.y);}
float spine(float s){return .10*sin(s*2.1+seed)+.065*sin(s*4.6-seed*.4);}
vec3 bank(int k,float g,float ripple){
    if(k==2) return mix(vec3(.010,.098,.125),vec3(.14,.52,.49),g*.58+ripple*.40);
    if(k==4) return mix(vec3(.17,.028,.009),vec3(1.12,.31,.022),g*.38+ripple*.61);
    if(k==3) return mix(vec3(.041,.027,.044),vec3(.13,.21,.105),g*.7+ripple*.23);
    if(k==5) return mix(vec3(.035,.071,.022),vec3(.19,.29,.068),g*.7+ripple*.24);
    if(k==7) return mix(vec3(.26,.47,.54),vec3(.75,.87,.86),g*.64+ripple*.30);
    if(k==6) return mix(vec3(.055,.055,.064),vec3(.28,.26,.25),g*.7+ripple*.22);
    return mix(vec3(.16,.14,.053),vec3(.45,.40,.13),g*.69+ripple*.20);
}
void vertex(){p=VERTEX.xz; float core=1.0-smoothstep(.07,.30,abs(p.x-spine(p.y)));VERTEX.y+=.055*core*grit(vec2(p.y*4.6+seed,1.));}
void fragment(){
    vec2 q=p+vec2(seed*.23,seed);float sand=grit(q*9.2), broad=grit(q*2.35);float x=p.x-spine(p.y);float d=abs(x);
    float t=TIME*travel;float reach=.48+.19*broad+.048*sin(p.y*1.7+t*.72);
    // Uneven lateral and longitudinal margins instead of a rectangular end cap.
    float end=half_length-abs(p.y); reach*=smoothstep(0.,.63,end); if(d>reach || end<.025) discard;
    float core_width=(.075+.16*broad)*mix(.09,1.,solidified); float rind=1.0-smoothstep(core_width-.035,core_width+.024,d);
    float run=.5+.5*cos(d*18.0+t*1.3+broad*3.6); float wash=smoothstep(.55,.98,run)*(1.-smoothstep(.22,.72,d));
    int k=x>0.?plus_kind:minus_kind; vec3 c=bank(k,broad,wash);vec3 product;float inclusion=0.;
    if(recipe==1 || recipe==7 || recipe==8){
        float facet=grit(floor(vec2((x+.06*sin(q.y*6.))*9.,q.y*6.7)));
        product=mix(vec3(.029,.033,.037),vec3(.16,.173,.164),facet*.84+sand*.16);
        if(recipe==8) product=mix(product,vec3(.015,.065,.070),.52);
        if(recipe==7) product+=vec3(.15,.093,.012)*smoothstep(.65,.84,sand);
        inclusion=smoothstep(.77,.91,sand)*smoothstep(.30,.52,broad);
    }else if(recipe==2 || recipe==5 || recipe==6){
        float roots=1.-smoothstep(.045,.15,abs(sin(q.y*6.7+x*10.+1.7*sin(q.y*1.8))));
        product=mix(vec3(.055,.046,.025),vec3(.19,.27,.077),.57*broad+.35*roots);
        if(recipe==2) product=mix(product,vec3(.048,.20,.19),.4*(1.-roots));
    }else if(recipe==3){product=mix(vec3(.018,.014,.013),vec3(.11,.067,.037),sand);inclusion=.82*smoothstep(.71,.92,sand);}
    else if(recipe==9 || recipe==10){float crack=smoothstep(.85,.98,abs(sin(q.y*5.1+sin(x*9.+q.y*1.7)))); product=mix(vec3(.52,.74,.76),vec3(.11,.28,.34),crack*.81+.14*sand);}
    else {product=mix(vec3(.15,.106,.063),vec3(.48,.38,.21),sand);if(recipe==11)product=mix(product,vec3(.15,.15,.16),.66);}
    float lip=(1.-smoothstep(.013,.067,abs(d-core_width-.025)))*wash;
    if(k==2) c+=vec3(.35,.49,.44)*lip;
    ALBEDO=mix(c*(.79+.29*sand),product,rind); EMISSION=vec3(.63,.106,.012)*((k==4 ? wash*.38*(1.-rind):0.)+inclusion*rind);
    ROUGHNESS=mix((k==2 || k==4)?.42:.81,recipe==8?.24:.88,rind);
}
