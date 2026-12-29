// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// The surface every piece of the VCard set shares: the baked sheet of the art tools' VCardStage/set.py (or the sheet with the
// pads' tops) and its light mask. The seat's colour, its level and the combat flash come per instance, so one material
// serves both halves of the stage.

#include "res://Shaders/vcard-beat.gdshaderinc"
#include "res://Shaders/vcard-world.gdshaderinc"

uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D light_map : filter_linear_mipmap_anisotropic, repeat_disable;
uniform float motion = 1.0;
uniform float energy = 1.6;                 // LED lines
uniform float neon = 1.0;                   // and above white where the glow takes them up; 1 without a glow
uniform float pixel_energy = 0.55;          // the hexagonal pixels under the glass
uniform float lift = 1.0;                   // brightens dark metal far from the key light

uniform vec2 deck_half = vec2(8.9, 6.7);

instance uniform vec4 tone : source_color = vec4(0.37, 0.84, 1.0, 1.0);
instance uniform float level = 1.0;         // .45 while the other seat acts, 1 on turn
instance uniform float flash = 0.0;         // the combat moment, decaying
instance uniform vec4 pool = vec4(0.0, 0.0, 1.0, 0.0); // a spotlight on the piece: world x, z, size, strength

varying vec3 world;

void set_surface(vec2 uv, float time, out vec3 albedo, out vec3 glow, out vec3 orm, out vec3 bump) {
    albedo = texture(albedo_map, uv).rgb * lift;
    orm = texture(orm_map, uv).rgb;
    bump = vec3(texture(normal_map, uv).rg, 1.0);
    vec3 light = texture(light_map, uv).rgb;
    float t = time * motion;
    vec3 seat = mix(tone.rgb, finale.rgb, finale.a);
    float wave = 0.5 + 0.5 * mix(sin((world.x + world.z) * 1.6 - t * 1.3 + light.b * 2.0),
                                 sin((world.x + world.z) * 1.6 - beat.x * PI * 0.5 + light.b * 2.0), beat.y);
    float twinkle = 0.70 + 0.30 * sin(t * (0.8 + 2.4 * light.b) + light.b * 39.0);
    vec2 d = (world.xz - pool.xy) / max(pool.z, 0.01);
    float spot = exp(-dot(d, d) * 1.3) * pool.w;
    vec3 white = mix(vec3(1.0), seat, 0.45);
    World w = world_at(world.xz);
    vec3 lines = mix(seat, w.a, w.strength * 0.22);
    vec3 dots = mix(seat, world_pick(w, light.b), w.strength * 0.8);
    // The barricade's rail carries the light that runs round the deck once a bar.
    float away = length(max(abs(world.xz) - deck_half, 0.0));
    float run = away > 0.05 && away < 1.0 ? rail_run(world.xz, deck_half) : 0.0;
    glow = mix(lines, vec3(1.0), 0.35 * run) * light.r * energy * neon * (max(level, show.w) * (1.0 + 0.16 * beat.z * beat.y) + 1.4 * flash + 1.5 * run)
         + mix(dots, white, step(0.88, light.b)) * light.g * pixel_energy * ((0.22 + 0.62 * wave * wave) * twinkle * level + 2.2 * flash)
         + white * spot * (0.075 * level * (0.93 + 0.07 * sin(t * 1.4)) + 0.55 * flash);
    glow = glow * world_level() + w.c * w.crest * (0.4 * light.r + 1.6 * light.g);
}
