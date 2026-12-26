// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// The World in play, as the VCard stage's shaders see it (VCardStage3D.Worlds sets it). Two looks are known at a time: the
// one the venue wore (`from`) and the one it changes into (`to`); a wave from the World Spot carries the new one outwards.
// Without a World every strength is 0 and each shader draws exactly what it drew before.
//   a: the World's main light   b: its second colour   c: its accent (sparkles, crest)      .w of a: the look's strength
//   pattern: x pattern of the floor (0 neutral .. 7 chaos), y its scale, z how much of the floor it fills, w how fast it moves

#ifndef VCARD_WORLD
#define VCARD_WORLD

uniform vec4 world_from_a = vec4(0.0);
uniform vec4 world_from_b = vec4(0.0);
uniform vec4 world_from_c = vec4(0.0);
uniform vec4 world_from_pattern = vec4(0.0, 1.0, 0.0, 1.0);
uniform vec4 world_to_a = vec4(0.0);
uniform vec4 world_to_b = vec4(0.0);
uniform vec4 world_to_c = vec4(0.0);
uniform vec4 world_to_pattern = vec4(0.0, 1.0, 0.0, 1.0);
uniform vec4 world_front = vec4(-6.55, 0.0, 1e6, 1.0);   // the World Spot (x, z), the wave's distance, how far the new look took over
uniform vec4 world_wave = vec4(0.0);                     // x the dip of the lights, y the crest's light

struct World {
    vec3 a; vec3 b; vec3 c;
    float strength;
    vec4 pattern;
    float k;        // 0 the old look here, 1 the new one
    float crest;    // the wave's crest passing this point
};

World world_at(vec2 p) {
    World w;
    float d = distance(p, world_front.xy);
    float k = world_front.w * (1.0 - smoothstep(world_front.z - 1.6, world_front.z + 0.4, d));
    w.k = k;
    w.a = mix(world_from_a.rgb, world_to_a.rgb, k);
    w.b = mix(world_from_b.rgb, world_to_b.rgb, k);
    w.c = mix(world_from_c.rgb, world_to_c.rgb, k);
    w.strength = mix(world_from_a.a, world_to_a.a, k);
    w.pattern = k < 0.5 ? world_from_pattern : world_to_pattern;
    float x = (d - world_front.z) / 1.1;
    w.crest = world_wave.y * exp(-x * x) * world_to_a.a;
    return w;
}

// One of the World's three colours, chosen by a number per lamp (0..1).
vec3 world_pick(World w, float pick) { return pick < 0.45 ? w.a : pick < 0.8 ? w.b : w.c; }

// A World colour taken down to the light of the seats' own colours, so a cream or white World does not wash the gloss.
vec3 world_dim(vec3 c) { return c * min(1.0, 0.45 / max(dot(c, vec3(0.2126, 0.7152, 0.0722)), 0.01)); }

// How bright the house stands while the lights dip.
float world_level() { return 1.0 - world_wave.x; }

float world_hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float world_noise(vec2 p) {
    vec2 i = floor(p), f = fract(p); vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(world_hash(i), world_hash(i + vec2(1, 0)), u.x), mix(world_hash(i + vec2(0, 1)), world_hash(i + vec2(1, 1)), u.x), u.y);
}
// Distance to the nearest cell edge of a Voronoi field and the cell's own number.
vec2 world_cells(vec2 p) {
    vec2 i = floor(p), f = fract(p); float near = 8.0, second = 8.0, id = 0.0;
    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
        vec2 g = vec2(float(x), float(y)); vec2 o = vec2(world_hash(i + g), world_hash(i + g + 17.0));
        float d = length(g + o - f);
        if (d < near) { second = near; near = d; id = world_hash(i + g + 3.1); } else if (d < second) second = d;
    }
    return vec2(second - near, id);
}

// The World's picture on a floor: a light pattern 0..1 (x) and which of the colours it takes (y). `t` is time.
vec2 world_pattern(vec2 p, vec4 pattern, float t) {
    float kind = pattern.x; vec2 q = p / max(pattern.y, 0.05); t *= pattern.w;
    if (kind < 0.5) {               // neutral: soft pools of house light drifting over tiles
        vec2 tile = abs(fract(q * 0.5) - 0.5);
        float grout = smoothstep(0.47, 0.5, max(tile.x, tile.y));
        float pool = smoothstep(0.35, 0.9, world_noise(q * 0.22 + vec2(t * 0.05, -t * 0.03)));
        return vec2(grout * 0.55 + pool * 0.45, world_hash(floor(q * 0.5)));
    } else if (kind < 1.5) {        // water: caustics
        vec2 r = q * 0.7;
        float c = 0.0;
        for (int i = 0; i < 3; i++) {
            float fi = float(i);
            r += vec2(sin(r.y * 1.3 + t * (0.6 + 0.2 * fi)), cos(r.x * 1.1 - t * (0.5 + 0.15 * fi))) * 0.55;
            c += 1.0 / (1.0 + 18.0 * abs(sin(r.x + r.y * 0.6)));
        }
        return vec2(clamp(pow(c / 3.0, 1.6) * 1.8, 0.0, 1.0), fract(r.x * 0.05));
    } else if (kind < 2.5) {        // electric: traces with pulses running along them
        vec2 g = q * 0.9; vec2 cell = floor(g); vec2 f = fract(g);
        float h = world_hash(cell);
        float line = h < 0.5 ? smoothstep(0.08, 0.0, abs(f.y - 0.5)) : smoothstep(0.08, 0.0, abs(f.x - 0.5));
        float pad = smoothstep(0.16, 0.08, length(f - 0.5)) * step(0.82, h);
        float pulse = pow(0.5 + 0.5 * sin((h < 0.5 ? g.x : g.y) * 2.4 - t * 3.0 + h * 9.0), 8.0);
        return vec2(line * (0.25 + 0.75 * pulse) + pad, h);
    } else if (kind < 3.5) {        // grass: leaf cells, veins and slow fireflies
        vec2 v = world_cells(q * 0.8);
        float vein = smoothstep(0.08, 0.0, v.x);
        float glow = smoothstep(0.92, 1.0, world_noise(q * 1.7 + t * 0.2)) ;
        return vec2(vein * 0.6 + glow * (0.6 + 0.4 * sin(t * 2.0 + v.y * 20.0)), v.y);
    } else if (kind < 4.5) {        // fire: lava in the cracks, breathing
        vec2 v = world_cells(q * 0.6 + vec2(0.0, t * 0.02));
        float crack = smoothstep(0.12, 0.0, v.x);
        float heat = 0.6 + 0.4 * sin(t * 1.3 + v.y * 12.0);
        return vec2(crack * heat + 0.15 * smoothstep(0.6, 1.0, world_noise(q * 0.4 - t * 0.1)), v.y * 0.6);
    } else if (kind < 5.5) {        // platinum: plates, rivets and a light that scans across
        vec2 g = q * 0.45; vec2 f = fract(g);
        float seam = smoothstep(0.03, 0.0, min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y)));
        float rivet = smoothstep(0.05, 0.02, length(abs(f - 0.5) - 0.42));
        float scan = exp(-pow((fract(q.x * 0.04 - t * 0.12) - 0.5) * 9.0, 2.0));
        return vec2(seam * 0.6 + rivet * 0.7 + scan * 0.35, world_hash(floor(g)));
    } else if (kind < 6.5) {        // divine: rays from the World Spot and rings of light
        float r = length(p - world_front.xy); float a = atan(p.y - world_front.y, p.x - world_front.x);
        float rays = pow(0.5 + 0.5 * sin(a * 18.0 + t * 0.3), 6.0) * exp(-r * 0.05);
        float halos = smoothstep(0.1, 0.0, abs(fract(r / (3.0 * pattern.y) - t * 0.08) - 0.5) - 0.42);
        return vec2(rays * 0.8 + halos * 0.6, fract(r * 0.03));
    } else {                        // chaos: a turning vortex torn by glitches
        vec2 d = p - vec2(0.0, 0.0); float r = length(d); float a = atan(d.y, d.x);
        float swirl = 0.5 + 0.5 * sin(a * 5.0 + r * 0.9 / pattern.y - t * 1.1);
        float band = step(0.93, world_hash(vec2(floor(p.y * 2.0 / pattern.y), floor(t * 6.0))));
        float tear = band * step(0.5, world_hash(vec2(floor(p.x * 0.5), floor(t * 6.0))));
        return vec2(pow(swirl, 4.0) * 0.7 + tear * 0.9, fract(a * 0.159 + 0.5));
    }
}

#endif
