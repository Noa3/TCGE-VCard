// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley;
#include "res://Shaders/table-textile.gdshaderinc"
#include "res://Shaders/duel-strata.gdshaderinc"
varying vec2 seat_ground;
uniform sampler2D stone : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D stone_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D stone_orm : filter_linear_mipmap, repeat_enable;
// Linear data, RG tangent tilt, B cavity occlusion, A surface roughness.
uniform sampler2D cutstone_response : filter_linear_mipmap, repeat_disable;
uniform float stone_normal_strength : hint_range(0.0, 1.0) = 0.80;
uniform float field_stone_strength : hint_range(0.0, 1.0) = 1.0;
uniform float field_wetness_strength : hint_range(0.0, 1.0) = 1.0;
uniform float field_relief_strength : hint_range(0.0, 1.0) = 0.30;
uniform bool field_stone_enabled = true;
uniform bool honed_duel_court = false;
uniform bool pile_dock = false;
uniform float affinity_border_strength : hint_range(0.0, 1.0) = 1.0;
uniform vec4 stone_sockets[2];
uniform vec4 near_weights = vec4(0.0);
uniform vec4 far_weights = vec4(0.0);
uniform float near_green = 0.0;
uniform float far_green = 0.0;
uniform float motion = 1.0;
uniform float detail = 1.0;
uniform int seat_count = 0;
uniform vec2 world_extent = vec2(11.0, 7.0);
// xy: public display-space seat center; z: green affinity; w: active/priority marker.
uniform vec4 seat_data[6];
uniform vec4 seat_weights[6];
// x: centre half-width, y: widening per outward metre, z: depth half-extent.
uniform vec3 shared_field = vec3(3.15, 0.0, 2.25);
#include "res://Shaders/living-biomes.gdshaderinc"
#include "res://Shaders/district-ground.gdshaderinc"
#include "res://Shaders/biome-parcels.gdshaderinc"
#include "res://Shaders/shared-ground-finish.gdshaderinc"
uniform float habitat_caustics : hint_range(0.0,1.0) = 1.0;
uniform float habitat_reflection : hint_range(0.0,1.0) = 1.0;

void vertex() {
    seat_ground = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
    if (detail > 0.0 && !tailored) { VERTEX.y += habitat_relief(seat_ground); }
}

float rounded_box(vec2 q, vec2 half_size) {
    vec2 d = abs(q) - half_size + vec2(0.10);
    return length(max(d, vec2(0.0))) + min(max(d.x,d.y),0.0) - 0.10;
}

// Filter each narrow metal cut over its screen footprint at the distant seat.
float scribe(float distance_to_axis, float width, float aa) {
    return 1.0-smoothstep(max(0.0,width-aa),width+aa,abs(distance_to_axis));
}

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    for (int i = 0; i < 2; i++) {
        if (stone_sockets[i].z > 0.0 && seat_count == 0 &&
            length((p * world_extent - stone_sockets[i].xy) / stone_sockets[i].zw) < 1.0) { discard; }
    }
    float half_mix = smoothstep(-0.18, 0.18, p.y);
    vec4 w = mix(far_weights, near_weights, half_mix);
    float green = mix(far_green, near_green, half_mix);
    float edge = smoothstep(0.68, 0.98, abs(p.x));

    vec3 tone = w.x * vec3(0.32, 0.28, 0.17) + w.y * vec3(0.02, 0.22, 0.32)
        + w.z * vec3(0.16, 0.05, 0.22) + w.w * vec3(0.34, 0.09, 0.025) + green * vec3(0.035, 0.24, 0.11);
    float t = TIME * 0.24 * motion;
    float current = pow(0.5 + 0.5 * sin(p.y * 50.0 + sin(p.x * 20.0 + t) * 3.0 + t), 16.0);
    float roots = pow(0.5 + 0.5 * sin(p.x * 34.0 + sin(p.y * 19.0) * 3.0), 24.0);
    float rings = max(0.0, 1.0 - abs(sin(length(p * vec2(1.6, 1.0)) * 30.0)) * 75.0);
    float circle_mask = 1.0 - smoothstep(0.35, 0.65, length(p * vec2(1.6, 1.0)));
    float border = max(step(0.965, abs(p.x)) - step(0.973, abs(p.x)), step(0.96, abs(p.y)) - step(0.968, abs(p.y)));
    float line = 1.0 - smoothstep(0.002, 0.005, abs(p.y));
    // Engraved decoration, not a row capacity or a playable-zone declaration.
    vec2 ground = p * world_extent;
    float court = rounded_box(vec2(ground.x + 0.45, abs(ground.y)-2.3),vec2(6.8,1.9));
    float engraving = (1.0 - smoothstep(0.013,0.035,abs(court))) * (seat_count == 0 ? 1.0 : 0.0);
    float seal_r = length(ground);
    float seal = max(1.0-smoothstep(0.012,0.031,abs(seal_r-1.45)),
        max(1.0-smoothstep(0.012,0.031,abs(seal_r-1.82)),1.0-smoothstep(0.012,0.031,abs(seal_r-2.04))));
    float diamond = 1.0-smoothstep(0.015,0.042,abs(abs(ground.x)+abs(ground.y)-.26));
    vec3 sector_tint = vec3(0.0);
    vec3 sector_edge = vec3(0.0);
    vec3 affinity_border = vec3(0.0);
    float field_mask = 0.0;
    float field_blue = 0.0;
    vec2 field_position = vec2(0.0);
    vec2 field_tangent = vec2(1.0, 0.0);
    vec2 field_outward = vec2(0.0, 1.0);
    if (seat_count > 0) {
        line = 0.0; border = 0.0;
        vec2 world = p * world_extent;
        for (int i = 0; i < 6; i++) {
            if (i >= seat_count) { break; }
            vec2 outward = normalize(seat_data[i].xy);
            vec2 tangent = vec2(outward.y, -outward.x);
            vec2 delta = world - seat_data[i].xy;
            vec2 local = vec2(dot(delta, tangent), dot(delta, outward));
            float side_distance = (abs(local.x) - shared_field.x - local.y * shared_field.y)
                / sqrt(1.0 + shared_field.y * shared_field.y);
            float d = max(side_distance, abs(local.y) - shared_field.z);
            float area = 1.0 - smoothstep(0.0, 0.3, d);
            if (area > field_mask) {
                field_position = local; field_mask = area;
                field_tangent = tangent; field_outward = outward;
                field_blue = seat_weights[i].y;
            }
            float outline = 1.0 - smoothstep(0.035, 0.085, abs(d));
            vec4 sw = seat_weights[i];
            vec3 colour = sw.x * vec3(0.5, 0.42, 0.22) + sw.y * vec3(0.05, 0.4, 0.7)
                + sw.z * vec3(0.36, 0.1, 0.5) + sw.w * vec3(0.75, 0.14, 0.04) + seat_data[i].z * vec3(0.04, 0.5, 0.19);
            sector_tint += (colour * 0.18 + vec3(0.005, 0.01, 0.013)) * area;
            vec3 marker = seat_data[i].w > 1.5 ? vec3(0.15, 0.54, 0.42) : seat_data[i].w > 0.5 ? vec3(0.55, 0.38, 0.13) : vec3(0.12, 0.16, 0.17);
            sector_edge += outline * (colour * 0.18 + marker * 0.30);
            // Outside the authored frame (2.65) and full card field (2.25),
            // inside the physical rim. Local metre coordinates preserve the scale for all seats.
            float strip = smoothstep(2.70, 2.77, local.y) * (1.0 - smoothstep(3.01, 3.10, local.y))
                * (1.0 - smoothstep(2.55, 2.85, abs(local.x)));
            if (strip > 0.0 && detail > 0.0 && affinity_border_strength > 0.0) {
            float waves = pow(0.5 + 0.5 * sin(local.x * 10.0 + local.y * 28.0 + t * 2.0), 6.0);
            float veins = pow(0.5 + 0.5 * sin(local.x * 17.0 + sin(local.y * 24.0) * 2.0), 10.0);
            float embers = pow(0.5 + 0.5 * sin(local.x * 23.0 - local.y * 31.0 - t * 3.0), 14.0);
            float etching = pow(0.5 + 0.5 * cos(local.x * 15.0), 12.0);
            affinity_border += strip * (
                sw.x * vec3(0.42, 0.32, 0.14) * (0.14 + etching * 0.60)
                + sw.y * vec3(0.035, 0.25, 0.39) * (0.14 + waves * 0.65)
                + sw.z * vec3(0.21, 0.055, 0.27) * (0.16 + veins * 0.50)
                + sw.w * vec3(0.47, 0.085, 0.025) * (0.14 + embers * 0.75)
                + seat_data[i].z * vec3(0.04, 0.28, 0.11) * (0.14 + veins * 0.65));
            }
        }
        tone = vec3(0.0);
    }
    float field_amount = field_mask * (field_stone_enabled ? field_stone_strength : 0.0);
    // Keep global texture axes aligned with the mesh tangent frame. The joints
    // follow seat-local slabs; relief slopes return to those global UV axes.
    vec2 stone_uv = mix(UV * vec2(2.3, 1.5), ground * 0.36, field_amount);
    bool duel = honed_duel_court && seat_count == 0;
    // Honing is local to the compass. Feather into the two coloured courts;
    // a hard radial mask would look like a second plate laid on top of the table.
    float honed = duel ? 1.0-smoothstep(2.72,4.35,seal_r) : 0.0;
    vec2 slabs = field_position / vec2(1.65, 1.10);
    slabs.x += mod(floor(slabs.y), 2.0) * 0.5;
    vec2 joint_distance = min(fract(slabs), 1.0 - fract(slabs));
    vec2 joint_filter = max(fwidth(slabs), vec2(0.002));
    vec2 joint_cover = smoothstep(vec2(0.006), vec2(0.006) + joint_filter, joint_distance);
    float joints = 1.0 - min(joint_cover.x, joint_cover.y);
    float mineral = fract(sin(dot(floor(slabs), vec2(12.9898, 78.233))) * 43758.5453);
    // Warm, varied cut slate belongs to the confluence field, not a cyan painted board.
    // Preserve the original response outside that scoped field and in other themes.
    vec3 slate = texture(stone, stone_uv).rgb;
    // Compress the grain around the tile's median linear colour. Keep its veins
    // and UV registration without changing the shared stone texture's import.
    slate = mix(slate,vec3(.038,.053,.061),.34*honed);
    vec3 base = slate * mix(vec3(0.38, 0.52, 0.64), vec3(0.53, 0.51, 0.47), field_amount);
    base *= 1.0 + field_amount * ((mineral - 0.5) * 0.14 - joints * 0.34);
    vec3 orm = texture(stone_orm, stone_uv).rgb;
    vec4 terrain = seat_ground.y >= 0.0 ? strata_near : strata_far;
    float strength = duel ? terrain.w * smoothstep(0.035, 0.38, abs(seat_ground.y)) : 0.0;
    vec4 strata = vec4(0.0);
    vec2 cut_tilt = vec2(0.0);
    // A continuous charcoal slab crosses both seats. Mineral colour comes to the surface
    // along its shoulders; the edge is geological, not a mask ending on the centre line.
    float shore = 1.0;
    if (duel) {
        float radius = length(seat_ground / vec2(9.7,5.6));
        // Finish the transition under the card rows. A radial fade alone also erased
        // the five material identities inside the courts, especially in the Low tier.
        shore = max(smoothstep(.46,1.07,radius),smoothstep(.76,2.28,abs(seat_ground.y)));
        float grain = dot(base,vec3(.25,.56,.19));
        base = mix(grain*vec3(.78,.87,.89),base,shore);
    }
    float condition = seat_ground.y >= 0.0 ? strata_life.x : strata_life.y;
    if (strength > 0.001) {
        strata = seat_stratum(duel_strata, seat_ground, terrain);
        // Only the last outer course is left rough. The shoulders and both card rows are
        // dressed from the same slab; there is no bright rectangular mat behind each hand.
        float bank = smoothstep(.69,.97,max(abs(seat_ground.x)/11.0,abs(seat_ground.y)/7.0));
        float tooth = mix(.34,.68,bank);
        vec3 body = stratum_body(seat_ground, terrain);
        vec3 folded = mix(body,strata.rgb,tooth);
        float weathering = max(-condition, 0.0) * (1.0 - smoothstep(0.28, 0.63, strata.a));
        vec3 pigment = mix(folded, vec3(dot(folded, vec3(.30,.56,.14))), weathering * 0.65);
        pigment *= (0.84 + 1.45 * dot(base, vec3(.30,.56,.14))) * (1.0 + condition * (0.12 + 0.34 * strata.a));
        // Matte card courts; reserve the richest mineral contrast for the approach and perimeter.
        float desk = 1.0 - smoothstep(-.75, .06, court);
        // Keep a continuous blue-black slate matrix. The public colour is a mineral
        // inclusion, not a wash of paint that changes the material of every card row.
        float luma = dot(pigment, vec3(.27,.59,.14));
        pigment = mix(vec3(luma), pigment, mix(.81,.63,desk));
        // Honing leaves native slate grain between the seams, even where a seat has colour.
        vec3 dressed = base * vec3(.65,.48,.44) + pigment * mix(.15,.31,bank);
        // The neutral slate is already teal. Give the tidal bench a blue-black body
        // rather than making its pale contour lines brighter to distinguish it.
        float tidal = float(abs(terrain.x-1.0)<.5);
        if (terrain.z>.001) {
            tidal = mix(tidal,float(abs(terrain.y-1.0)<.5),secondary_island(seat_ground,terrain.z));
        }
        dressed *= mix(vec3(1.0),vec3(.51,.66,1.08),tidal);
        base = mix(base,dressed,strength*mix(.036,1.0,shore));
        if (detail > 0.0) {
            vec4 response = seat_stratum(cutstone_response, seat_ground, terrain);
            cut_tilt = (response.rg * 2.0 - 1.0) * (seat_ground.y < 0.0 ? -1.0 : 1.0)
                * strength * mix(.72,1.05,bank);
            orm.r *= mix(1.0,response.b,strength);
            orm.g = mix(orm.g,clamp(response.a - max(condition,0.0)*.09,.32,.94),strength);
        }
    }
    base *= mix(vec3(1.0), vec3(.68,.90,1.25), honed);
    NORMAL_MAP = texture(stone_normal, stone_uv).rgb;
    NORMAL_MAP.rg = clamp(NORMAL_MAP.rg + cut_tilt*.5, vec2(.01), vec2(.99));
    NORMAL_MAP.rg = mix(NORMAL_MAP.rg, vec2(.5), .52*honed);
    if (field_amount > 0.0 && detail > 0.0 && field_relief_strength > 0.0) {
        // A shallow static chamfer beside the existing grout, never new geometry.
        // fwidth filters the edge at overview distance instead of adding tiny noise.
        vec2 bevel = joint_cover * (1.0 - smoothstep(vec2(0.012), vec2(0.065) + joint_filter, joint_distance))
            * sign(vec2(0.5) - fract(slabs));
        vec2 slope = field_tangent * bevel.x + field_outward * bevel.y;
        NORMAL_MAP.rg = clamp(NORMAL_MAP.rg - slope * (0.5 * field_amount * field_relief_strength), vec2(0.0), vec2(1.0));
    }
    NORMAL_MAP_DEPTH = detail * stone_normal_strength;
    AO = orm.r * (1.0 - joints * field_amount * 0.12);
    // Preserve stone contrast instead of covering it with a constant pastel tint.
    sector_tint = mix(sector_tint, sector_tint * (base * 2.4 + vec3(0.15)), field_amount);
    // Inlaid brass on the duel courts, not bright gold rails competing with card frames.
    // Match the four tapered stops of the imported stone moulding. Feather the floor
    // finish back underneath the cards rather than leaving a second, painted rectangle.
    float court_finish = max(smoothstep(3.18,3.45,abs(ground.x)),smoothstep(.70,1.76,abs(ground.y)));
    if (duel) {
        engraving *= 0.46 * court_finish;
        // The honed finish below owns its compass. Do not add the legacy emissive rings.
        seal = 0.0; diamond = 0.0; rings = 0.0; line = 0.0;
    }
    ALBEDO = base + engraving * vec3(.21,.15,.075) + seal * vec3(.016,.055,.065) + diamond * vec3(.32,.24,.11) + sector_tint + sector_edge * 0.5 + tone * edge * 0.22 + border * vec3(0.3, 0.23, 0.12) + line * vec3(0.17, 0.14, 0.08);
    // Shared confluence fields follow their public controller, never the viewer's legacy near/far mix.
    float blue_wetness = seat_count > 0 && field_stone_enabled
        ? field_amount * field_blue * field_wetness_strength : w.y * edge;
    ROUGHNESS = clamp(orm.g - blue_wetness * 0.18 + joints * field_amount * 0.06, 0.45, 0.92);
    METALLIC = border * .5;
    SPECULAR = 0.22;
    if (duel) {
        // Two recessed writing surfaces. Keep the original veins but quiet the tooth of the slate.
        float inset = (1.0 - smoothstep(-0.16, -0.035, court)) * court_finish;
        float bevel = (1.0 - smoothstep(0.025, 0.08 + fwidth(court), abs(court + 0.085))) * court_finish;
        ALBEDO = max(vec3(0.0), ALBEDO - base * (vec3(0.46, 0.32, 0.28) * inset));
        ALBEDO *= 1.0 - 0.28 * bevel;
        // Keep the fine grain honed, but don't polish away the broader geological steps.
        NORMAL_MAP_DEPTH *= mix(1.0, mix(.43,.85,strength), inset);
        ROUGHNESS = mix(ROUGHNESS, 0.81, inset * 0.76);
        float aa = max(.003,.5*fwidth(seal_r));
        vec2 q = abs(ground);
        vec2 tip = vec2(q.x-7.30, ground.y);
        float stop = scribe(abs(tip.x)+abs(tip.y)-.14,.011,aa);
        float wire = scribe(ground.y,.012,aa)*step(q.x,7.16);
        wire = max(wire,scribe(ground.x,.009,aa)*step(seal_r,2.93)*.65);
        // Paired inlays on the inner and outer orbits; a fine single cut between them.
        float radius = seal_r<1.82 ? 1.40 : (seal_r<2.62 ? 2.28 : 2.90);
        float d = seal_r-radius;
        float paired = step(.1,abs(radius-2.28));
        float half_band = mix(.011,.026,paired);
        float bed = scribe(d,half_band+.017,aa);
        float face = scribe(d,half_band,aa);
        float burnish = scribe(d+half_band*.65,.008,aa)*face;
        // The inner witness line is tarnished; only the outer binding was polished through.
        float tracer = paired*scribe(d-.137,.009,aa)*mix(.58,.86,step(2.62,radius));
        vec2 radial = ground/max(.01,seal_r);
        float tooth = clamp(.72+.35*orm.r-.22*orm.g,.55,1.0);
        ALBEDO *= 1.0-.65*bed;
        ALBEDO = mix(ALBEDO,vec3(.019,.078,.103)*tooth,face);
        ALBEDO = mix(ALBEDO,vec3(.078,.149,.168)*tooth,burnish*.68);
        ALBEDO = mix(ALBEDO,vec3(.134,.101,.068)*tooth,tracer);
        // The worn metal has less grain than the slate. Keep the shoulder normal in the
        // lighting path rather than painting a fixed light direction or adding emission.
        vec2 cut = mix(NORMAL_MAP.rg,vec2(.5),face*.75);
        NORMAL_MAP.rg = clamp(cut+radial*clamp(d/half_band,-1.0,1.0)*bed*.18,vec2(.01),vec2(.99));
        METALLIC = max(METALLIC,max(face*.51,tracer*.68));
        ROUGHNESS = mix(ROUGHNESS,mix(.56,.37,burnish),face);
        ROUGHNESS = mix(ROUGHNESS,.46,tracer);
        // Leave exposed stone between the compass collar and the raised court lips.
        float rim = scribe(seal_r-.283,.012,aa);
        float disk = 1.0-smoothstep(.274-aa,.274+aa,seal_r);
        ALBEDO = mix(ALBEDO,vec3(.013,.029,.037)*(.65+.53*orm.r),disk*.83);
        float heart = 1.0-smoothstep(-aa,aa,max(max(q.x,q.y)-.228,.228-length(q-vec2(.228))));
        float brass = max(max(stop,rim),max(wire*(1.0-disk),heart));
        vec3 bronze = mix(vec3(.17,.103,.043),vec3(.31,.197,.078),heart*step(0.0,ground.x*ground.y));
        ALBEDO = mix(ALBEDO,bronze*(.82+.30*orm.r),brass);
        METALLIC = max(METALLIC,.67*brass);
        ROUGHNESS = mix(ROUGHNESS,.38,brass);
    }
    EMISSION = sector_edge * 0.4 + tone * edge * (current * (w.y + w.w) + roots * green) * detail * 0.8 * (1.0 - strength)
        + vec3(0.04, 0.21, 0.23) * rings * circle_mask * detail
        + affinity_border * detail * affinity_border_strength;

    // A flat textile must not mix in the displaced habitat normals or water reflections.
    if (!tailored && habitat_count >= 2) {
        float cover; vec2 plot; int parcel=habitat_parcel(seat_ground,plot,cover);
        vec4 climate=habitat_climate[parcel];
        if (cover*climate.w > .001) {
            vec4 ink=habitat_ink[parcel];
            vec4 geology=habitat_geology[parcel];
            vec4 district=habitat_district[parcel];
            bool quartz_waste=habitat_quartz_waste(geology,district);
            district=habitat_ground_district(district,geology,quartz_waste);
            vec2 water_optics=vec2(0.0);
            float clock_s=TIME*motion;
            vec4 finish;
            // Replace the dry substrate only for single-colour shared parcels. Mixed seats
            // (including wooded islands), neutral districts and both duel halves keep their map.
            if (quartz_waste && district.y>=1.0) {
                finish=district_finish(plot,2,climate.z,climate.y,0.0,district.w,clock_s,detail);
            } else if (habitat_count>2 && climate.x>0.0 && dot(ink,vec4(1.0))==0.0) {
                finish=shared_forest_floor(plot+dgr_key(climate.z),climate.y,clock_s,detail);
            } else if (habitat_count>2 && ink.w>0.0 && climate.x+dot(ink.xyz,vec3(1.0))==0.0) {
                finish=shared_lava_floor(plot+dgr_key(climate.z),climate.y,clock_s,detail);
            } else {
                finish=biome_finish(plot,ink,climate.x,climate.y,climate.z,clock_s,detail,geology,water_optics);
            }
            if (district.y>0.0 && (!quartz_waste || district.y<1.0)) {
                finish=mix(finish,district_finish(plot,int(district.x),climate.z,climate.y,0.0,district.w,clock_s,detail),district.y);
            }
            float quartz_glint=0.0;
            if (geology.z>0.0) {
                vec3 fault=dgr_quartz(plot,climate.z,quartz_waste);
                float quartz=habitat_quartz_strength(geology);
                finish=dgr_quartz_finish(finish,fault,quartz,quartz_waste);
                water_optics.x*=1.0-.88*quartz*fault.y;
                quartz_glint=quartz*fault.y*(.12+.49*fault.z)*(1.0-district.z);
            }
            finish=district_snow(plot,climate.z,climate.y,district.z,finish);
            // Keep the original stone pores, field wetness and engravings beneath the terrain.
            float amount=cover*smoothstep(0.0,.87,climate.w);
            float pore_light=dot(base,vec3(.27,.57,.16));
            vec3 landscape=finish.rgb*(.82+clamp(pore_light*3.2,0.0,.32));
            int motifs=int(habitat_motifs[parcel]);
            if(motifs != 0) {
                float vein=sin(plot.x*2.1+plot.y*.86+climate.z+1.6*sin(plot.y*2.8));
                if ((motifs & 1)!=0) { landscape+=vec3(.025,.036,.044)*smoothstep(.55,.99,vein); }
                if ((motifs & 2)!=0) { landscape*=1.0-.24*smoothstep(.72,.96,vein); }
                if ((motifs & 4)!=0) { landscape+=vec3(.053,.029,.012)*smoothstep(.92,.99,-vein); }
            }
            ALBEDO=mix(ALBEDO,landscape,amount*.93);
            ROUGHNESS=clamp(ROUGHNESS+(finish.a-.70)*amount,.26,.97);
            if (quartz_glint>0.0) { SPECULAR=mix(SPECULAR,.48,quartz_glint*amount); }
            NORMAL_MAP.rg=mix(NORMAL_MAP.rg,vec2(.5),amount*.52);
            vec3 surface_n=normalize(cross(dFdx(VERTEX),dFdy(VERTEX)));
            NORMAL=normalize(mix(NORMAL,faceforward(surface_n,-NORMAL,surface_n),amount*.78));
            float wet=water_optics.x*amount*(1.0-district.y)*(1.0-district.z)*detail;
            if(wet>.001) {
                float flow=TIME*motion;
                vec2 q=plot*2.75+vec2(climate.z*.034,-climate.z*.019);
                vec2 bend=vec2(sin(q.y*.89+.31*flow),sin(q.x*1.17-.26*flow));
                vec2 ripple=q+.68*bend;
                // Two refracted wave trains focus into a broken lattice on the shallow bed.
                float lens=cos(ripple.x*2.2+.38*flow)+cos(ripple.y*2.7-.48*flow)+.45*sin(dot(ripple,vec2(1.7,1.4))+.27*flow);
                float footprint=clamp(fwidth(lens),.025,.38);
                float light_band=1.0-smoothstep(.025,.11+footprint,abs(lens));
                ALBEDO+=vec3(.095,.22,.186)*light_band*water_optics.y*wet*habitat_caustics;
                // Gloss is on the moving interface, independent from the light painted on the bed.
                float gloss=wet*habitat_reflection;
                vec3 rippled=normalize(NORMAL + TANGENT*(.13*bend.x+.07*sin(ripple.y*2.2)) + BINORMAL*(.12*bend.y+.045*cos(ripple.x*2.7)));
                NORMAL=normalize(mix(NORMAL,rippled,gloss));
                SPECULAR=mix(SPECULAR,.52,gloss);
                ROUGHNESS=mix(ROUGHNESS,.16+.09*(1.0-water_optics.y),gloss);
                // A seat-local sky reflection for shared play; never change the scene's global lighting.
                // The duel also retains its native sky/High screen-space reflection contribution.
                vec3 reflected=(INV_VIEW_MATRIX*vec4(reflect(-VIEW,NORMAL),0.0)).xyz;
                float fresnel=.035+.30*pow(1.0-clamp(dot(NORMAL,VIEW),0.0,1.0),4.0);
                vec3 sky=mix(vec3(.51,.58,.59),vec3(.10,.24,.36),smoothstep(.03,.85,reflected.y));
                ALBEDO=mix(ALBEDO,sky,gloss*fresnel);
            }
        }
    }

    if (tailored) {
        bool polygon = seat_count > 0;
        vec2 edge_m = world_extent-abs(ground);
        float hem = min(edge_m.x, edge_m.y);
        float edge_aa = clamp(fwidth(hem), .005, .05);
        float along = edge_m.x < edge_m.y ? ground.y : ground.x;
        float stitches = scribe(hem-.81,.014,edge_aa) * smoothstep(-.6,.12,cos(along*48.0));
        float piping = scribe(hem-.68,.03,edge_aa) + scribe(hem-.31,.018,edge_aa);
        float wood = polygon ? 0.0 : 1.0-smoothstep(.66,.72,hem);
        float gilding = polygon ? 0.0 : max(engraving,clamp(stitches+piping,0.0,1.0));
        float lit = step(.5,acting_side*sign(ground.y));
        float gleam = .75+.25*cos(t*6.0+ground.x*.88);
        // The cast stone lip covers the original hairline. Light the inner edge instead,
        // with two small diamond studs to mark the acting side even without animation.
        float inset = court+.128;
        float bevel = scribe(inset,.018,edge_aa);
        float halo = exp(-abs(inset)*12.0);
        vec2 stud = vec2(abs(ground.x+.45)-6.37, abs(ground.y)-.73);
        float diamond_inlay = 1.0-smoothstep(.095,.125,dot(abs(stud),vec2(1.0)));
        float pulse = polygon ? 0.0 : lit*(gleam*(.75*bevel+.11*halo) + .94*diamond_inlay);
        vec3 dye, slopes, lights;
        float gloss, foil;
        vec2 pattern = polygon ? .5 + p*vec2(.318,.5) : UV;
        textile(pattern, ground, 1.0-abs(dot(NORMAL,VIEW)), wood, gilding, pulse, dye, slopes, lights, gloss, foil);
        // Preserve public affinity and seat priority without painting a bright landscape behind text.
        float fringe = polygon ? .09 : .018 + .075*smoothstep(5.2,6.8,abs(ground.y));
        ALBEDO = dye + min(ALBEDO,vec3(.4))*fringe + tone*.009 + sector_edge*.6 + sector_tint*.12;
        // Emboss the existing inlay mask, not the card faces. Sample opposite sides
        // at the same mip as the thread so distant stitches fade without hard edges.
        if (detail > 0.0) {
            vec2 texel = 1.0 / vec2(textureSize(embroidery, 0));
            vec2 dx = vec2(texel.x, 0.0);
            vec2 dy = vec2(0.0, texel.y);
            vec2 ridge = vec2(texture(embroidery, pattern-dx).r - texture(embroidery, pattern+dx).r,
                              texture(embroidery, pattern+dy).r - texture(embroidery, pattern-dy).r);
            slopes.xy = clamp(slopes.xy + vec2(.32, -.32) * ridge, vec2(.01), vec2(.99));
            // Tight contact shade beside the stitch, a satin highlight on its crown.
            float shoulder = min(1.0, length(ridge));
            float crown = smoothstep(.04, .7, foil);
            ALBEDO *= 1.0 - .38 * shoulder * (1.0-crown);
            gloss = clamp(gloss + .14 * shoulder - .06 * crown, .24, 1.0);
        }
        NORMAL_MAP = slopes;
        NORMAL_MAP_DEPTH = .34*detail;
        ROUGHNESS = gloss;
        METALLIC = foil;
        SPECULAR = .31;
        EMISSION = lights + sector_edge*.62 + affinity_border*.42;
        if (pile_dock) {
            // Quiet the embroidered edge behind the two seats' pile columns. The rail is a
            // single backing, not a grid of empty slots. Actual wells belong to TabletopZones3D.
            vec2 dock = ground - vec2(8.93,-1.14);
            float tray = rounded_box(dock, vec2(1.69,4.40));
            float well = 1.0-smoothstep(-.02,.03,tray);
            float outer = scribe(tray,.022,edge_aa);
            float seam = scribe(ground.y+.71,.012,edge_aa)*(1.0-smoothstep(1.29,1.53,abs(dock.x)));
            float piping_mask = max(outer,seam);
            vec3 insert = mix(felt.rgb*.31, vec3(.012,.018,.026),.58) * (.7+.3*smoothstep(.0,.22,-tray));
            if (OUTPUT_IS_SRGB) { insert = sqrt(insert); }
            ALBEDO = mix(mix(ALBEDO,insert,well),metal_thread.rgb*.38,piping_mask);
            EMISSION = EMISSION*(1.0-well) + metal_thread.rgb*piping_mask*.085;
            ROUGHNESS = mix(ROUGHNESS,.8,well) - piping_mask*.16;
            METALLIC = mix(METALLIC,.08,well) + piping_mask*.28;
        }
    }
}
