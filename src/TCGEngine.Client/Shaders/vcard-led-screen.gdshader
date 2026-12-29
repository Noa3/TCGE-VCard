// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley;

// The shared World's LED screen between the two stages (the Screen face of world-screen.glb, UV 0..1): a dark matrix of
// gold pixels, a slow wave of light across it, level bars along its long edges and a scan line. The middle, where the
// World card lies, stays dark so the card reads.

#include "res://Shaders/vcard-beat.gdshaderinc"
#include "res://Shaders/vcard-world.gdshaderinc"

uniform vec4 gold : source_color = vec4(0.91, 0.77, 0.42, 1.0);
uniform vec4 near_tone : source_color = vec4(0.37, 0.84, 1.0, 1.0);
uniform vec4 far_tone : source_color = vec4(1.0, 0.37, 0.58, 1.0);
uniform vec2 half_size = vec2(1.75, 1.3);
uniform vec2 card_half = vec2(0.82, 1.1);
uniform float motion = 1.0;
uniform float flash = 0.0;

void fragment() {
    vec2 uv = UV * 2.0 - 1.0;                       // -1..1 across the screen, +y towards the viewer
    vec2 q = uv * half_size;
    vec2 cell = q / 0.052;
    vec2 snapped = (floor(cell) + 0.5) * 0.052 / half_size;
    vec2 f = fract(cell) - 0.5;
    float resolved = 1.0 - smoothstep(0.35, 0.8, fwidth(cell.x));
    float dots = mix(0.45, 1.0 - smoothstep(0.24, 0.42, length(f)), resolved);
    float t = TIME * motion;
    float wave = 0.5 + 0.5 * sin(snapped.x * 3.1 + snapped.y * 1.7 - t * 0.7);
    float scan = exp(-pow((snapped.y - (fract(t * 0.11) * 2.6 - 1.3)) * 7.0, 2.0));
    vec3 tint = mix(far_tone.rgb, near_tone.rgb, smoothstep(-0.9, 0.9, uv.y));
    vec3 colour = mix(gold.rgb, tint, 0.18);
    // Under a World the screen runs in its main light and its accent; gold accents alone left it looking like no World at all.
    colour = mix(colour, mix(world_to_a.rgb, world_to_c.rgb, 0.25 + 0.5 * wave), world_to_a.a * world_front.w * 0.9);
    float bar = floor((snapped.x + 1.0) * 14.0);
    float tall = 0.10 + 0.30 * abs(sin(bar * 1.31 + t * 1.2)) * abs(sin(bar * 0.47 + 0.6));
    tall = mix(tall, 0.06 + 0.34 * bar_level(bar * 2.0, abs(bar - 14.0) / 14.0), beat.y);
    float bars = step(0.18, fract((snapped.x + 1.0) * 14.0)) * step(1.0 - tall, abs(snapped.y));
    vec2 c = abs(q) - card_half;
    float behind_card = 1.0 - smoothstep(-0.05, 0.22, max(c.x, c.y));
    float content = (0.07 + 0.26 * wave * wave + 0.40 * scan + 0.95 * bars) * (1.0 - 0.94 * behind_card) + 0.010;
    float edge = 1.0 - smoothstep(0.96, 0.99, max(abs(uv.x), abs(uv.y)));
    ALBEDO = vec3(0.010, 0.011, 0.014);
    EMISSION = colour * dots * edge * (content * 1.15 + flash * 0.9 * (1.0 - 0.85 * behind_card));
    ROUGHNESS = 0.22;
}
