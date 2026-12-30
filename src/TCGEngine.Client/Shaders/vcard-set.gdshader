// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "res://Shaders/vcard-set.gdshaderinc"
#include "res://Shaders/vcard-answers.gdshaderinc"

// A piece of the VCard set that stands still. The pads' tops (`pad` 1) also carry the floor's answers across, faintly,
// so a ring that starts under a card reads as one ring on its way over pad and deck.

uniform float pad = 0.0;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
    vec3 albedo, glow, orm, bump;
    set_surface(UV, TIME, albedo, glow, orm, bump);
    float texel = length(fwidth(world.xz));
    if (pad * answering > 0.0) glow += floor_answers(world.xz, 0.55, texel, vec3(0.0), 0.0) * pad;
    ALBEDO = albedo; EMISSION = glow; AO = orm.r; ROUGHNESS = orm.g; METALLIC = orm.b;
    NORMAL_MAP = bump;
}
