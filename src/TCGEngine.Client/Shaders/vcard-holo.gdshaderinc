// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// The foil of VCard holo cards, shared by the faces on screen (vcard-holo.gdshader) and the cards on the table
// (vcard-holo-table.gdshader). Two foils, as the real cards have them: a smooth rainbow and, on the
// Paradox cards, shattered facets. The facets are a texture of numbers (the art tools' VCardHolo).

// Read without blending or mipmaps: between two pieces a blend is a number that belongs to neither and shows as a dot.
uniform sampler2D shards : repeat_enable, filter_nearest;
// 1 rainbow, 2 shatter (VCardHoloLook).
uniform int look = 0;
// 0..1 while a glint crosses the card once; 0 and 1 show none.
uniform float glint = 0.0;

vec3 holo_hue(float h) {
    return 0.5 + 0.5 * cos(6.2831853 * (h + vec3(0.0, 0.33, 0.67)));
}

// How open the shattered foil lies here: the figure is printed on white and stays nearly matt; it stands in the middle.
float holo_open(vec2 uv) {
    vec2 figure = (uv - vec2(0.5, 0.42)) / vec2(0.25, 0.30);
    return 1.0 - 0.80 * exp(-dot(figure, figure));
}

// The light of the piece of foil at p (in card widths). Few pieces stand right and flash; the others show as a faint mosaic.
// Blue, cyan and silver, seldom another colour.
vec3 shard_light(vec2 p, vec2 tilt, float across, float pool) {
    vec3 facet = texture(shards, p * 0.98).rgb;
    float turn = facet.g * 6.2831853;
    float stand = 0.5 + 0.5 * cos(6.2831853 * (facet.r * 2.0 + dot(tilt, vec2(cos(turn), sin(turn))) * 0.50));
    float flash = smoothstep(0.84, 0.95, stand) * (0.55 + 0.45 * facet.b);
    vec3 cool = mix(vec3(0.10, 0.48, 1.0), vec3(0.72, 0.94, 1.0), facet.b);
    vec3 piece = mix(cool, holo_hue(facet.g + across * 0.25), smoothstep(0.84, 0.96, facet.r) * 0.6);
    return piece * (flash * (0.70 + 0.30 * pool) * 1.70 + 0.14 * facet.b * stand);
}

// uv runs 0..1 over the card, size is the card in card widths (1, 1.4), tilt is where the light stands, -1..1.
vec3 holo_light(vec2 uv, vec2 size, vec2 tilt) {
    vec2 p = uv * size;
    vec2 centre = (vec2(0.5) + tilt * vec2(0.44, 0.38)) * size;
    vec2 away = p - centre;
    float across = dot(away, vec2(0.86, 0.51));
    vec3 light = vec3(0.0);
    if (look == 1) {
        // No pattern: one spectrum runs over a little more than a card's width and is brightest in a broad streak under the light.
        float streak = exp(-pow(across / 0.40, 2.0));
        light = mix(vec3(0.62), holo_hue(across * 0.78 + 0.08), 0.80) * (0.30 + 0.70 * streak);
    } else if (look == 2) {
        float pool = exp(-dot(away, away) * 1.4);
        // Four looks into every pixel keep the pieces' edges smooth, also on a small card on the table.
        vec2 right = dFdx(p), down = dFdy(p);
        vec2 from = p + tilt * 0.010;
        light = (shard_light(from + right * 0.125 + down * 0.375, tilt, across, pool)
            + shard_light(from - right * 0.375 + down * 0.125, tilt, across, pool)
            + shard_light(from + right * 0.375 - down * 0.125, tilt, across, pool)
            + shard_light(from - right * 0.125 - down * 0.375, tilt, across, pool)) * 0.25;
        light *= holo_open(uv);
    }
    float bar = dot(uv, vec2(0.62, 0.38)) - mix(-0.25, 1.25, glint);
    return light + vec3(1.0, 0.98, 0.94) * exp(-pow(bar / 0.075, 2.0)) * sin(3.14159265 * clamp(glint, 0.0, 1.0)) * 0.70;
}

// The print with the foil's light in it. open says how much of the foil lies bare here (holo_open), type how much of this
// place belongs to words, 0..1.
vec3 holo_print(vec3 print, vec3 light, float strength, float open, float type) {
    float bright = dot(print, vec3(0.299, 0.587, 0.114));
    // White cloth and skin are printed on a white ground and stay matt; everything else is ink on foil.
    float foil = 1.0 - 0.88 * smoothstep(0.36, 0.72, min(print.r, min(print.g, print.b)));
    vec3 lit = clamp(light, 0.0, 1.0);
    vec3 picture;
    if (look == 2) {
        // Foil that catches no light is darker than paper; that is what lets a facet flash.
        vec3 dim = print * (1.0 - 0.42 * strength * foil * open);
        picture = dim + lit * (1.0 - dim) * mix(0.45, 1.0, foil);
    } else {
        // The rainbow shines through the ink: it turns the print's own colour and adds little light of its own. Black stays black.
        float take = smoothstep(0.02, 0.30, bright) * foil;
        float grey = dot(lit, vec3(0.3333));
        picture = print * (1.0 - 0.10 * strength * take + 0.85 * take * (lit - grey)) + lit * (1.0 - print) * take * 0.30;
    }
    // Under type only a small common gain: at most 4.5 % per step, which keeps nine tenths of the type's contrast.
    vec3 plate = print * (1.0 + 0.045 * clamp(dot(light, vec3(0.45)), 0.0, 1.0));
    return mix(picture, plate, type);
}
