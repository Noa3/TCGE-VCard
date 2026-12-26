// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

#ifndef TCG_LIVING_BIOMES_INCLUDED
#define TCG_LIVING_BIOMES_INCLUDED

// Seat-local metres (x tangent, y outward). No footprint, strength, textures or clock here.
float tlb_hash(vec2 cell) {
    vec2 k = fract(cell * vec2(0.13971, 0.15731) + vec2(0.217, 0.431));
    k += dot(k, k.yx + vec2(19.73, 31.19));
    return fract((k.x + 0.713) * (k.y + 0.391));
}

// Cubic lattice noise, plus its two analytic slopes for directional puff lighting.
vec3 tlb_noise(vec2 q) {
    vec2 i = floor(q);
    vec2 f = fract(q);
    vec2 t = f*f*(3.0 - 2.0*f);
    float a = tlb_hash(i);
    float b = tlb_hash(i + vec2(1.0, 0.0));
    float c = tlb_hash(i + vec2(0.0, 1.0));
    float d = tlb_hash(i + vec2(1.0));
    vec2 slope = vec2(mix(b-a, d-c, t.y), mix(c-a, d-b, t.x)) * (6.0*f*(1.0-f));
    return vec3(mix(mix(a,b,t.x), mix(c,d,t.x), t.y), slope);
}

struct TlbMap {
    vec2 q;
    float bed;
    float fold;
    float puff;
    float puff_light;
    float rim;
    float vitality;
    vec4 mat; // sky/chalk, sea, peat, basalt
    vec2 land; // sand, forest
    float surf;
    float contact; // quenched rock at a volcanic waterline
    float uplift;
};

TlbMap tlb_map(vec2 p, vec4 w, float green, float life, float seed, bool deposits) {
    TlbMap m;
    m.vitality = 0.5 + 0.5*clamp(life, -1.0, 1.0);
    vec2 key = fract((seed + 0.371)*vec2(0.618034, 0.414214));
    m.q = p + 83.0*key;
    float basin = tlb_noise(m.q*vec2(0.62, 0.91)).x;
    vec2 warped = m.q + vec2(0.72, -0.53)*(basin-0.5);
    vec3 hill = tlb_noise(warped*1.47 + vec2(2.6, 7.1));
    vec3 lobe = tlb_noise(warped*3.37 - vec2(6.3, 1.4));
    m.bed = 0.69*basin + 0.24*hill.x + 0.07*lobe.x;
    m.fold = 1.0 - abs(2.0*hill.x - 1.0);
    float billow = 0.23*basin + 0.54*hill.x + 0.23*lobe.x;
    m.puff = smoothstep(0.50, 0.68, billow);
    m.puff_light = clamp(0.48 + 0.47*dot(hill.yz + 0.55*lobe.yz, vec2(0.79, -0.61))
        + 0.32*m.puff, 0.0, 1.0);
    vec2 cone = (p - (key-0.5)*vec2(4.8, 0.85))*vec2(0.61, 1.10);
    float radius = length(cone) + (m.bed-0.5)*0.59;
    m.rim = 1.0 - smoothstep(0.03, 0.57, abs(radius-0.84));
    m.contact = 0.0;
    m.uplift = 0.0;
    if (deposits) {
        m.mat = vec4(0.0);
        m.land = vec2(0.0);
        m.surf = 0.0;
        return m;
    }

    // Spend equal parts of blue and its coast-forming partners. Redistribute that
    // mass across the shoreline instead of averaging blue paint with foliage/sand.
    float total = max(dot(w, vec4(1.0)) + green, 0.0001);
    vec4 dye = w / total;
    float grove = green / total;
    float partners = dye.x + grove;
    float paired = min(dye.y, partners);
    float beach = paired*dye.x / max(partners, 0.0001);
    float woods = paired - beach;
    float island = smoothstep(0.519, 0.551, m.bed);
    float tide = m.bed + 0.11*p.y - 0.49;
    float dry = smoothstep(-0.017, 0.018, tide);
    m.surf = 2.0*beach*(1.0-smoothstep(0.0, 0.115, abs(tide+0.026)));
    float cloud_bank = 0.31*m.puff*dry;
    m.mat = vec4(dye.x-beach + 2.0*beach*cloud_bank,
        dye.y-paired + 2.0*(woods*(1.0-island) + beach*(1.0-dry)), dye.z, dye.w);
    m.land = vec2(2.0*beach*(dry-cloud_bank), grove-woods + 2.0*woods*island);
    return m;
}

bool tlb_has_deposits(vec4 geology) {
    int colors = int(geology.x);
    // Keep the original beach and wooded-island maps, including their water masks.
    return geology.y > 1.5 && colors != 3 && colors != 18;
}

float tlb_band(float axis, float end, float width) {
    if (end <= .0001) { return 1.0; }
    if (end >= .9999) { return 0.0; }
    return smoothstep(end-width,end+width,axis);
}

// One material map for height, pigment and optics. Affinity sets the land area
// available to each deposit; only the weathered contact between deposits blends.
TlbMap tlb_deposits(TlbMap m, vec2 p, vec4 w, float green, vec4 geology) {
    int colors = int(geology.x);
    vec2 q = p - ((m.q-p)/83.0-0.5)*vec2(2.05,0.93);
    float broken = m.bed-0.5;
    if (colors == 10) {
        // Cool tide fingers cut into the volcanic shelf. The black quench band
        // lies on the *dry* side, never under the animated water optics.
        float coast = m.bed + 0.070*q.y + .062*sin(q.x*1.55) - mix(.33,.67,w.y);
        float dry = smoothstep(-.019,.016,coast);
        m.contact = 1.0-smoothstep(.025,.118,coast);
        m.mat = vec4(0.0,1.0-dry,0.0,dry);
        return m;
    }
    if (colors == 5) {
        // A flooded sinkhole in black peat, with two exposed limestone benches.
        float r = length(q*vec2(.66,1.04))+.31*broken;
        float edge = r-mix(.54,1.40,w.z)-.09*m.vitality;
        float dry = smoothstep(-.03,.055,edge);
        float reach = mix(.62,1.14,w.x);
        float terraces = (1.0-smoothstep(.073,.132,abs(edge-.20*reach)))
            + .78*(1.0-smoothstep(.045,.112,abs(edge-.48*reach)));
        float chalk = dry*clamp(terraces,0.0,1.0);
        m.mat = vec4(chalk,1.0-dry,dry-chalk,0.0);
        return m;
    }

    // Reserve a small readable outcrop even for a weak, but present, affinity.
    vec4 share = max(w,0.10*vec4(float(colors&1),float((colors>>1)&1),
        float((colors>>2)&1),float((colors>>3)&1)));
    float woods = max(green,0.10*float((colors>>4)&1));
    float inv = 1.0/max(.001,dot(share,vec4(1.0))+woods);
    share *= inv;
    woods *= inv;
    float axis;
    if (geology.y > 4.5) {
        // Inward-facing benches around a quiet spring; the rough outer rim
        // only closes at the scale of a seat, not once per noise cell.
        float radius = length(q*vec2(.71,1.12))+.60*broken;
        axis = clamp(radius*.32,0.0,.999);
        m.rim = 1.0-smoothstep(.05,.82,abs(radius-2.53));
    } else if (geology.y > 3.5) {
        // Tilted escarpments: folded strata broken by cross-cutting gullies.
        float fold = q.y*.39+q.x*.22+.24*sin(q.x*.91)+.44*broken;
        axis = clamp(abs(fract(fold)-.5)*2.12+.20*broken,0.0,.999);
        m.uplift = .19*smoothstep(.46,.63,axis);
    } else if (geology.y > 2.5) {
        // Braided drainage: a split low channel and asymmetrical valley banks.
        float run = q.y+.67*sin(q.x*.81)+.27*sin(q.x*1.71)+.91*broken;
        float braid = .29+.25*sin(q.x*.65);
        axis = clamp(min(abs(run),abs(run-braid))*.56+.24*broken,0.0,.999);
        m.uplift = .13*smoothstep(.15,.62,axis);
    } else {
        // W/R ash coulees, W/G chalk ridges, U/B drowned marshes, B/R cinder
        // gullies, B/G wet meadow hummocks, and R/G volcanic succession.
        axis = m.bed;
        if (colors == 9) { axis = .55*m.bed+.45*abs(sin(q.y*.81+q.x*.24+1.2*broken)); }
        if (colors == 17) { axis = .58*m.bed+.42*m.fold; }
        if (colors == 6) { axis = m.bed+.13*sin(q.y*1.84+q.x*.61); }
        if (colors == 12) { axis = .52*m.bed+.48*m.rim; }
        if (colors == 20) { axis = .42*m.bed+.58*m.puff; }
        if (colors == 24) { axis = .62*m.bed+.38*(1.0-m.rim); }
        // Expand the field's midtones so a weak deposit has room to surface.
        axis = clamp(.5+2.12*(axis-.5),0.0,.999);
    }
    // Low water / peat, then limestone, rooted slopes and exposed basalt.
    float a = tlb_band(axis,share.y,.027);
    float b = tlb_band(axis,share.y+share.z,.027);
    float c = tlb_band(axis,share.y+share.z+share.x,.027);
    float d = tlb_band(axis,share.y+share.z+share.x+woods,.027);
    m.mat = vec4(b-c,1.0-a,a-b,d);
    m.land.y = c-d;
    return m;
}

float biome_height(vec2 p, vec4 w, float green, float life, float seed, float tide_clock, float swell_strength, vec4 geology) {
    bool deposits = tlb_has_deposits(geology);
    TlbMap m = tlb_map(p, w, green, life, seed, deposits);
    if (deposits) { m = tlb_deposits(m,p,w,green,geology); }
    float v = m.vitality;
    float ridge = smoothstep(0.40, 0.84, m.bed);
    vec4 relief = vec4(0.15 + m.puff*(0.40 + 0.25*v),
        0.095 + m.bed*(0.07 + 0.06*v),
        0.11 + smoothstep(0.42, 0.70, m.bed)*(0.19 + 0.15*v),
        0.14 + 0.21*m.bed + m.rim*(0.37 + 0.21*v + 0.06*m.fold));
    vec2 upland = vec2(0.19 + ridge*(0.16 + 0.10*v),
        0.22 + ridge*(0.36 + 0.22*v) + 0.12*m.fold);
    // Crossing swells move only the water fraction. A fixed time freezes the same geometry.
    float swell = .50 + .32*sin(dot(p,vec2(1.71,3.32)) + 1.83*m.bed - .91*tide_clock)
        + .18*sin(dot(p,vec2(-2.64,1.14)) + 1.25*m.fold - .74*tide_clock);
    if (deposits) {
        bool quiet = int(geology.x) == 5 || geology.y > 4.5;
        relief.x = .24 + .28*m.bed + .15*m.fold;
        relief.w = mix(relief.w,.31+.12*m.bed,m.contact);
        swell_strength *= quiet ? .13 : .34;
    }
    float height = dot(m.mat, relief) + dot(m.land, upland) + .48*m.mat.y*swell*swell_strength;
    if (deposits) { height += m.uplift; }
    return clamp(height, 0.0, 1.0);
}

vec4 tlb_forest(TlbMap m, float fleck) {
    // Bent, staggered groves. Each crown tapers to zero within its cell;
    // clearings follow drainage rather than an independent random cutout.
    vec2 drift=vec2(tlb_noise(m.q*1.56).x,tlb_noise(m.q*2.17+vec2(.2,2.8)).x);
    vec2 q = m.q*vec2(3.74, 4.18) + vec2(1.4*m.bed, 0.67*m.fold) + drift*1.55;
    q.x += 0.5*mod(floor(q.y), 2.0);
    float pick = tlb_hash(floor(q));
    vec2 twig = fract(q)-0.5 - vec2(pick-0.5, fract(pick*13.7)-0.5)*0.14;
    float shape = length(twig*vec2(1.0, 1.10)) + 0.035*abs(sin(4.0*atan(twig.y, twig.x+0.00001)));
    float crown = (1.0-smoothstep(0.22, 0.57, shape-0.12*pick))*smoothstep(0.24, 0.52, m.bed+0.12*pick);
    float sun = clamp(0.57 - dot(twig, vec2(1.25, -1.45)) + 0.19*fleck, 0.0, 1.0);
    vec3 floor_rgb = mix(vec3(0.067,0.034,0.016), vec3(0.115,0.162,0.039), m.fold*m.vitality);
    vec3 needles = mix(vec3(0.009,0.063,0.038), mix(vec3(0.18,0.20,0.045),
        vec3(0.13,0.37,0.088), m.vitality), sun*sun);
    vec3 understorey=mix(floor_rgb,vec3(.027,.092,.042),.62+.22*drift.x);
    return vec4(mix(understorey, needles*(.82+.30*drift.y), crown), 0.86);
}

// Linear RGB pigments; alpha is perceptual roughness, never opacity.
vec4 biome_finish(vec2 p, vec4 w, float green, float life, float seed, float phase, float biome_detail, vec4 geology, out vec2 water_optics) {
    bool deposits = tlb_has_deposits(geology);
    TlbMap m = tlb_map(p, w, green, life, seed, deposits);
    if (deposits) { m = tlb_deposits(m,p,w,green,geology); }
    bool tarn = deposits && int(geology.x) == 5;
    bool nexus = deposits && geology.y > 4.5;
    // The coast mask, not simply the seat colour: no underwater light on island crowns.
    water_optics = vec2(m.mat.y*(1.0-m.surf*.7),smoothstep(.24,.68,m.bed));
    if (tarn || nexus) { water_optics *= vec2(.52,.50); }
    float fine = clamp(biome_detail, 0.0, 1.0);
    float fleck = 0.5;
    if (fine > 0.0) { fleck = mix(0.5, tlb_noise(m.q*8.71).x, fine); }
    vec4 coat = vec4(0.0);
    if (m.mat.x > 0.0 && deposits) {
        float bedding = .5+.5*cos(18.0*m.bed+2.7*m.fold);
        vec3 chalk = mix(vec3(.21,.21,.19),vec3(.65,.60,.47),.40*bedding+.42*m.fold+.18*fleck);
        coat += m.mat.x*vec4(chalk,.85);
    } else if (m.mat.x > 0.0) {
        vec3 sky = mix(vec3(0.075,0.30,0.61), vec3(0.23,0.54,0.79), m.bed);
        vec3 cloud = mix(vec3(0.34,0.47,0.64), vec3(0.93,0.96,0.99), m.puff_light);
        coat += m.mat.x*vec4(mix(sky, cloud, m.puff*(0.78+0.22*m.vitality)), 0.88);
    }
    if (m.mat.y > 0.0 || m.surf > 0.0) {
        float shoal = smoothstep(0.22, 0.73, m.bed + 0.07*(m.vitality-0.5));
        vec3 water = mix(vec3(0.012,0.061,0.153), vec3(0.046,0.34,0.38), shoal);
        float wind = dot(p, vec2(3.6,15.3)) + 8.0*m.fold - 1.14*phase;
        float crest = smoothstep(0.56, 0.99, sin(wind)) * smoothstep(0.29,0.73,m.bed+0.22*(fleck-0.5));
        water += vec3(0.029,0.115,0.145)*crest;
        float cap = smoothstep(0.75,0.96,crest)*smoothstep(0.47,0.80,fleck+0.19*m.fold);
        if (tarn || nexus) {
            vec3 deep = tarn ? vec3(.015,.022,.029) : vec3(.021,.069,.091);
            vec3 shallows = tarn ? vec3(.049,.078,.074) : vec3(.066,.218,.188);
            water = mix(deep,shallows,shoal)+vec3(.013,.029,.028)*crest;
            cap *= .09;
        }
        coat += m.mat.y*vec4(mix(water, vec3(0.56,0.82,0.83), cap*0.75), 0.19+0.15*crest);
    }
    if (m.land.x > 0.0) {
        vec3 sand = mix(vec3(0.37,0.215,0.102), vec3(0.77,0.56,0.30),
            clamp(0.20 + 0.65*m.bed + 0.23*fleck, 0.0, 1.0));
        coat += m.land.x*vec4(sand, 0.79);
    }
    if (m.land.y > 0.0) { coat += m.land.y*tlb_forest(m, fleck); }
    if (m.mat.z > 0.0) {
        float hummock = smoothstep(0.43, 0.53, m.bed);
        float reed = smoothstep(0.68,0.98,sin(29.0*p.x+7.0*p.y+9.0*m.fold))
            * smoothstep(0.40,0.73,fleck+0.18*m.fold)*hummock;
        vec3 pool = mix(vec3(0.014,0.018,0.033), vec3(0.037,0.11,0.10), m.fold);
        vec3 peat = mix(vec3(0.080,0.038,0.026), vec3(0.17,0.113,0.050), fleck);
        vec3 sedge = mix(vec3(0.31,0.21,0.093), vec3(0.22,0.30,0.068), m.vitality);
        coat += m.mat.z*vec4(mix(mix(pool,peat,hummock),sedge,reed), mix(0.24,0.91,hummock));
    }
    if (m.mat.w > 0.0) {
        float joint = abs(tlb_noise(m.q*2.08 + vec2(m.fold, 0.4*m.bed)).x-0.50);
        float fissure = (1.0-smoothstep(0.004,0.030,joint))*smoothstep(0.28,0.81,m.rim+0.22*m.fold);
        vec3 basalt = mix(vec3(0.043,0.032,0.041), vec3(0.22,0.098,0.058),
            0.22*m.fold+0.46*m.rim+0.22*fleck);
        vec3 ember = mix(vec3(0.55,0.059,0.015), vec3(0.94,0.27,0.037), m.vitality);
        if (nexus) {
            // The far rim is oxidized stone, not a glowing ring around the spring.
            ember = vec3(.29,.14,.085);
            fissure *= .24;
        }
        vec4 scree = vec4(mix(basalt,ember,fissure), 0.89-0.26*fissure);
        if (m.contact > 0.0) {
            vec3 glass = mix(vec3(.013,.016,.024),vec3(.049,.054,.069),.63*m.fold+.37*fleck);
            scree = mix(scree,vec4(glass,.41+.17*fleck),m.contact);
        }
        coat += m.mat.w*scree;
    }
    // Breakers travel across the beach contour, not across the seat mask.
    float runup = (m.bed+0.11*p.y-0.49)*82.0 + 2.6*m.fold - 1.66*phase;
    float lace = smoothstep(0.45,0.95,cos(runup))*smoothstep(0.26,0.66,0.65*m.fold+0.35*fleck);
    return clamp(mix(coat, vec4(0.77,0.89,0.87,0.51), m.surf*lace), vec4(0.0), vec4(1.0));
}
#endif
