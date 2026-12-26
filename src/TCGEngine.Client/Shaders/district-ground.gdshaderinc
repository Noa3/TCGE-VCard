// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

#ifndef TCG_DISTRICT_GROUND_INCLUDED
#define TCG_DISTRICT_GROUND_INCLUDED
// Include after living-biomes.gdshaderinc. Seat-local metres, not normalized UV.
// life is relative to starting life (-1..1); night, snowfall and fine LOD are 0..1.
// All profiles put normalized relief in x. The remaining lanes describe that
// district's features, so the finish follows the same cuts as the vertex mesh.
vec2 dgr_key(float dg_seed) {
    return 37.0 * fract((dg_seed + 0.371) * vec2(0.618034, 0.414214));
}

// Distance to the centre line of a repeating feature, in cycles (0..0.5).
float dgr_seam(float dg_phase) { return abs(fract(dg_phase + 0.5) - 0.5); }
float dgr_band(float dg_dist, float dg_half, float dg_feather) {
    return 1.0 - smoothstep(dg_half, dg_half + dg_feather, dg_dist);
}

// Chalk downland: long sheltered swales, crossed by a sunken drover's road.
vec4 dgr_plains(vec2 q, float v) {
    float swell = tlb_noise(q * vec2(0.48, 0.83)).x;
    float lay = q.y + 0.19*q.x + 0.30*sin(q.x*1.13) + 0.61*swell;
    float swale = 0.5 + 0.5*cos(lay*4.9);
    float road = dgr_band(3.1*dgr_seam((q.y - 0.64*sin(q.x*0.86) - 0.41*swell)/3.1), 0.105, 0.13);
    return vec4(mix(0.13 + 0.32*swell + (0.18 + 0.12*v)*swale, 0.09 + 0.13*swell, road), road, swale, lay);
}

// Wastes: nearest two plate nuclei define a fracture; each nucleation point
// can grow a single blade of crystal, rather than glitter across the entire bed.
vec4 dgr_wastes(vec2 q) {
    vec2 grid = vec2(q.x*0.91 + q.y*0.44, q.y*1.43);
    grid += 0.15*tlb_noise(q*1.1).yz;
    vec2 base = floor(grid), f = fract(grid), local = vec2(0.0);
    float first = 8.0, second = 9.0, mineral = 0.0;
    for (int j = -1; j <= 1; j++) {
        for (int i = -1; i <= 1; i++) {
            vec2 off = vec2(float(i), float(j));
            float pick = tlb_hash(base + off);
            vec2 delta = f - off - (0.23 + 0.54*vec2(pick, tlb_hash(base + off + vec2(13.7, 4.1))));
            float dd = dot(delta,delta);
            if (dd < first) {
                second = first; first = dd; mineral = pick; local = delta;
            } else { second = min(second, dd); }
        }
    }
    float margin = second - first;
    float lip = smoothstep(0.018, 0.095, margin);
    float shelf = smoothstep(0.14, 0.22, margin + 0.08*local.x);
    float blade = max(0.0, 1.0 - abs(local.x + 0.43*local.y)*9.4 - abs(local.y)*3.1) * smoothstep(0.44,0.59,mineral);
    float strata = 0.56*mineral + 0.35*shelf + 0.08*local.y;
    return vec4(0.055 + lip*(0.24 + 0.37*strata) + 0.34*blade, lip, strata, blade);
}

// Static quartz in seat metres. The broad slip face is exclusive to Wastes;
// in other terrain only the thin, intermittent fill and its immediate lip remain.
// x: displaced shoulder, y: quartz core, z: interrupted facets.
vec3 dgr_quartz(vec2 p, float seed, bool wastes) {
    vec2 key = dgr_key(seed);
    vec2 q = p + key;
    float grain = tlb_noise(q*vec2(1.13,1.61)).x;
    float shift = .32*sin(.81*q.x)+.11*sin(2.12*q.x)+.22*(grain-.5);
    float spacing = wastes ? 3.34 : 2.69;
    float axis = spacing*dgr_seam((p.y+.43*p.x+shift+.071*key.y)/spacing);
    float spur = smoothstep(.05,.53,grain);
    float split = abs(axis-(.18+.25*grain)*spur);
    float width = wastes ? .077+.089*grain : .023+.021*grain;
    float cut = dgr_band(axis,width,width*.66);
    cut = max(cut,dgr_band(split,width*.44,width*.55)*spur*.71);
    float slip = wastes ? dgr_band(axis,width+.148,.224) : dgr_band(axis,width+.017,.046);
    float facet = cut*smoothstep(.57,.84,grain)*(.63+.37*abs(sin(q.x*9.6+q.y*6.4)));
    return vec3(slip,cut,facet);
}

vec4 dgr_quartz_finish(vec4 host, vec3 fault, float intensity, bool wastes) {
    if (wastes) {
        float grit = dot(host.rgb,vec3(.28,.55,.17));
        vec3 slate = vec3(.045,.064,.084)+grit*vec3(.51,.60,.72);
        host.rgb = mix(host.rgb,slate,intensity*.88);
        host.rgb = mix(host.rgb,vec3(.106,.148,.187)+grit*.48,intensity*fault.x*.83);
    }
    vec3 quartz = mix(vec3(.28,.345,.398),vec3(.60,.67,.71),fault.z);
    host.rgb = mix(host.rgb,quartz,intensity*fault.y*(wastes ? .95 : .64));
    host.a = mix(host.a,.48-.19*fault.z,intensity*fault.y);
    return host;
}

// An axial trail parts two swept-back fans of overlapping Sliver ribs.
vec4 dgr_sliver(vec2 q) {
    float axis = 3.2*dgr_seam((q.y - 0.46*sin(q.x*1.17) - 0.19*sin(q.x*2.48))/3.2);
    float trail = dgr_band(axis, 0.095, 0.14);
    float phase = q.x*1.66 - 0.49*axis - 0.78*sqrt(axis + 0.025);
    float keel = dgr_band(dgr_seam(phase), 0.046, 0.27);
    float shell = keel * (1.0-trail) * (1.0-smoothstep(1.12,1.60,axis));
    return vec4(0.10 + 0.15*(1.0-trail) + shell*(0.31+0.24*smoothstep(0.14,0.75,axis)), trail, shell, phase);
}

// Lots share street coordinates; negative and positive banks have different
// frontages. Recessed eaves leave a narrow facade for paired window lights.
vec2 dgr_street(vec2 q) {
    return vec2(q.x, (fract((q.y - 0.44*sin(1.32*q.x) - 0.21*sin(0.67*q.x))/2.34 + 0.5)-0.5)*2.34);
}
vec4 dgr_town(vec2 q) {
    vec2 uv = dgr_street(q);
    float block = uv.x*1.48 + (uv.y < 0.0 ? 0.46 : 0.0);
    float lot = tlb_hash(vec2(floor(block), floor((q.y-uv.y)/2.34 + 0.5) + sign(uv.y)*7.0));
    vec2 xy = vec2(fract(block)-0.5, abs(uv.y) - (0.70 + 0.045*lot));
    float house = dgr_band(abs(xy.x), 0.35+0.05*lot, 0.028) * dgr_band(abs(xy.y), 0.29, 0.042);
    float roof = house * smoothstep(-0.227,-0.19,xy.y);
    float pitch = clamp(1.0-abs(xy.y-0.054)*4.1,0.0,1.0);
    float pane = house*dgr_band(abs(abs(xy.x)-0.166),0.039,0.012)*dgr_band(abs(xy.y+0.252),0.024,0.012);
    return vec4(0.09 + house*(0.27 + 0.13*lot) + roof*pitch*0.36, house, roof*(0.62+0.38*pitch), pane);
}

// Tron: clipped corners, three setback terraces, paired bus bars in the cuts.
vec4 dgr_tron(vec2 q) {
    vec2 tile = abs(fract(vec2(q.x + 0.17*q.y,q.y)*vec2(0.57,0.89))-0.5);
    float bevel = max(max(tile.x,tile.y), (tile.x+tile.y)*0.67);
    float step_a = dgr_band(bevel,0.35,0.029), step_b = dgr_band(bevel,0.245,0.029);
    float crown = dgr_band(bevel,0.14,0.025);
    float bus = dgr_band(abs(bevel-0.441),0.009,0.013);
    return vec4(0.09+0.21*step_a+0.21*step_b+0.22*crown, step_a, step_b+0.45*crown, bus);
}

// Affinity: iron casting beds, raised copper flanges and sunken crucibles.
vec4 dgr_foundry(vec2 q) {
    vec2 tile = vec2(q.x*0.78 + 0.5*floor(q.y*0.83),q.y*0.83);
    vec2 xy = fract(tile)-0.5;
    float radius = length(xy*vec2(1.0,1.14));
    float flange = dgr_band(abs(radius-0.264),0.044,0.033);
    float well = dgr_band(radius,0.185,0.031);
    float slab = dgr_band(max(abs(xy.x),abs(xy.y)),0.438,0.053);
    float stud = dgr_band(length(abs(xy)-vec2(0.365)),0.028,0.018);
    return vec4(0.12 + slab*0.25 + flange*0.34 - well*0.22 + stud*0.12, flange, well, slab+stud*0.35);
}

// Energy: bundled glass pipes bend in parallel and pass through brass collars.
vec4 dgr_energy(vec2 q) {
    float bend = q.y + 0.32*sin(1.22*q.x) + 0.11*sin(2.44*q.x);
    float pair = abs(1.45*dgr_seam(bend/1.45)-0.227);
    float tube = sqrt(max(0.0,1.0-pair*pair/0.021));
    float ferrule = dgr_band(dgr_seam(q.x*0.83),0.042,0.018) * dgr_band(pair,0.159,0.026);
    float bed = dgr_band(pair,0.174,0.067);
    return vec4(0.08+0.16*bed+0.40*tube+0.15*ferrule, tube, ferrule, bed);
}

// Titan: an elevated watercourse, arched recesses cut into its battered
// retaining walls, then broad orchard steps descending into the valley.
vec4 dgr_titan(vec2 q) {
    float bank = 3.4*dgr_seam((q.y + 0.27*q.x + 0.24*sin(q.x*0.74))/3.4);
    float deck = dgr_band(bank,0.25,0.065);
    float wall = dgr_band(bank,0.58,0.085);
    float span = 2.0*dgr_seam(q.x*1.22);
    float arch = smoothstep(0.0,0.09,bank-0.59+0.29*sqrt(max(0.0,1.0-span*span/0.62))) * wall;
    float bench = dgr_band(bank,1.05,0.09);
    float water = dgr_band(bank,0.116,0.035);
    return vec4(0.09+0.15*bench+0.38*wall-0.33*arch+0.19*deck-0.075*water, wall-arch, water, bench);
}

// Eldrazi: cleave a sheared lattice into two independently tilted triangular
// rafts per cell. Their exposed cut faces carry nested fossil-like laminae.
vec4 dgr_rift(vec2 q) {
    vec2 grid = vec2(q.x*0.78+q.y*0.43, q.y*1.19-q.x*0.16);
    vec2 f = fract(grid);
    float upper = step(f.x,f.y);
    float tilt = tlb_hash(floor(grid)+vec2(0.31,5.7)*upper);
    float cut = min(min(min(f.x,1.0-f.x),min(f.y,1.0-f.y)), abs(f.x-f.y)*0.707);
    float raft = smoothstep(0.018,0.135,cut);
    float top = smoothstep(0.123,0.159,cut);
    float plane = mix(f.x,1.0-f.y,upper);
    return vec4(0.035+raft*(0.21+0.39*tilt+0.23*plane), raft, top, tilt);
}

vec4 dgr_form(vec2 q, int dg_kind, float v) {
    if (dg_kind == 1) { return dgr_plains(q,v); }
    if (dg_kind == 2) { return dgr_wastes(q); }
    if (dg_kind == 3) { return dgr_sliver(q); }
    if (dg_kind == 4) { return dgr_town(q); }
    if (dg_kind == 5) { return dgr_tron(q); }
    if (dg_kind == 6) { return dgr_foundry(q); }
    if (dg_kind == 7) { return dgr_energy(q); }
    if (dg_kind == 8) { return dgr_titan(q); }
    if (dg_kind == 9) { return dgr_rift(q); }
    return vec4(0.0);
}

// A leeward deposition field, independent of district and underlying albedo.
vec2 dgr_drift(vec2 q, float dg_life, float dg_amount) {
    vec3 wind = tlb_noise(vec2(q.x*0.68+q.y*0.31,q.y*1.87));
    float layer = 0.71*wind.x + 0.29*tlb_noise(q*3.1 + 0.22*wind.yz).x;
    float depth = layer + clamp(dg_amount,0.0,1.0)*0.94 - 0.93 - 0.035*clamp(dg_life,-1.0,1.0);
    return vec2(smoothstep(0.0,0.17,depth)*smoothstep(0.0,0.14,dg_amount), clamp(0.50+0.33*wind.z+0.25*depth,0.0,1.0));
}

float district_height(vec2 dg_p, int dg_kind, float dg_seed, float dg_life, float dg_snow, float dg_night) {
    if (dg_kind < 1 || dg_kind > 9) { return 0.0; }
    vec2 q = dg_p + dgr_key(dg_seed);
    float h = dgr_form(q,dg_kind,0.5+0.5*clamp(dg_life,-1.0,1.0)).x;
    if (dg_snow > 0.0) { h += 0.085*dgr_drift(q,dg_life,dg_snow).x; }
    return clamp(h,0.0,1.0);
}

vec4 district_snow(vec2 dg_p, float dg_seed, float dg_life, float dg_amount, vec4 dg_ground) {
    if (dg_amount <= 0.0) { return dg_ground; }
    vec2 drift = dgr_drift(dg_p+dgr_key(dg_seed),dg_life,dg_amount);
    vec3 ice = mix(vec3(0.30,0.42,0.55),vec3(0.83,0.88,0.90),drift.y);
    return mix(dg_ground, vec4(ice,0.86+0.10*drift.y), drift.x*0.95);
}

// Returns linear albedo + roughness; no emission, uniforms or implicit TIME.
// For a blended seat, request dry finishes and apply district_snow ONCE after
// blending. kind 0 has no district finish; supply the host's ground instead.
vec4 district_finish(vec2 dg_p, int dg_kind, float dg_seed, float dg_life, float dg_snow, float dg_night, float dg_clock_s, float dg_lod) {
    if (dg_kind < 1 || dg_kind > 9) { return vec4(0.0,0.0,0.0,1.0); }
    vec2 q = dg_p + dgr_key(dg_seed);
    float v = 0.5+0.5*clamp(dg_life,-1.0,1.0), fine = clamp(dg_lod,0.0,1.0);
    float dusk = clamp(dg_night,0.0,1.0);
    vec4 m = dgr_form(q,dg_kind,v);
    float dg_grain = tlb_noise(q*3.21).x;
    vec3 col;
    float rough;
    if (dg_kind == 1) {
        float stems = tlb_noise(vec2(q.x*3.2, m.w*19.0 + 0.27*sin(q.x+dg_clock_s*0.48))).x;
        float straw = smoothstep(0.35,0.82, 0.28*dg_grain+0.46*m.z+0.32*mix(0.5,stems,fine)+0.20*(1.0-v));
        col = mix(vec3(0.059,0.147,0.036),vec3(0.48,0.365,0.104),straw);
        col = mix(col, mix(vec3(0.36,0.312,0.216),vec3(0.63,0.576,0.423),dg_grain),m.y);
        rough = mix(0.88,0.76,m.y);
    } else if (dg_kind == 2) {
        col = mix(vec3(0.033,0.021,0.034), mix(vec3(0.108,0.085,0.104),vec3(0.34,0.345,0.304),clamp(m.z,0.0,1.0)),m.y);
        float facet = smoothstep(0.09,0.20,m.w);
        col = mix(col,mix(vec3(0.25,0.40,0.44),vec3(0.76,0.66,0.49),smoothstep(0.41,0.46,m.w)),facet);
        rough = mix(0.86-0.27*m.y,0.21,facet);
    } else if (dg_kind == 3) {
        float fillet = dgr_band(dgr_seam(m.w+0.075),0.015,0.04)*m.z;
        col = mix(vec3(0.072,0.037,0.052),mix(vec3(0.22,0.098,0.105),vec3(0.54,0.37,0.23),m.z),m.z);
        col = mix(col,vec3(0.62,0.48,0.33),fillet*fine);
        col = mix(col,vec3(0.104,0.146,0.135)*(0.78+0.40*dg_grain),m.y);
        rough = 0.81-0.42*m.z-0.14*m.y;
    } else if (dg_kind == 4) {
        vec2 s = dgr_street(q)*vec2(6.5,8.7);
        s.x += 0.5*mod(floor(s.y),2.0);
        vec2 cob = abs(fract(s)-0.5);
        float dg_sett = dgr_band(length(cob*vec2(0.93,1.06)),0.36,0.18);
        float setts = mix(0.70,0.46+0.37*dg_sett+0.17*tlb_hash(floor(s)),fine);
        col = mix(vec3(0.47,0.35,0.207),vec3(0.077,0.101,0.15),dusk)*setts;
        col = mix(col,mix(vec3(0.61,0.467,0.298),vec3(0.133,0.147,0.191),dusk),m.y);
        float dg_shingles = mix(1.0,0.77+0.23*smoothstep(0.03,0.19,dgr_seam(s.y*1.63)),fine);
        col = mix(col,mix(vec3(0.285,0.128,0.066),vec3(0.102,0.162,0.253),dusk)*dg_shingles,m.z);
        col = mix(col,mix(vec3(0.11,0.063,0.041),vec3(0.98,0.53,0.12),dusk),m.w);
        rough = 0.87-0.24*m.z-0.32*m.w;
    } else if (dg_kind == 5) {
        col = mix(vec3(0.031,0.045,0.051),vec3(0.134,0.151,0.143),m.y);
        col += vec3(0.064,0.062,0.040)*m.z;
        col = mix(col,vec3(0.57,0.361,0.092),m.w);
        rough = mix(0.66-0.09*m.z,0.33,m.w);
    } else if (dg_kind == 6) {
        float oxide = smoothstep(0.31,0.70,dg_grain + 0.10*v-0.20*m.y);
        col = mix(vec3(0.36,0.133,0.061),vec3(0.062,0.219,0.172),oxide)*(0.47+0.53*m.w);
        col = mix(col,vec3(0.478,0.235,0.112),m.y*(1.0-0.64*oxide));
        col = mix(col,vec3(0.075,0.034,0.025),m.z);
        rough = 0.48+0.27*oxide+0.12*m.z-0.13*m.y;
    } else if (dg_kind == 7) {
        col = mix(vec3(0.047,0.068,0.086),vec3(0.082,0.111,0.127),m.w);
        float glint = smoothstep(0.89,0.99,m.y)*(0.72+0.17*sin(q.x*3.2-dg_clock_s*0.73));
        col = mix(col,mix(vec3(0.027,0.168,0.32),vec3(0.21,0.58,0.72),glint),m.y);
        col = mix(col,vec3(0.43,0.277,0.093)*(0.80+0.36*dg_grain),m.z);
        rough = mix(0.76-0.58*m.y,0.34,m.z);
    } else if (dg_kind == 8) {
        col = mix(vec3(0.093,0.163,0.088),vec3(0.23,0.256,0.12),m.w*(0.58+0.40*dg_grain));
        col = mix(col,vec3(0.49,0.395,0.252)*(0.80+0.30*dg_grain),m.y);
        col = mix(col,vec3(0.054,0.239,0.225),m.z);
        rough = mix(0.85,0.26,m.z);
    } else {
        float rings = 0.5+0.5*cos(32.0*m.y+4.7*dg_grain);
        col = mix(vec3(0.034,0.019,0.064),mix(vec3(0.182,0.073,0.151),vec3(0.57,0.413,0.355),rings),m.y);
        col = mix(col,mix(vec3(0.141,0.113,0.196),vec3(0.383,0.336,0.36),m.w),m.z);
        rough = 0.54+0.24*m.z;
    }
    vec4 dry = vec4(col*(0.94+0.10*dg_grain+0.025*v),rough);
    return district_snow(dg_p,dg_seed,dg_life,dg_snow,dry);
}
#endif
