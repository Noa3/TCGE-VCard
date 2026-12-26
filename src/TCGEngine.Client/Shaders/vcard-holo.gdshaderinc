// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// The light of VCard holo versions, shared by the faces on screen (vcard-holo.gdshader) and the cards on the table
// (vcard-holo-table.gdshader). Original work: five looks of our own, no copy of a real foil. The patterns are textures
// (the art tools' VCardHolo) with mipmaps, so a small card shows an even sheen instead of flickering points.

uniform sampler2D flakes : repeat_enable, filter_linear_mipmap;
uniform sampler2D shards : repeat_enable, filter_linear_mipmap;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
// 1 gloss, 2 bands, 3 glitter, 4 shards, 5 gold (VCardHoloLook).
uniform int look = 0;
// One layer instead of two depths, for phones.
uniform bool plain = false;
// 0..1 while a glint crosses the card once; 0 and 1 show none.
uniform float glint = 0.0;

vec3 holo_hue(float h) {
    return 0.5 + 0.5 * cos(6.2831853 * (h + vec3(0.0, 0.33, 0.67)));
}

// How much a flake with this number catches the light at this tilt.
float holo_spark(float number, vec2 tilt) {
    return smoothstep(0.42, 1.0, 0.5 + 0.5 * cos(6.2831853 * (number * 3.0 + dot(tilt, vec2(0.95, 0.70)) * (0.55 + number))));
}

// uv runs 0..1 over the card, size is the card in card widths (1, 1.4), tilt is where the light stands, -1..1.
vec3 holo_light(vec2 uv, vec2 size, vec2 tilt) {
    vec2 p = uv * size;
    vec2 centre = (vec2(0.5) + tilt * vec2(0.44, 0.38)) * size;
    vec2 away = p - centre;
    float pool = exp(-dot(away, away) * 2.6);
    float across = dot(away, vec2(0.80, 0.60));
    vec3 light = vec3(0.0);
    if (look == 1) {
        float fine = texture(grain, p * 1.5).r;
        float sheen = exp(-pow(across / 0.15, 2.0)) + 0.40 * exp(-pow((across + 0.36) / 0.055, 2.0));
        light = vec3(0.86, 0.94, 1.0) * (sheen * (0.70 + 0.30 * fine) * (0.35 + 0.65 * pool) * 0.64 + 0.10 * pool);
    } else if (look == 2) {
        float bend = texture(grain, p * 0.33).g;
        float wave = 0.5 + 0.5 * cos(6.2831853 * (across * 1.9 + bend * 0.45));
        light = holo_hue(across * 1.35 + bend * 0.25) * (0.10 + 0.90 * wave * wave) * (0.30 + 0.70 * pool);
    } else if (look == 3) {
        vec4 near = texture(flakes, p * 1.05 + tilt * 0.022);
        float star = near.r * (0.22 + 0.78 * holo_spark(near.b, tilt));
        float flake = near.g * holo_spark(near.a, tilt);
        light = vec3(1.0, 0.98, 0.94) * star * 1.9
            + mix(vec3(1.0), holo_hue(near.a + across * 0.6), 0.62) * flake * (0.60 + 0.80 * pool);
        if (!plain) {
            vec4 deep = texture(flakes, p.yx * 0.86 + vec2(0.37, 0.11) - tilt.yx * 0.060);
            light += holo_hue(deep.a + across * 0.8 + 0.4) * deep.g * holo_spark(deep.a, tilt.yx) * 0.60 * (0.35 + 0.65 * pool);
        }
        light += holo_hue(across * 0.7) * pool * 0.10;
    } else if (look == 4) {
        vec4 facet = texture(shards, p * 0.95 + tilt * 0.010);
        float turn = facet.g * 6.2831853;
        float lit = 0.5 + 0.5 * cos(6.2831853 * (facet.r * 2.0 + dot(tilt, vec2(cos(turn), sin(turn))) * 0.50));
        light = holo_hue(facet.g + facet.a * 0.45 + across * 0.30) * lit * lit * lit * (0.25 + 0.75 * facet.a) * (0.35 + 0.65 * pool);
        light += vec3(0.88, 0.95, 1.0) * facet.b * (0.10 + 0.50 * pool);
    } else if (look == 5) {
        vec4 metal = texture(grain, p * 1.1);
        float wave = exp(-pow(across / 0.24, 2.0)) + 0.40 * exp(-pow((across - 0.52) / 0.10, 2.0));
        vec2 border = min(p, size - p);
        float rim = 1.0 - smoothstep(0.018, 0.055, min(border.x, border.y));
        light = vec3(1.0, 0.79, 0.34) * (wave * (0.35 + 0.65 * metal.b) * (0.65 + 0.35 * metal.r) * 0.92
            + 0.14 * pool + rim * (0.40 + 0.80 * pool));
    }
    float bar = dot(uv, vec2(0.62, 0.38)) - mix(-0.25, 1.25, glint);
    return light + vec3(1.0, 0.98, 0.94) * exp(-pow(bar / 0.075, 2.0)) * sin(3.14159265 * clamp(glint, 0.0, 1.0)) * 0.70;
}
