// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley;
#include "res://Shaders/seat-reveal.gdshaderinc"

uniform sampler2D slate : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D slate_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D slate_orm : filter_linear_mipmap, repeat_enable;
varying vec3 bank_position;

void vertex() { bank_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
    if (reserved_for_die(bank_position)) discard;
    // Keep the actual stepped profile legible: the sheltered foot stays damp,
    // the high cut faces dry out. No screen-space lines or painted shadows.
    vec2 uv = UV * .58;
    vec3 stone = texture(slate, uv).rgb;
    vec3 orm = texture(slate_orm, uv).rgb;
    // The exposed upper blocks are worn across the crown. Preserve grain on
    // the low courses and the wet face, especially along the waterline.
    float worn = smoothstep(.390, .470, bank_position.y);
    stone = mix(stone, vec3(.038,.053,.061), .48*worn) * (1.0 - .24*worn);
    float dry = smoothstep(.10, .34, bank_position.y + (stone.g - .053) * .32);
    ALBEDO = stone * mix(vec3(.36,.32,.28), vec3(.94,.61,.49), dry);
    NORMAL_MAP = texture(slate_normal, uv).rgb;
    NORMAL_MAP_DEPTH = mix(.36, .76, dry) * (1.0 - .30*worn);
    AO = orm.r;
    ROUGHNESS = clamp(orm.g * mix(.63, 1.04, dry), .38, .91);
    SPECULAR = mix(.40, .30, dry);
    METALLIC = 0.0;
}
