// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

#include "res://Shaders/seat-reveal.gdshaderinc"
uniform sampler2D pigment_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D grain_map : hint_normal, filter_linear_mipmap, repeat_enable;
uniform vec4 pigment : source_color = vec4(1.0);
uniform float grain = 0.0;
uniform float roughness = 1.0;
uniform float metallic = 0.0;
varying vec3 bank_position;
void vertex() { bank_position = (MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
void fragment() {
    if (reserved_for_die(bank_position)) discard;
    ALBEDO = texture(pigment_map,UV).rgb*pigment.rgb;
    ROUGHNESS = roughness;
    METALLIC = metallic;
    if (grain>0.0) { NORMAL_MAP=texture(grain_map,UV).rgb; NORMAL_MAP_DEPTH=grain; }
}
