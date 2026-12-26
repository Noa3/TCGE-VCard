// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley;
#include "res://Shaders/table-textile.gdshaderinc"
uniform vec4 accent : source_color = vec4(0.25, 0.75, 0.9, 1.0);
uniform vec4 secondary : source_color = vec4(0.65, 0.4, 0.9, 1.0);
uniform float motion = 1.0;
uniform float speed_layout = 0.0;
uniform float near_priority = 1.0;

float stroke(float distance_to_line, float half_width) {
    float aa = clamp(fwidth(distance_to_line), 0.001, half_width);
    return 1.0 - smoothstep(half_width - aa, half_width + aa, abs(distance_to_line));
}

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    vec2 ground = p * vec2(11.0, 7.0);
    vec2 rim = abs(ground);
    bool speed = speed_layout > 0.5;
    // Recessed side plates: broad, stepped armor in Nexus; tapered fins in Velocity.
    // Darken the deck rather than adding light behind the field and pile captions.
    float ramp = smoothstep(0.2, 5.6, rim.y);
    float shoulder = speed ? 9.4 - 1.1 * ramp : 9.25 + 0.32 * smoothstep(4.75, 5.1, rim.y);
    float panel = smoothstep(0.0, 0.15, rim.x - shoulder);
    float pitch = speed ? 1.9 : 2.15;
    float cut = rim.y + (speed ? -0.68 : 0.28) * (rim.x - shoulder);
    float joint = stroke(mod(cut + 0.5 * pitch, pitch) - 0.5 * pitch, 0.048);
    float facet = smoothstep(0.0, pitch, mod(cut, pitch));
    float seam = stroke(rim.x - shoulder - 0.16, 0.035);
    float rail = smoothstep(10.45, 10.72, rim.x) * (1.0 - smoothstep(6.05, 6.45, rim.y));
    float pins = 1.0 - smoothstep(0.095, 0.16, abs(mod(rim.y + 0.5 * pitch, pitch) - 0.5 * pitch));
    float center = 1.0 - smoothstep(0.008, 0.013, abs(p.y));
    float dash = step(0.35, fract(p.x * (12.0 - speed_layout * 6.0)));
    vec3 tint = mix(secondary.rgb, accent.rgb, smoothstep(-0.2, 0.2, p.y));
    float priority = mix(1.0 - near_priority, near_priority, step(0.0, p.y));
    // A clipped inset, not a new zone. Keep the entire hex inside the reserved
    // center gap so the central Monster captions never sit on its light.
    float hex = max(rim.y, dot(rim, vec2(0.8660254, 0.5)));
    float clasp = smoothstep(0.025, 0.067, min(rim.x, abs(dot(rim, vec2(0.5, -0.8660254)))));
    float core = speed ? 0.0 : stroke(hex - 0.23, 0.018) * clasp;
    float keyline = speed ? 0.0 : stroke(hex - 0.136, 0.010);
    float shimmer = 0.84 + 0.16 * cos(TIME * motion * 0.95 + ground.x * 3.0);
    float shade = clamp(panel * (0.15 + 0.29 * facet + joint * 0.31) + seam * 0.24, 0.0, 0.75);
    ALBEDO = vec3(0.009, 0.014, 0.022) * (1.0 - shade);
    EMISSION = tint * (center * dash * 0.028 + rail * pins * (0.031 + priority * 0.012 * shimmer))
        + tint * core * (0.88 * shimmer) + secondary.rgb * keyline * 0.27;
    METALLIC = mix(0.5, 0.64, rail);
    ROUGHNESS = mix(0.7, 0.5, rail * (1.0 - joint));
    if (tailored) {
        vec3 yarn, slope, gleam;
        float gloss, foil;
        textile(UV, ground, 0.0, 0.0, 0.0, 0.0, yarn, slope, gleam, gloss, foil);
        // Preserve the module's own LEDs, silhouettes and spot locations.
        // Reserve the centre for the priority key and the adjacent two rows of slot captions.
        float trim = .58*smoothstep(.84, 1.22, rim.y);
        ALBEDO = mix(ALBEDO, yarn, trim);
        EMISSION += gleam * trim;
        METALLIC = max(METALLIC, foil * trim);
        ROUGHNESS = mix(ROUGHNESS, gloss, trim);
        NORMAL_MAP = slope;
        NORMAL_MAP_DEPTH = .31*trim;
    }
}
