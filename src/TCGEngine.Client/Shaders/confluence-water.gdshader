// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode cull_back, diffuse_burley;
#include "res://Shaders/seat-reveal.gdshaderinc"
uniform vec3 tint : source_color = vec3(0.025, 0.20, 0.25);
uniform float motion = 1.0;
uniform float detail = 1.0;
// The imported canal has across/along UVs; shared-table UVs remain planar.
uniform bool authored_canal = true;
uniform bool courtyard_water = false;
uniform float stream_facets : hint_range(0.0, 1.0) = 1.0;
// Canal/Tidal refinement; Swamp explicitly retains the original material branch.
uniform bool calm_flow = true;
// Only the left bank of the authored two-seat canal receives these seat-local values.
uniform vec4 moor_near = vec4(0.0, 0.0, 0.0, -1.0);
uniform vec4 moor_far = vec4(0.0, 0.0, 0.0, -1.0);
varying vec2 moor_xz;
varying float water_height;
void vertex() { vec3 pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; moor_xz = pos.xz; water_height = pos.y; }

float loss_crest(vec2 pos, float age, float side) {
    if (age < 0.0) return 0.0;
    float r = distance(pos, vec2(-9.72, side * 3.10));
    return (1.0 - smoothstep(0.026, 0.095, abs(r - mix(.08, 1.75, age))))
        * smoothstep(0.0, .09, age) * (1.0 - smoothstep(.58, 1.0, age));
}
// Short, uneven stretches of reflected light rather than a repeating stamp.
float water_hash(vec2 cell) {
    vec3 p = fract(vec3(cell.xyx)*vec3(.1031,.1030,.0973));
    p += dot(p,p.yzx + 33.33);
    return fract((p.x+p.y)*p.z);
}
float water_grain(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    f = f*f*(3.0-2.0*f);
    return mix(mix(water_hash(i),water_hash(i+vec2(1,0)),f.x),
               mix(water_hash(i+vec2(0,1)),water_hash(i+vec2(1)),f.x),f.y);
}
void fragment() {
    if (courtyard_water && reserved_for_die(vec3(moor_xz.x,water_height,moor_xz.y))) discard;
    float t = TIME * motion * 0.35;
    if (authored_canal && calm_flow) {
        // U spans the banks; V runs 71.51744 units around the closed authored strip.
        // Whole cycles keep the glints continuous across the duplicated UV seam.
        float edge = min(UV.x, 1.0 - UV.x);
        float phase = UV.y * (TAU / 71.51744);
        float bend = sin(phase * 11.0);
        float drift = sin(phase * 19.0 + bend * 0.65 - t * 0.75);
        float contact = smoothstep(0.0, 0.065, edge);
        float shelf = contact * (1.0 - smoothstep(0.018, 0.40, edge));
        vec3 deep = mix(vec3(0.004, 0.016, 0.024), tint, 0.18);
        vec3 shallow = mix(vec3(0.014, 0.066, 0.080), tint, 0.18);

        // Soft, finite-width streaks stay readable in the narrow far-side canal.
        float broken = smoothstep(0.14, 0.87, sin(phase * 29.0 + UV.x * 4.5 - t * 0.35) + drift * 0.30);
        float bank_glint = 1.0 - smoothstep(0.022, 0.115, abs(edge - (0.105 + bend * 0.035)));
        float midline = 0.5 + bend * 0.20 + drift * 0.09;
        float stream_glint = 1.0 - smoothstep(0.025, 0.155, abs(UV.x - midline));
        float glint = (bank_glint * broken * contact * 0.27
            + stream_glint * smoothstep(0.36, 0.95, drift) * 0.13) * detail;

        ALBEDO = mix(deep, shallow, shelf) + vec3(0.080, 0.15, 0.18) * glint;
        ROUGHNESS = 0.28 + shelf * 0.09;
        METALLIC = 0.0;
        SPECULAR = 0.25;
        NORMAL_MAP = vec3(0.5, 0.5, 1.0);
        EMISSION = vec3(0.018, 0.036, 0.042) * glint;
        if (moor_xz.x < -7.85 && abs(moor_xz.y) < 6.75 && max(moor_near.x + moor_near.y, moor_far.x + moor_far.y) > 0.0) {
            float reach = 1.0 - smoothstep(5.7, 6.75, abs(moor_xz.y));
            float divide = smoothstep(-.60, .60, moor_xz.y + bend * .16);
            vec3 bank = mix(moor_far.xyz, moor_near.xyz, divide);
            float amount = clamp(bank.x + bank.y, 0.0, 1.0) * reach;
            float peat = bank.y / max(.001, bank.x + bank.y);
            vec3 body = mix(vec3(.009,.043,.032), vec3(.009,.007,.010), peat);
            vec3 shore = mix(vec3(.050,.112,.066), vec3(.058,.044,.032), peat);
            float low = max(-bank.z, 0.0);
            float wet = max(bank.z, 0.0);
            // Lower water exposes a matte mineral shelf, not a red damage filter.
            float waterline = .028 + low * .21 - wet * .018 + .013 * bend;
            float mud = (1.0 - smoothstep(waterline, waterline + .045, edge)) * low;
            vec3 colour = mix(body, shore, shelf * (.62 + wet * .25));
            colour += mix(vec3(.07,.13,.08),vec3(.11,.13,.12),peat) * (glint + .035 * broken);
            float grain = sin(UV.y * 22.8 + sin(UV.y * 12.4 + edge * 37.0)) * .5 + .5;
            colour = mix(colour, vec3(.094,.068,.043) * (.65 + .22 * grain + .13 * broken), mud);
            colour += vec3(.03,.025,.017) * (1.0 - smoothstep(.010,.029,abs(edge-waterline))) * low * grain;
            ALBEDO = mix(ALBEDO, colour, amount);
            ROUGHNESS = mix(ROUGHNESS, mix(.24 - wet*.08, .83, mud), amount);
            float ring = loss_crest(moor_xz, moor_near.w, 1.0) + loss_crest(moor_xz, moor_far.w, -1.0);
            EMISSION += vec3(.13,.16,.11) * ring * amount * motion;
        }
        if (courtyard_water && detail > 0.0) {
            // Reflected skylight breaks along, not across, the carved aqueduct. Reduced
            // Motion freezes the normals via t; the exposed matte peat stays rough.
            float curl = sin(phase*57.0 + bend*2.0 - t + UV.x*9.0);
            float riffle = cos(phase*103.0 + drift*2.6 - t*.70 + UV.x*4.0);
            NORMAL_MAP = vec3(.5 + (.10*curl+.041*riffle)*contact,
                .5 + .075*sin(phase*79.0 + UV.x*10.0 + curl - t*.65)*contact, 1.0);
            SPECULAR = .47;
            ROUGHNESS = clamp(ROUGHNESS-.072*contact,.13,.85);
            // Only the wide, left-hand reach catches the short streaks. Let the
            // existing wet/silt response suppress them where peat is exposed.
            if (moor_xz.x < -7.85 && abs(moor_xz.y) < 7.0 && stream_facets > 0.0) {
                float open_water = stream_facets * (1.0 - smoothstep(6.1,7.0,abs(moor_xz.y)))
                    * (1.0 - smoothstep(.35,.75,ROUGHNESS));
                // Follow the curved banks with U; vary the crests in world space so a
                // patch doesn't restart at the mesh's duplicated lengthwise UV seam.
                vec2 drift_xz = moor_xz + vec2(0.0,t*.16);
                float swell = water_grain(drift_xz*vec2(1.32,.92));
                // Shallow crossing waves scallop and intermittently split the ribbons;
                // the finest marks must not read as parallel wires at the far seat.
                float caps = water_grain(vec2(UV.x*12.0 + drift_xz.x,drift_xz.y*9.0));
                float lane = UV.x*5.4 + .77*swell + .17*bend + .22*(caps-.5);
                float d = fract(lane)-.5;
                float aa = clamp(.5*fwidth(lane),.008,.10);
                float crest = 1.0-smoothstep(.024-aa,.047+aa,abs(d));
                float gust = water_grain(vec2(UV.x*9.4 + drift_xz.x*.62,drift_xz.y*2.8));
                float broken_light = smoothstep(.32,.76,gust) * contact * open_water;
                float lip = 1.0-smoothstep(.010-aa,.031+aa,abs(d-.16));
                float silver = (crest*(.38+.92*caps) + lip*.55*smoothstep(.48,.78,caps)) * broken_light;
                NORMAL_MAP.xy += vec2(.095*sin(lane*TAU),.045*(gust-.5))*open_water*contact;
                ALBEDO *= mix(vec3(1.0),vec3(.43,.69,.80),open_water*contact);
                ALBEDO += vec3(.21,.35,.39)*silver;
                ROUGHNESS = max(.105,ROUGHNESS-.12*silver);
            }
        }
    } else if (calm_flow) {
        vec2 p = authored_canal ? vec2(UV.x * 5.0, UV.y * 2.2) : UV * 12.0;
        float along = p.y - t * 0.75;
        float ripple = sin(p.x * 1.7 + sin(along * 0.7) * 0.45);
        float crossing = cos(along * 1.1 + sin(p.x * 0.55) * 0.8);
        float ribbons = pow(max(0.0, 1.0 - abs(ripple + crossing) * 0.6), 5.0);
        float broad = 0.5 + 0.5 * sin(p.x * 0.65 + along * 0.45);
        float bank = authored_canal ? pow(abs(UV.x * 2.0 - 1.0), 7.0) : 0.0;
        ALBEDO = tint * (0.76 + broad * 0.08 + ribbons * 0.10) + vec3(0.025, 0.08, 0.085) * bank;
        ROUGHNESS = 0.23 + bank * 0.09 + (1.0 - ribbons) * 0.025;
        METALLIC = 0.0;
        SPECULAR = 0.25;
        NORMAL_MAP = vec3(0.5 + sin(p.x * 1.15 + along * 0.25) * 0.035 * detail,
                          0.5 + cos(along * 0.8 + ripple * 0.35) * 0.027 * detail, 1.0);
        EMISSION = (tint * ribbons * 0.055 + vec3(0.025, 0.08, 0.085) * bank * 0.18) * detail;
    } else {
    vec2 p = authored_canal ? vec2(UV.x * 5.0, UV.y * 2.2) : UV * 32.0;
    float ripple = sin(p.x * 2.3 + sin(p.y * 0.7 - t)) * cos(p.y * 1.7 - t);
    float wave = sin(p.x + sin(p.y + t) * 1.7);
    float crossing = cos(p.y * 1.3 - sin(p.x - t) * 1.5);
    float caustic = pow(max(0.0, 1.0 - abs(wave + crossing) * 0.6), 14.0);
    float bank = authored_canal ? pow(abs(UV.x * 2.0 - 1.0), 7.0) : 0.0;
    float glint = caustic * (0.55 + 0.45 * sin(p.y * 0.42 + t));
    ALBEDO = tint * (0.62 + caustic * 0.36) + vec3(0.035, 0.13, 0.14) * bank;
    ROUGHNESS = 0.19 + bank * 0.16;
    METALLIC = 0.18;
    NORMAL_MAP = vec3(0.5 + ripple * 0.11 * detail, 0.5 + cos(p.y + wave - t) * 0.09 * detail, 1.0);
    EMISSION = (tint * glint * 0.48 + vec3(0.04, 0.13, 0.14) * bank * (0.45 + caustic)) * detail;
    }
}
