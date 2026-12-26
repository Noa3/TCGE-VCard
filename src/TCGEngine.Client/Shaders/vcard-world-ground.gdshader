// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley, specular_disabled;

// The ground of the World's surroundings: the floor of the pit round the deck, between and behind the audience. It is
// only drawn while a World is in play. Its picture is the World's floor pattern (vcard-world.gdshaderinc) at a larger
// scale and stronger, fading into the dark with distance; the wave of a change runs over it.
#include "res://Shaders/vcard-world-floor.gdshaderinc"

uniform float motion = 1.0;
uniform vec4 ground : source_color = vec4(0.010, 0.012, 0.018, 1.0);
uniform vec2 deck_half = vec2(8.9, 6.7);

varying vec3 world;
void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
    vec2 p = world.xz;
    World w = world_at(p);
    float t = TIME * motion;
    vec2 pat = world_pattern(p, w.pattern * vec4(1.0, 1.6, 1.0, 1.0), t);
    float off = length(max(abs(p) - deck_half, 0.0));
    float near = exp(-off * 0.07);
    vec3 colour = mix(w.a, w.b, step(0.5, pat.y));
    ALBEDO = mix(ground.rgb, w.b * 0.06, w.strength);
    ROUGHNESS = 0.8;
    vec3 view = normalize(world - CAMERA_POSITION_WORLD);
    vec3 painted = world_floor(p, w, 1.6, -view.xz / max(-view.y, 0.35) * 0.6, t);
    EMISSION = (colour * 0.10 * pat.x * w.pattern.z * near + painted * 0.75 * near + w.a * 0.02) * w.strength * world_level() + w.c * w.crest * 1.4;
}
