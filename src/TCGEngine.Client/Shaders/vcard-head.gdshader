// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "res://Shaders/vcard-set.gdshaderinc"
#include "res://Shaders/vcard-rig.gdshaderinc"

// The moving heads of the light rig (one MultiMesh): the baked lamp, turning in its yoke.

uniform vec4 near_tone : source_color = vec4(0.37, 0.84, 1.0, 1.0);
uniform vec4 far_tone : source_color = vec4(1.0, 0.37, 0.58, 1.0);
varying float near;

void vertex() {
    mat3 turn = head_turn(INSTANCE_CUSTOM, TIME * motion);
    VERTEX = turn * VERTEX; NORMAL = turn * NORMAL; TANGENT = turn * TANGENT; BINORMAL = turn * BINORMAL;
    near = INSTANCE_CUSTOM.a;
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec3 albedo, glow, orm, bump;
    set_surface(UV, TIME, albedo, glow, orm, bump);
    float lens = texture(light_map, UV).r;
    ALBEDO = albedo; AO = orm.r; ROUGHNESS = orm.g; METALLIC = orm.b; NORMAL_MAP = bump;
    World w = world_at(world.xz);
    vec3 lamp = mix(mix(mix(far_tone.rgb, near_tone.rgb, near), finale.rgb, finale.a), w.a, w.strength * 0.8);
    EMISSION = mix(lamp, vec3(1.0), 0.35) * lens * 3.0 * show.x * world_level();
}
