// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// The world beyond the rim uses the same disclosed parcels as the playable court.
// XZ is measured in world metres: zooming or focusing a player does not move the coast.
uniform int country_count = 0;
uniform float country_rim = 7.4;
uniform float country_motion = 0.0;
uniform float country_detail = 1.0;
uniform vec2 country_axis[6];
uniform vec4 country_ink[6];
uniform vec4 country_climate[6];
uniform vec4 country_district[6];
uniform vec4 country_geology[6];

// Two nearest banks; the distance gap goes to zero along their common bisector.
float country_banks(vec2 p, out int first, out int second, out float joint) {
    first=0; second=0; float a=-1.e5, b=-1.e5;
    for(int i=0;i<6;i++) {
        if(i>=country_count) { break; }
        float d=dot(p,country_axis[i]);
        if(d>a){ b=a; second=first; a=d; first=i; } else if(d>b){ b=d; second=i; }
    }
    joint=.5*(1.0-smoothstep(0.0,3.8,a-b));
    return country_count==2 ? max(abs(p.x)-11.4,abs(p.y)-7.4) : a-country_rim;
}

vec2 country_local(vec2 p,int s) {
    vec2 axis=country_axis[s];
    return vec2(dot(p,vec2(axis.y,-axis.x)),dot(p,axis)-country_rim);
}

// Warp the strata around broad drainage basins, with separate rock shelves and alluvial flats.
vec3 country_form(vec2 p,int s) {
    vec2 salt=dgr_key(country_climate[s].z);
    vec2 q=country_local(p,s)*.23 + salt;
    float bend=tlb_noise(q*.63).x;
    float fold=tlb_noise(q*vec2(1.22,.73)+vec2(2.1*bend,-1.3*bend)).x;
    float ledge=smoothstep(.41,.70,fold+.18*bend);
    return vec3(fold,bend,ledge);
}

float country_height(vec2 p,int s) {
    vec3 f=country_form(p,s);
    float dry=1.0-country_ink[s].y;
    return mix(.025,.12+f.z*(.62+1.05*f.x),dry);
}

// A main flow and a tributary in seat-local metres, without tiling the court's fissures.
vec4 country_basalt(vec2 metres, vec3 form, vec2 salt, float clock_s) {
    float run=metres.y;
    float bend=sin(run*.23+salt.y)*1.3+2.9*(tlb_noise(vec2(run*.16,salt.x)).x-.5);
    float channel=metres.x-bend+.16*run;
    float feeder=abs(channel-2.5-max(run,0.)*.38-1.2*sin(run*.35+salt.x));
    float dist=min(abs(channel),feeder*1.8);
    float width=mix(.26,.69,form.x);
    float seam=1.-smoothstep(width*.64,width+.18,dist);
    vec3 scoria=mix(vec3(.025,.020,.025),vec3(.15,.088,.060),form.y*.78+form.z*.22);
    if(country_detail>0.) scoria*=.65+.58*tlb_noise(metres*.85+salt).x;
    float coal=tlb_noise(vec2(channel*1.6,(run-.38*clock_s)*.7)+salt).x;
    vec3 lava=mix(vec3(.36,.042,.013),vec3(1.,.38,.046),smoothstep(.17,.80,coal)*(1.-.55*smoothstep(.08,width,dist)));
    return vec4(mix(scoria,lava,seam),mix(.94,.52,seam));
}

vec4 country_coat(vec2 p,int s,float clock_s) {
    vec3 f=country_form(p,s);
    vec4 ink=country_ink[s],cl=country_climate[s],dg=country_district[s];
    vec2 local=country_local(p,s)*.37;
    // Continue the court's actual colour geography at landscape scale.
    float total=cl.x+dot(ink,vec4(1.0));
    vec2 q=local+dgr_key(cl.z);
    vec2 optics=vec2(0.0);
    vec4 coat=vec4(mix(vec3(.059,.077,.083),vec3(.115,.144,.149),f.x),.89);
    if(total>.01){
        if(ink.w>.998){coat=country_basalt(country_local(p,s),f,dgr_key(cl.z),clock_s);}
        else if(cl.x>.998){coat=shared_forest_floor(q,cl.y,clock_s,country_detail);}
        else {coat=biome_finish(local,ink,cl.x,cl.y,cl.z,clock_s,country_detail,country_geology[s],optics);}
    }
    if(dg.y>0.0 && int(dg.x)!=2){
        coat=mix(coat,district_finish(local,int(dg.x),cl.z,cl.y,0.0,dg.w,clock_s,country_detail),dg.y*.73);
    }
    if(country_geology[s].z>0.0 || int(dg.x)==2){
        vec4 shale=district_finish(local,2,cl.z,cl.y,0.0,0.0,clock_s,country_detail);
        float vein=1.0-smoothstep(.018,.095,abs(f.x-.50));
        float mineral=total<.01 ? .95 : vein*country_geology[s].z;
        coat=mix(coat,shale,mineral);
    }
    coat=district_snow(local,cl.z,cl.y,dg.z,coat);
    // Stronger light on raised edges, with hollows reserved for the richly coloured strata.
    float rim=1.0-smoothstep(.012,.075,abs(f.x+.18*f.y-.58));
    coat.rgb*=.72+.33*f.z+.18*rim;
    return coat;
}
