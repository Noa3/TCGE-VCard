// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Shaders/vcard-rig.gdshaderinc"
#include "res://Shaders/vcard-world.gdshaderinc"

// The light of the moving heads in the haze (one MultiMesh of cones). They lean outwards over the audience, never over
// the cards. UV.y runs from the lamp (0) to the far end (1); the edges fade by the angle the cone is seen at.

uniform vec4 near_tone : source_color = vec4(0.37, 0.84, 1.0, 1.0);
uniform vec4 far_tone : source_color = vec4(1.0, 0.37, 0.58, 1.0);
uniform float motion = 1.0;
uniform float energy = 1.0;
uniform float reach = 9.0;
uniform float spread = 0.62;
uniform float near_turn = 1.0;
uniform float flash_near = 0.0;
uniform float flash_far = 0.0;

varying vec3 tone;
varying float strength;

float custom_pick(vec4 custom) { return custom.r * 3.0 + floor(beat.x * 0.125) * 0.25; }

void vertex() {
    mat3 turn = head_turn(INSTANCE_CUSTOM, TIME * motion);
    float along = UV.y;
    // On the live stages the cone itself stays short of the deck: no haze between the player and a card.
    vec3 p = vec3(VERTEX.x * spread, along * reach * mix(1.0, 0.15, show.z), VERTEX.z * spread);
    vec3 n = normalize(vec3(VERTEX.x, -spread / reach, VERTEX.z));
    VERTEX = turn * p; NORMAL = turn * n;
    float near = INSTANCE_CUSTOM.a;
    float flash = mix(flash_far, flash_near, near);
    vec3 own = mix(mix(far_tone.rgb, near_tone.rgb, near), show_colour(fract(custom_pick(INSTANCE_CUSTOM))), step(fract(INSTANCE_CUSTOM.g * 5.3), mood.w * 0.6));
    World w = world_at(MODEL_MATRIX[3].xz);
    own = mix(own, world_pick(w, fract(INSTANCE_CUSTOM.g * 3.7)), w.strength * 0.8);
    tone = mix(mix(own, finale.rgb, finale.a), vec3(1.0), 0.15 + 0.5 * flash);
    strength = max(mix(1.0 - near_turn, near_turn, near), show.w) * 0.45 + 0.55 + 1.6 * flash;
    // They breathe with the bass (StageRhythm keeps that slow enough), wider than the calm light and never dark.
    // A short cone seen from above piles its light up: a head that leans in to a combat is dimmed.
    strength *= world_level() * show.x * mix(1.0, 0.80 + 0.42 * beat.z, beat.y) * mix(1.0, 0.30, show.z);
}

void fragment() {
    float facing = abs(dot(normalize(NORMAL), normalize(VIEW)));
    // A bright core in a soft sleeve; the haze thins out along the way.
    float body = 0.30 * pow(facing, 1.6) + 0.70 * pow(facing, 7.0);
    // At the open end the interpolated UV can pass 1; a negative base would give no number, and the glow would spread it.
    float fall = pow(max(1.0 - UV.y, 0.0), 1.5) / (0.55 + 5.0 * UV.y) * smoothstep(0.0, 0.015, UV.y);
    ALBEDO = tone * body * fall * strength * energy * 0.75;
}
