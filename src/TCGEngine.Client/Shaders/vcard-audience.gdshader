// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_lambert, specular_disabled;

// The audience round the VCard stage: MultiMeshes of small figures (the art tools' VCardStage/set.py). The figure's UV says
// what a point belongs to: u .05 body, .25 head, .35 hair, .55 a free arm, .65 the arm with the light stick, .95 the
// stick; v runs up the part. How a figure moves is in vcard-crowd.gdshaderinc: to the music's beat, livelier on its
// seat's turn, with a jump in the combat moment. They stand in the dark: the stage lights their fronts, their own stick their hands and faces, and the
// rows sink into black with distance. No work on the processor.

#include "res://Shaders/vcard-crowd.gdshaderinc"

uniform vec4 near_tone : source_color = vec4(0.37, 0.84, 1.0, 1.0);
uniform vec4 far_tone : source_color = vec4(1.0, 0.37, 0.58, 1.0);
uniform vec4 house : source_color = vec4(0.016, 0.047, 0.086, 1.0);

varying vec3 stick;
varying vec3 stage;
varying float part;
varying float up_part;
varying float depth;

void vertex() {
    vec3 foot = MODEL_MATRIX[3].xyz;
    Fan fan = crowd_fan(INSTANCE_CUSTOM, foot, TIME * motion);
    part = UV.x; up_part = 1.0 - UV.y;
    float lifted = max(VERTEX.y - 0.98, 0.0) * step(0.5, part);
    VERTEX.x += lifted * fan.sway * 0.75;
    VERTEX.z += lifted * fan.fore;
    VERTEX.x += VERTEX.y * fan.lean;
    VERTEX.y += fan.hop;
    VERTEX *= 1.0 - fan.gone;
    VERTEX.y -= 2.0 * fan.gone;
    stick = fan.stick * (0.75 + 0.35 * fan.eager + 0.9 * fan.cheer);
    stage = mix(mix(far_tone.rgb, near_tone.rgb, smoothstep(-0.6, 0.6, foot.z)), finale.rgb, finale.a)
          * (0.55 + 0.45 * fan.eager + 1.8 * fan.cheer) * show.y;
    stage = mix(stage, fan.house * (0.8 + 0.45 * fan.eager), min(fan.house.r + fan.house.g + fan.house.b, 1.0)) * world_level();
    depth = exp(-max(fan.off - 0.9, 0.0) * 0.20);
}

void fragment() {
    vec3 n = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
    if (part > 0.8) {
        ALBEDO = vec3(0.02);
        EMISSION = mix(stick, vec3(1.0), 0.30 * up_part) * (0.7 + 1.5 * up_part) * mix(0.22, 1.0, depth);
    } else {
        vec3 skin = part < 0.15 ? vec3(0.020, 0.022, 0.032) : part < 0.30 ? vec3(0.060, 0.048, 0.046) : part < 0.45 ? vec3(0.030, 0.026, 0.040) : vec3(0.060, 0.048, 0.046);
        vec3 local = normalize((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz * vec3(1.0, 0.0, 1.0));
        float front = clamp(dot(n, -local) * 0.65 + 0.35, 0.0, 1.0);
        float hand = part > 0.6 ? up_part * up_part : part > 0.2 ? 0.16 : 0.05;
        ALBEDO = skin * depth;
        EMISSION = depth * (skin + 0.012) * (stage * front * front * 1.15 + stick * hand * 3.4) + house.rgb * (1.0 - depth) * 0.25;
    }
    ROUGHNESS = 1.0;
}
