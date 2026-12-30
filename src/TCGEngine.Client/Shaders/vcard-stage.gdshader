// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// The floor of the VCard concert stage. Its surface is a finished asset (Assets/VCardStage/textures/floor-*, drawn by
// the art tools' VCardStage/textures.py); this shader only lights it: the viewer's half in cyan, the opponent's in pink, the
// LED lines steady, the hexagonal pixels in slow waves, the light beams that cross onto each live stage, the warm pool
// beside an occupied Backstage slot, and the lighting rig overhead mirrored in the gloss. `calm` holds the pixels down
// where cards lie. Everything that moves takes its time from `motion` (0 with reduced motion and at the lowest quality)
// or, while music plays, from its beat; the hexagons also answer cards and the pointer (vcard-answers.gdshaderinc).
#include "res://Shaders/vcard-beat.gdshaderinc"
#include "res://Shaders/vcard-answers.gdshaderinc"
#include "res://Shaders/vcard-world-floor.gdshaderinc"

uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D orm_map : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D light_map : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D rig_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D calm_map : filter_linear, repeat_disable;

uniform vec4 accent : source_color = vec4(0.37, 0.84, 1.0, 1.0);     // near stage (viewer)
uniform vec4 secondary : source_color = vec4(1.0, 0.37, 0.58, 1.0);  // far stage (opponent)
uniform vec4 world_gold : source_color = vec4(0.89, 0.75, 0.42, 1.0);
uniform vec2 extent = vec2(17.0, 11.0);     // half size of the picture in table units
uniform vec2 deck_half = vec2(8.9, 6.7);
uniform float deck_chamfer = 1.4;
uniform float ring_radius = 4.45;           // the ring of level bars; it ends at the girders
uniform float truss_depth = 3.38;
uniform float emblem_x = 5.0;
uniform float motion = 1.0;
uniform float neon = 1.0;                   // the LED lines above white where the glow takes them up; 1 without a glow
uniform float near_turn = 1.0;
uniform float flash_near = 0.0;
uniform float flash_far = 0.0;
uniform float pixels = 0.75;                // strength of the hexagonal pixels on the whole floor
uniform float backstage_pixels = 0.5;       // and again under the Backstage rows, where the cards lie closest together
uniform float backstage_half_width = 5.6;
uniform float mirror = 1.0;                 // the rig in the gloss; 0 at the lowest quality
uniform float active_depth = 1.78;
uniform float backstage_depth = 4.42;
uniform float backstage_pitch = 2.45;
uniform float lamp_offset = 1.04;
uniform float outer_lamp_clearance = .1;
uniform vec4 lamps_near = vec4(0.0);        // 1 per Backstage slot holding a VTuber, slot order
uniform vec4 lamps_far = vec4(0.0);
uniform float world_x = -6.55;
uniform vec2 screen_half = vec2(1.75, 1.3);

varying vec3 world;

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

// A soft beam from `from` towards `to`: bright along the line, widening with distance, fading at both ends.
float beam(vec2 p, vec2 from, vec2 to, float width) {
    vec2 axis = to - from;
    float len = length(axis);
    vec2 dir = axis / len;
    float t = dot(p - from, dir);
    float across = abs(dot(p - from, vec2(-dir.y, dir.x)));
    float spread = width * (0.18 + 0.82 * clamp(t / len, 0.0, 1.2));
    float along = smoothstep(0.0, len * 0.22, t) * (1.0 - smoothstep(len * 0.90, len * 1.12, t));
    return exp(-pow(across / spread, 2.0)) * along;
}

float lamp(vec2 p, float side, float slot, float lit) {
    float x = side * ((slot - 1.5) * backstage_pitch - lamp_offset - (slot < .5 ? outer_lamp_clearance : 0.0));
    vec2 d = (p - vec2(x, side * backstage_depth)) * vec2(2.4, 0.9);
    return lit * exp(-dot(d, d));
}

float lamps(vec2 p, float side, vec4 lit) {
    return lamp(p, side, 0.0, lit.x) + lamp(p, side, 1.0, lit.y) + lamp(p, side, 2.0, lit.z) + lamp(p, side, 3.0, lit.w);
}

float deck_edge(vec2 p) {
    vec2 a = abs(p) - deck_half;
    float box = length(max(a, 0.0)) + min(max(a.x, a.y), 0.0);
    return max(box, (a.x + a.y + deck_chamfer) * 0.70710678);
}

// The baked mask holds every lamp of the ring's level bars and of the sound wave on the middle line; how many of them
// are on is decided here: by a still pattern without music, by bass and energy with it.
float audio_lamps(vec2 g) {
    float middle = abs(g.y);
    if (middle < 0.275 && abs(g.x) < deck_half.x - 0.5 && distance(g, vec2(emblem_x, 0.0)) > 1.22) {
        float bar = floor(g.x / 0.125);
        float still = 0.05 + 0.17 * abs(sin(bar * 0.47) * cos(bar * 0.171 + 0.4)) + 0.05 * abs(sin(bar * 1.31));
        float played = 0.05 + 0.22 * bar_level(bar, abs(g.x) / deck_half.x);
        return 1.0 - smoothstep(0.0, 0.012, middle - mix(still, played, beat.y));
    }
    float along = length(g) - (ring_radius - 0.30);
    if (along < -0.15 || along > 0.76 || middle > truss_depth - 0.22) return 1.0;
    float angle = atan(g.y, g.x);
    float bar = floor((angle / TAU + 0.5) * 168.0);
    float still = clamp(0.16 + 0.84 * abs(sin(bar * 0.37) * sin(bar * 0.113 + 1.1)) + 0.16 * sin(bar * 1.9), 0.10, 1.0);
    float played = bar_level(bar, abs(sin(angle)) * 1.2);
    return step(floor(along / 0.066) + 0.5, 10.0 * mix(still, played, beat.y));
}

void fragment() {
    vec2 g = world.xz;                          // table units; +z is the viewer's half
    float t = TIME * motion;
    vec3 light = texture(light_map, UV).rgb;
    light.g *= audio_lamps(g);
    vec3 orm = texture(orm_map, UV).rgb;
    vec2 bump = texture(normal_map, UV).rg * 2.0 - 1.0;
    float calm = texture(calm_map, g / (extent * 2.0) + 0.5).r;

    float side = smoothstep(-0.05, 0.05, g.y);
    vec3 near_light = mix(accent.rgb, finale.rgb, finale.a), far_light = mix(secondary.rgb, finale.rgb, finale.a);
    vec3 tint = mix(far_light, near_light, side);
    float turn = max(mix(1.0 - near_turn, near_turn, side), show.w);
    float flash = mix(flash_far, flash_near, side);
    float level = mix(0.62, 1.0, turn);

    // The pixels: a wave running out from the middle and one along the stage, every lamp with a clock of its own.
    float seed = light.b;
    float reach = length(g * vec2(0.8, 1.0));
    // With music the wave leaves the middle every second beat: each lamp swells about once a second, never all at once.
    float wave = 0.5 + 0.5 * mix(sin(reach * 1.25 - t * 1.1 + seed * 1.4), sin(reach * 1.25 - beat.x * PI + seed * 1.4), beat.y);
    wave *= mix(1.0, 0.72 + 0.40 * beat.w, beat.y);
    float drift = 0.5 + 0.5 * mix(sin(g.x * 0.55 + g.y * 0.9 + t * 0.45), sin(g.x * 0.55 + g.y * 0.9 + beat.x * PI * 0.125), beat.y);
    float twinkle = 0.72 + 0.28 * sin(t * (0.7 + 2.2 * seed) + seed * 43.0);
    float burst = flash * (0.55 + 0.9 * exp(-pow((reach - (1.0 - flash) * 9.0) / 2.2, 2.0)));
    float pixel = light.g * ((0.05 + 0.30 * wave * wave + 0.12 * drift) * twinkle * level + 0.95 * burst) * mix(1.0, 0.12, calm);
    float row = (1.0 - smoothstep(1.15, 1.75, abs(abs(g.y) - backstage_depth))) * (1.0 - smoothstep(backstage_half_width, backstage_half_width + 0.9, abs(g.x)));
    pixel *= pixels * mix(1.0, backstage_pixels, row) * show.y;
    vec3 pixel_tint = mix(tint, mix(vec3(0.36, 0.34, 1.0), vec3(1.0), step(0.90, seed)), step(0.72, seed) * 0.55);
    pixel_tint = mix(pixel_tint, show_colour(fract(seed * 17.3)), step(1.0 - 0.42 * mood.w, fract(seed * 7.7)));
    // The World in play takes the pixels, the haze and the gloss; the LED lines keep the seats' colours.
    World w = world_at(g);
    vec2 pat = w.strength > 0.0 ? world_pattern(g, w.pattern, t) : vec2(0.0);
    pixel_tint = mix(pixel_tint, world_dim(world_pick(w, fract(seed * 13.1))), w.strength * 0.85);
    // Under a World the stage's own pixels step back; the World's floor carries the light.
    pixel *= mix(1.0, 0.3, w.strength);
    pixel_tint = mix(pixel_tint, finale.rgb, 0.8 * finale.a);

    // Two beams per stage from the corners, crossing on the live spot; the seat whose turn it is has the brighter pair.
    vec3 line_tint = mix(tint, w.a, w.strength * 0.22);
    float sweep = 0.55 * mix(sin(t * 0.27), sin(beat.x * PI * 0.125), beat.y);
    vec2 corner = deck_half - vec2(0.3, 0.9);
    vec2 live = vec2(0.0, active_depth);
    float beams_near = beam(g, vec2(-corner.x, corner.y + sweep), live, 0.95) + beam(g, vec2(corner.x, corner.y - sweep), live, 0.95);
    float beams_far = beam(g, vec2(corner.x, -corner.y - sweep), -live, 0.95) + beam(g, vec2(-corner.x, -corner.y + sweep), -live, 0.95);
    float breath = mix(1.0, 0.86 + 0.28 * beat.z, beat.y);
    vec3 haze = mix(vec3(1.0), near_light, 0.55) * beams_near * (mix(mix(0.035, 0.12, near_turn), 0.17, show.z) * breath + 0.55 * flash_near)
              + mix(vec3(1.0), far_light, 0.55) * beams_far * (mix(mix(0.12, 0.035, near_turn), 0.17, show.z) * breath + 0.55 * flash_far);
    if (show.z > 0.0) {
        // A combat: the light rig at both sides turns in as well, and both live stages stand in crossed light.
        vec2 rig_side = vec2(deck_half.x - 0.15, 1.1 * sign(g.y));
        vec2 stand = live * sign(g.y);
        haze += mix(vec3(1.0), tint, 0.55) * 0.20 * show.z * breath * (beam(g, rig_side, stand, 0.7) + beam(g, rig_side * vec2(-1.0, 1.0), stand, 0.7));
    }

    // The rig over the stage in the glossy panels. Every panel lies a touch differently (the normal map), so the lamps
    // break at the seams the way they do on a real stage floor.
    vec3 up = normalize(vec3(bump.x * 0.55, 1.0, -bump.y * 0.55));
    vec3 view = normalize(world - CAMERA_POSITION_WORLD);
    vec3 bounce = reflect(view, up);
    vec2 hit = g + bounce.xz * (9.0 / max(bounce.y, 0.2));
    vec3 rig = mirror > 0.0 ? textureLod(rig_map, hit / (extent.x * 2.0) + 0.5 + vec2(0.0, 0.004 * sin(t * 0.3)), 1.8 + orm.g * 4.0).rgb : vec3(0.0);
    vec3 rig_tint = mix(vec3(1.0), mix(far_light, near_light, smoothstep(-2.0, 2.0, hit.y)), 0.72);
    rig_tint = mix(rig_tint, world_dim(mix(w.b, w.a, 0.3)), w.strength * 0.7);
    haze = mix(haze, dot(haze, vec3(0.3333)) * world_dim(mix(w.a, w.b, 0.3)) * 1.1, w.strength * 0.7);
    float gloss = (1.0 - smoothstep(0.12, 0.62, orm.g)) * mirror * mix(1.0, 0.55, calm);
    vec3 mirrored = rig_tint * (rig.r * 0.50 + rig.g * 0.022) * gloss * (level + 2.0 * flash) + vec3(0.32, 0.40, 0.52) * rig.b * 0.004 * gloss;

    vec2 off_screen = abs(g - vec2(world_x, 0.0)) - screen_half;
    float spill = exp(-length(max(off_screen, 0.0)) * 2.6);
    float warm = lamps(g, 1.0, lamps_near) + lamps(g, -1.0, lamps_far);

    float texel = length(fwidth(g));
    float rim = deck_edge(g);
    float run = rim > -0.52 && rim < -0.10 ? rail_run(g, deck_half) : 0.0;

    ALBEDO = texture(albedo_map, UV).rgb * 0.62;
    EMISSION = mix(line_tint, vec3(1.0), 0.35 * run) * light.r * neon * (0.95 * level * mix(1.0, 0.94 + 0.12 * beat.z, beat.y) + 1.6 * flash + 1.5 * run) * mix(1.0, 0.75, calm)
             + pixel_tint * pixel
             + haze * (0.55 + 2.2 * light.g) * (1.0 - 0.35 * calm)
             + mirrored
             + vec3(1.0, 0.66, 0.32) * warm * 0.10
             + mix(world_gold.rgb, mix(w.a, w.c, 0.4), w.strength) * spill * mix(0.05, 0.11, w.strength)
             + mix(w.a, w.b, step(0.5, pat.y)) * pat.x * w.pattern.z * w.strength * 0.04 * (1.0 - 0.85 * calm);
    // The World's own floor carries it: strongest between and around the places, calm under the cards.
    vec2 deeper = -view.xz / max(-view.y, 0.35) * 0.45;
    vec3 painted = w.strength > 0.0 ? world_floor(g, w, 1.0, deeper, t) : vec3(0.0);
    // Strongest between and around the places, calm under the cards, fading towards the deck's edge.
    float open = (1.0 - 0.92 * calm) * mix(0.35, 1.0, smoothstep(0.1, 3.0, -rim)) * step(rim, -0.1) * w.strength;
    ALBEDO = mix(ALBEDO, painted * 0.25, 0.12 * open);
    EMISSION += painted * open * 0.7;
    EMISSION = EMISSION * world_level() + w.c * w.crest * (1.1 - 0.7 * calm) * step(rim, 0.0);
    if (answering > 0.0 && rim < -0.24) EMISSION += floor_answers(g, calm, texel, world_dim(mix(w.a, w.b, 0.5)) * 1.4, 0.16 * w.strength);
    NORMAL_MAP = vec3(texture(normal_map, UV).rg, 1.0);
    NORMAL_MAP_DEPTH = 1.0;
    AO = orm.r;
    ROUGHNESS = orm.g;
    METALLIC = orm.b;
    SPECULAR = 0.35;
}
