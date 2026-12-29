// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// The painted floor of the World in play (Assets/VCardWorlds/floors) as light and material under the stage's glass: the
// old look's and the new one's, mixed where the wave has passed. r the pattern's lines, g its fill, b small highlights.
// It is drawn dim and soft - a sharp copy and a larger, darker, blurred one a little deeper (parallax), a slow
// brightness that lets the pattern fade in and out over the deck, single light pulses running along the lines - so the
// cards stay the brightest place. Water lies under moving caustics, fire is a dark crust with glowing cracks.
#include "res://Shaders/vcard-world.gdshaderinc"

uniform sampler2D world_floor_from : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D world_floor_to : filter_linear_mipmap_anisotropic, repeat_enable;

vec3 world_floor_masks(sampler2D tex, vec2 p, float size, vec2 deeper) {
    vec3 near = texture(tex, p / size, 0.9).rgb;
    // The second copy: turned, larger, blurred and seen through the glass a little lower down.
    vec2 q = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * (p + deeper) / (size * 2.3) + vec2(0.37, 0.61);
    vec3 deep = textureLod(tex, q, 3.0).rgb;
    return near * 0.72 + deep * 0.42;
}

// Moving caustics: two layers of drifting cells whose edges gather the light, the nearer edge of both kept.
float world_caustics(vec2 p, float t) {
    float edge = 8.0;
    for (int layer = 0; layer < 2; layer++) {
        float fl = float(layer);
        vec2 q = p * (0.72 + 0.38 * fl) + vec2(0.05, -0.035) * t * (1.0 + fl) + fl * 7.3;
        vec2 i = floor(q), f = fract(q); float a = 8.0, b = 8.0;
        for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
            vec2 g = vec2(float(x), float(y)); float h = world_hash(i + g + fl * 31.0);
            vec2 o = 0.5 + 0.38 * vec2(sin(t * 0.55 + 6.2831 * h), cos(t * 0.47 + 6.2831 * fract(h * 7.1)));
            float d = length(g + o - f);
            if (d < a) { b = a; a = d; } else if (d < b) b = d;
        }
        edge = min(edge, b - a);
    }
    float c = 1.0 - smoothstep(0.0, 0.26, edge);
    return c * c * c;
}

// The floor's light at a point in the World's colours; 0 without a World. `deeper` is the parallax shift for the deep copy.
vec3 world_floor(vec2 p, World w, float tile, vec2 deeper, float t) {
    if (w.strength <= 0.0) return vec3(0.0);
    vec3 from = w.k < 1.0 ? world_floor_masks(world_floor_from, p, 6.0 * tile * world_from_pattern.y, deeper) : vec3(0.0);
    vec3 to = w.k > 0.0 ? world_floor_masks(world_floor_to, p, 6.0 * tile * world_to_pattern.y, deeper) : vec3(0.0);
    vec3 m = mix(from, to, w.k);
    float kind = w.pattern.x;
    float slow = 0.48 + 0.52 * smoothstep(0.15, 0.85, world_noise(p * 0.085 + vec2(t * 0.012, -t * 0.009)));
    float pulse = pow(0.5 + 0.5 * sin(dot(p, vec2(0.71, 0.43)) * 0.8 - t * 1.4 + 6.2831 * world_hash(floor(p * 0.2))), 28.0);
    vec3 light, hot = vec3(0.0);                // `hot` may rise above white: the glow takes it up
    if (kind > 0.5 && kind < 1.5) {
        // Water: a deep blue-green sea floor, its pattern faint, under two layers of caustics.
        vec3 deep = mix(w.a, w.b, 0.5) * 0.09;
        // Sunlight through water has the water's colour, not the accent's: gold caustics looked like mud.
        vec3 sun = mix(w.a, w.b, 0.5) * 1.15 + vec3(0.10, 0.16, 0.18);
        light = deep + (w.a * m.r * 0.07 + w.b * m.g * 0.06) + sun * world_caustics(p, t) * 0.42 * (0.4 + slow) + w.c * m.b * 0.2;
    } else if (kind > 3.5 && kind < 4.5) {
        // Fire: a dark crust; the cracks glow, wider and hotter where the heat moves.
        float heat = smoothstep(0.2, 0.9, world_noise(p * 0.16 + vec2(t * 0.03, t * 0.02)));
        float crack = smoothstep(1.0 - (0.40 + 0.55 * heat), 1.0, m.r);
        light = mix(w.a * 0.8, mix(w.b, w.c, 0.5) * 2.2, heat * crack) * crack * (0.65 + 1.3 * heat) + w.a * m.g * 0.06 * heat + w.c * m.b * 0.2;
        hot = mix(w.a, w.b, 0.35) * pow(crack, 3.0) * smoothstep(0.35, 1.0, heat) * 1.9;
        slow = 1.0;
    } else {
        // Lines thin and dim with a single pulse of light running along them now and then; the fill a glow under the glass.
        light = w.a * m.r * (0.46 + 1.0 * pulse) + w.b * m.g * 0.24 + w.c * m.b * 0.36;
        if (kind > 1.5 && kind < 2.5) hot = w.a * m.r * m.r * pulse * 1.6;      // current running through the lines
        // Gold and cream taken down to dusk turn brown; a bright thread along the lines keeps them light.
        if (kind > 5.5 && kind < 6.5) hot = mix(w.a, vec3(1.0, 0.95, 0.85), 0.5) * m.r * m.r * (0.16 + 0.9 * pulse);
    }
    // Bright colours (cream, pale gold, white tiles) are taken down to dusk: no floor outshines the cards.
    float lum = max(dot(w.a, vec3(0.2126, 0.7152, 0.0722)), dot(w.b, vec3(0.2126, 0.7152, 0.0722)));
    return light * slow * min(1.0, 0.38 / max(lum, 0.01)) + hot;
}
