// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded;

// The picture on the side screens of the VCard house: level bars, a rising field of light and the stage's four-pointed
// star, in the colour of the half they stand on. No text, no picture of anybody: it plays behind every match.

#include "res://Shaders/vcard-beat.gdshaderinc"
#include "res://Shaders/vcard-world.gdshaderinc"

// The World in play on the screen: its picture (or its name and emblem), drawn by VCardStage3D.Worlds into one texture.
uniform sampler2D world_screen : source_color, filter_linear, repeat_disable;
uniform float world_screen_on = 0.0;

uniform float motion = 1.0;
uniform vec2 pixels = vec2(76.0, 100.0);
instance uniform vec4 tone : source_color = vec4(0.37, 0.84, 1.0, 1.0);
instance uniform float level = 1.0;
instance uniform float flash = 0.0;

void fragment() {
    vec2 cell = UV * pixels;
    vec2 q = (floor(cell) + 0.5) / pixels;
    float t = TIME * motion;
    float bar = floor(q.x * 15.0);
    float height = 0.10 + 0.34 * abs(sin(t * (1.1 + beat_hash(bar)) + bar * 1.7)) * (0.45 + 0.55 * beat_hash(bar + 7.0));
    height = mix(height, 0.06 + 0.52 * bar_level(bar * 3.0, abs(bar - 7.0) / 7.0), beat.y);
    vec3 seat = mix(tone.rgb, finale.rgb, finale.a);
    float inside = step(0.16, fract(q.x * 15.0)) * step(1.0 - height, q.y);
    float ladder = step(0.35, fract(q.y * 34.0));
    float cap = step(abs(q.y - (1.0 - height - 0.018)), 0.010) * step(0.16, fract(q.x * 15.0));
    vec2 s = abs(q - vec2(0.5, 0.36)) / vec2(0.36, 0.27);
    float star = 1.0 - smoothstep(0.92, 1.0, pow(s.x + 1e-3, 0.55) + pow(s.y + 1e-3, 0.55));
    float ring = length((q - vec2(0.5, 0.36)) / vec2(0.40, 0.30));
    float rings = smoothstep(0.06, 0.0, abs(fract(ring * 1.6 - mix(t * 0.22, beat.x * 0.25, step(0.5, beat.y))) - 0.5) - 0.02) * exp(-ring * 0.9) * step(0.55, ring);
    float field = 0.5 + 0.5 * sin(q.y * 9.0 + sin(q.x * 5.0 + t * 0.6) * 1.4 + t * 0.9);
    vec3 deep = mix(seat, vec3(0.30, 0.22, 1.0), 0.45);
    vec3 picture = deep * (0.05 + 0.16 * field * field) + seat * (inside * ladder * 0.85 + rings * 0.7)
                 + mix(seat, vec3(1.0), 0.75) * (star * (0.85 + 0.15 * sin(t * 1.8)) + cap);
    // The LED matrix, fading out before its dots get finer than the screen's own.
    vec2 f = fract(cell) - 0.5;
    float fine = 1.0 - smoothstep(0.35, 0.75, max(fwidth(cell.x), fwidth(cell.y)));
    float dots = mix(0.62, 1.0 - smoothstep(0.28, 0.46, length(f)), fine);
    vec3 shown = texture(world_screen, q).rgb;
    picture = mix(picture, shown * (0.85 + 0.15 * sin(t * 1.2 + q.y * 3.0)) + seat * cap * 0.4, world_screen_on);
    ALBEDO = world_level() * picture * dots * (0.95 * max(level, show.w) * mix(1.0, 0.75 + 0.25 * show.y, beat.y) + 1.6 * flash);
}
