// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

#ifndef TCG_SHARED_GROUND_FINISH_INCLUDED
#define TCG_SHARED_GROUND_FINISH_INCLUDED
// Seat-local metres. The caller owns disclosure, parcel coverage, clock and snow.
// Returns linear albedo + roughness, like biome_finish. No displacement or new draws.
vec4 shared_forest_floor(vec2 q, float life, float clock_s, float lod) {
    float vitality = .5 + .5*life;
    float hollow = tlb_noise(q*.72).x;
    float loam = tlb_noise(q*2.1 + vec2(hollow, -hollow)).x;
    float moss = smoothstep(.35,.69,.70*hollow + .30*loam + .10*(vitality-.5));
    vec3 soil = mix(vec3(.024,.014,.008),vec3(.134,.068,.027),loam);
    vec3 velvet = mix(vec3(.018,.043,.012),vec3(.082,.151,.030),loam*.64 + vitality*.36);
    vec3 colour = mix(soil,velvet,moss);

    // A side root peels off the main root and fades into the soil; neither moves with the grass.
    float lay = q.x*.46 + q.y*.17 + .40*sin(q.y*1.17) + .53*hollow;
    float axis = fract(lay+.5)-.5;
    float fork = smoothstep(-.65,.90,sin(q.y*1.49 + floor(lay+.5)));
    float bark = max(1.0-smoothstep(.012,.040,abs(axis)),
        (1.0-smoothstep(.007,.026,abs(axis-.19*fork)))*(1.0-fork));
    colour = mix(colour,mix(vec3(.112,.056,.029),vec3(.214,.122,.061),loam),bark*(.96-.5*moss));

    if (lod > 0.0) {
        // Break the broad moss banks with humus granules and small lichen pillows.
        float duff = tlb_noise(q*10.7 + vec2(loam,hollow)*1.7).x;
        float grit = tlb_noise(q*20.2).x;
        colour *= .64 + .51*duff + .21*grit;
        colour += vec3(.017,.021,.007)*moss*smoothstep(.62,.82,duff);
        // Sparse curled leaves. Each fits inside its jittered cell; change hue at the folded midrib.
        vec2 scatter = q*1.84 + vec2(.31*q.y,.28*hollow);
        float pick = tlb_hash(floor(scatter));
        vec2 leaf = fract(scatter)-.5 - .32*(fract(vec2(13.3,21.7)*pick)-.5);
        vec2 axis_leaf = vec2(cos(6.28*pick),sin(6.28*pick));
        vec2 uv = vec2(dot(leaf,axis_leaf),dot(leaf,vec2(-axis_leaf.y,axis_leaf.x)));
        float keel = uv.y-.65*uv.x*uv.x;
        float blade = abs(uv.x)*3.7 + abs(keel)*8.4;
        float litter = (1.0-smoothstep(.78,1.04,blade))*smoothstep(.33,.66,pick+.22*(1.0-moss));
        vec3 ochre = mix(vec3(.165,.074,.024),vec3(.32,.181,.063),.58*pick+.42*smoothstep(-.02,.02,keel));
        colour = mix(colour,ochre,litter);

        // Short tufts, rooted at one end. Only the tips bend downwind; the dapple stays on the floor.
        vec2 tuft = fract(q*vec2(2.55,1.75) + vec2(.34*q.y,hollow))-.5;
        float tip = smoothstep(-.27,.28,tuft.y);
        float sway = sin(1.65*q.x + .80*q.y - 1.08*clock_s);
        float stalk = tuft.x - tip*(.13+.07*sway);
        float blades = min(abs(stalk),abs(stalk+.13*tip));
        float grass = (1.0-smoothstep(.013,.063,blades))*smoothstep(-.35,-.23,tuft.y)*(1.0-tip);
        colour += vec3(.053,.094,.022)*grass*moss*smoothstep(.43,.65,loam);
    }
    float dapple = smoothstep(.36,.69,tlb_noise(q*.93+vec2(7.2,3.6)).x);
    return vec4(colour*(.79+.37*dapple),.93-.09*moss);
}

vec4 shared_lava_floor(vec2 q, float life, float clock_s, float lod) {
    // Across-stream distances in metres. Both arms share a downstream coordinate;
    // their black banks and the cooled island between them are independent of time.
    float bed = tlb_noise(q*1.25).x;
    float across = q.x + .30*q.y + .48*sin(q.y*1.16) + .63*(bed-.5) + 1.24*(tlb_noise(q*.48).x-.5);
    float bank = (fract(across/2.86+.5)-.5)*2.86;
    float split = .74*smoothstep(-.8,.86,sin(q.y*1.52+.7*floor(across/2.86+.5)));
    float dist = min(abs(bank),abs(bank-split)*1.58);
    float width = .065+.19*bed;
    float melt = 1.0-smoothstep(width*.70,width+.052,dist);
    vec3 crust = mix(vec3(.018,.015,.019),vec3(.098,.060,.045),smoothstep(.23,.72,bed));
    if (lod>0.0) crust *= .57+.70*tlb_noise(q*8.6+vec2(bed)).x;
    float core = 1.0-smoothstep(.02,width,dist);
    float tongue = .38;
    if (lod > 0.0 && melt > 0.0) {
        // Sample the hot/cooling material upstream, not the bank mask. A hot tongue
        // travels 0.26 m/s around the bends; it does not brighten an entire fissure at once.
        vec2 stream = vec2(bank*3.9, (q.y-.26*clock_s)*1.85);
        tongue = smoothstep(.22,.74,tlb_noise(stream + vec2(9.7,1.4)).x);
    }
    vec3 liquid = mix(vec3(.39,.040,.009),vec3(.98,.398,.047),(.24+.76*tongue)*(.42+.58*core));
    liquid *= .90+.10*life;
    return vec4(mix(crust,liquid,melt),mix(.92,.49,melt));
}
#endif
