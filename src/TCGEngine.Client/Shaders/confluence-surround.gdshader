// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
uniform float surround_exposure = 1.0;
render_mode diffuse_burley;
#include "res://Shaders/duel-strata.gdshaderinc"
#include "res://Shaders/living-biomes.gdshaderinc"
#include "res://Shaders/district-ground.gdshaderinc"
#include "res://Shaders/shared-ground-finish.gdshaderinc"
#include "res://Shaders/seat-hinterland.gdshaderinc"

uniform sampler2D stone : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D stone_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D stone_orm : filter_linear_mipmap, repeat_enable;
uniform vec3 stone_tint : source_color = vec3(0.16, 0.21, 0.24);
uniform vec3 distant_tint : source_color = vec3(0.006, 0.009, 0.014);
uniform float table_radius = 13.8;
uniform float focus_strength : hint_range(0.0, 1.0) = 1.0;
uniform float normal_strength : hint_range(0.0, 1.0) = 0.6;
varying vec2 ground_offset;

void vertex() {
    // Metres relative to this floor's centre, including the authored node scale.
    ground_offset = (MODEL_MATRIX * vec4(VERTEX, 0.0)).xz;
    if(country_count>=2) {
        int s; int next; float joint;
        float beyond=country_banks(ground_offset,s,next,joint);
        if(beyond>0.0){
            float h=country_height(ground_offset,s);
            if(joint>.001){h=mix(h,country_height(ground_offset,next),joint);}
            VERTEX.y+=h*smoothstep(1.0,8.0,beyond);
        }
    }
}

void fragment() {
    // Begin beyond the table's circumscribed radius, never beneath playing fields.
    float distant = smoothstep(table_radius + 0.8, table_radius + 12.0, length(ground_offset));
    float quiet = distant * focus_strength;
    vec2 stone_uv = UV * vec2(26.181818, 24.0);
    ALBEDO = mix(texture(stone, stone_uv).rgb * stone_tint, distant_tint, quiet);
    vec4 seat = ground_offset.y >= 0.0 ? strata_near : strata_far;
    float reach = seat.w * smoothstep(.05,.70,abs(ground_offset.y)) * (1.0 - quiet);
    if (reach > 0.001) {
        // The exposed floor echoes the table without carrying the playing grid beyond its rim.
        vec2 outcrop = vec2(sin(ground_offset.x * .105) * 10.6, sign(ground_offset.y) * (2.9 + 2.7 * sin(abs(ground_offset.y) * .28)));
        ALBEDO = mix(ALBEDO, seat_stratum(duel_strata, outcrop, seat).rgb * .21, .60 * reach);
    }
    NORMAL_MAP = vec3(.5, .5, 1.0);
    vec2 basalt = vec2(1.0, .92);
    if (normal_strength > 0.0) {
        NORMAL_MAP = texture(stone_normal, stone_uv).rgb;
        basalt = texture(stone_orm, stone_uv).rg;
    }
    float exposed_stone = 1.0 - distant;
    NORMAL_MAP_DEPTH = normal_strength * (1.0 - quiet * 0.82);
    ROUGHNESS = 0.92;
    SPECULAR = 0.12;
    if(country_count>=2){
        int s; int next; float joint;
        float beyond=country_banks(ground_offset,s,next,joint);
        if(beyond>-.35){
            float t=TIME*country_motion;
            vec4 finish=country_coat(ground_offset,s,t);
            if(joint>.001){finish=mix(finish,country_coat(ground_offset,next,t),joint);}
            float land=smoothstep(-.35,.65,beyond);
            exposed_stone *= 1.0 - land;
            // Atmospheric perspective: the horizon stays readable behind HUD text, not pitch black.
            float mist=smoothstep(7.0,42.0,beyond)*.75;
            vec3 haze=vec3(.033,.054,.067);
            ALBEDO=mix(ALBEDO,mix(finish.rgb*.39,haze,mist),land);
            ROUGHNESS=mix(ROUGHNESS,max(finish.a,.42),land);
            NORMAL_MAP_DEPTH*=1.0-.70*land;
            vec3 face=normalize(cross(dFdx(VERTEX),dFdy(VERTEX)));
            NORMAL=normalize(mix(NORMAL,faceforward(face,-NORMAL,face),land*.85));
        }
    }
    // Keep the authored basalt response off the surrounding biomes and horizon.
    AO = mix(1.0, basalt.r, .55 * exposed_stone);
    ROUGHNESS = mix(ROUGHNESS, clamp(basalt.g, .58, .98), .75 * exposed_stone);
    ALBEDO *= surround_exposure;
}
