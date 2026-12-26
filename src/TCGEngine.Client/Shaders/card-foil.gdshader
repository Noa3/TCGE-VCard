// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type canvas_item;
render_mode unshaded, blend_add;

uniform bool animate = false;
uniform vec2 view_shift = vec2(0.0);
uniform int finish_mode = 1;
uniform bool sleeve_only = false;
uniform vec4 protected_region = vec4(0.0, 0.0, 1.0, 1.0);

vec3 rainbow(float hue) {
    return clamp(abs(fract(hue + vec3(0.0, 0.666667, 0.333333)) * 6.0 - 3.0) - 1.0, 0.0, 1.0);
}

void fragment() {
    float phase = animate ? TIME * 0.065 : 0.0;
    // Two virtual foil depths; only the sleeve shifts, never the printed face or its mask.
    vec2 tilt = animate ? view_shift : vec2(0.0);
    float depth = .52+.48*sin(dot(UV+tilt*.028, vec2(38.0, 17.0)));
    float axis = dot(UV+tilt*(.13+.047*depth), vec2(.72,.44)) + phase;
    float edge = smoothstep(0.0, 0.10, UV.x) * smoothstep(0.0, 0.10, 1.0 - UV.x)
        * smoothstep(0.0, 0.13, UV.y) * smoothstep(0.0, 0.13, 1.0 - UV.y);
    if (sleeve_only) {
        bool inside = UV.x >= protected_region.x && UV.x <= protected_region.z
            && UV.y >= protected_region.y && UV.y <= protected_region.w;
        edge = inside ? 0.0 : 1.0;
    }
    // Filter detail at the size it is drawn, without changing the protected print mask.
    vec2 footprint = fwidth(UV);
    if (finish_mode == 2) {
        float grain = fract(sin(dot(floor(UV * vec2(210.0, 114.0)), vec2(12.9898, 78.233))) * 43758.5453);
        grain = mix(grain, 0.5, smoothstep(.55, 1.25, max(footprint.x * 210.0, footprint.y * 114.0)));
        float ridges = pow(0.5 + 0.5 * sin((UV.x + UV.y * 0.28) * 240.0), 4.0);
        ridges = mix(ridges, .2734375, smoothstep(1.4, 3.14, (footprint.x + footprint.y * .28) * 240.0));
        float shine = 0.35 + 0.65 * pow(0.5 + 0.5 * sin(axis * 6.283185), 2.0);
        COLOR = vec4(mix(vec3(0.64, 0.72, 0.8), vec3(0.92, 0.79, 0.45), grain),
            edge * shine * (0.065 + 0.14 * ridges));
    } else if (finish_mode == 3) {
        float rim = smoothstep(0.55, 1.0, abs(UV.x - 0.5) * 2.0);
        COLOR = vec4(rainbow(axis * 0.6), edge * (0.025 + 0.19 * rim));
    } else if (finish_mode == 4) {
        float broad = 0.5 + 0.5 * sin(axis * 6.283185);
        COLOR = vec4(mix(vec3(0.8), rainbow(axis * 1.5), 0.7), edge * (0.09 + 0.2 * broad));
    } else if (finish_mode == 5) {
        float wave = sin(UV.x * 22.0 + sin(UV.y * 18.0 + phase * 9.0) * 2.0);
        COLOR = vec4(rainbow(axis + wave * 0.12), edge * (0.035 + 0.22 * pow(0.5 + 0.5 * wave, 4.0)));
    } else if (finish_mode == 6) {
        vec2 cell = floor(UV * vec2(22.0, 11.0));
        float seed = fract(sin(dot(cell, vec2(12.9898, 78.233))) * 43758.5453);
        float star = 1.0 - smoothstep(0.0, 0.2, length(fract(UV * vec2(22.0, 11.0)) - 0.5));
        COLOR = vec4(mix(rainbow(axis), vec3(0.9), star), edge * (0.04 + star * step(0.6, seed) * 0.35));
    } else if (finish_mode == 7) {
        float contours = pow(0.5 + 0.5 * sin(length(UV - vec2(0.35, 0.45)) * 230.0 + phase * 5.0), 7.0);
        contours = mix(contours, .21, smoothstep(1.4, 3.14, length(footprint) * 230.0));
        COLOR = vec4(rainbow(axis * 0.8), edge * (0.045 + 0.18 * contours));
    } else if (finish_mode == 8) {
        vec2 tile = floor(UV * vec2(54.0, 28.0));
        float seed = fract(sin(dot(tile, vec2(12.9898, 78.233))) * 43758.5453);
        float sparkle = step(0.7, seed) * (1.0 - smoothstep(0.1, 0.5, length(fract(UV * vec2(54.0, 28.0)) - 0.5)));
        COLOR = vec4(rainbow(seed + phase), edge * (0.04 + sparkle * 0.3));
    } else if (finish_mode == 9) {
        float facets = abs(fract(UV.x * 18.0 + UV.y * 11.0) - 0.5);
        float cross = abs(fract(UV.x * 9.0 - UV.y * 15.0) - 0.5);
        float width = clamp(dot(footprint, vec2(18.0, 15.0)) * .5, .005, .15);
        float glint = smoothstep(.4 - width, .4 + width, max(facets, cross));
        COLOR = vec4(mix(vec3(0.88), rainbow(axis + facets), 0.5), edge * (0.035 + 0.22 * glint));
    } else {
        float band = pow(0.5 + 0.5 * sin(axis * 6.283185), 2.0);
        COLOR = vec4(mix(vec3(0.65), rainbow(axis), 0.7), edge * (0.04 + 0.22 * band));
    }
}
