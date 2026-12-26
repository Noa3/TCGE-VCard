// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type canvas_item;
render_mode unshaded;

// A VCard version on a face on screen: the hand, the large card, the workshop. With a print it draws the print itself and
// lights it, so the picture's own brightness decides how much light it takes; without one it lies over the drawn face.

#include "vcard-holo.gdshaderinc"

uniform float strength = 0.55;
uniform vec2 tilt = vec2(-0.25, -0.35);
// Slow wandering of the light for devices without a pointer; 0 where a pointer leads it.
uniform float drift = 0.0;
uniform bool has_print = true;
// The part of the picture that is drawn: position and size in texture coordinates.
uniform vec4 region = vec4(0.0, 0.0, 1.0, 1.0);
uniform vec2 size = vec2(1.0, 1.4);
// Where the lit area lies on the card (position and size, 0..1): the whole print, or the open part of a face without one.
uniform vec4 place = vec4(0.0, 0.0, 1.0, 1.0);
// Below the first height and from the second on stands type; 0..1 of the card.
uniform vec2 type_edges = vec2(0.095, 0.70);
// A deck row: the light grows from the left end, where the name stands.
uniform bool row = false;

void fragment() {
    vec2 uv = has_print ? (UV - region.xy) / region.zw : UV;
    vec2 stand = clamp(tilt + drift * vec2(sin(TIME * 0.43), sin(TIME * 0.31 + 1.0)) * 0.7, vec2(-1.0), vec2(1.0));
    vec3 light = holo_light(place.xy + uv * place.zw, size, stand) * strength;
    float type = max(1.0 - smoothstep(type_edges.x - 0.012, type_edges.x + 0.015, uv.y), smoothstep(type_edges.y - 0.035, type_edges.y, uv.y));
    if (has_print) {
        vec3 print = texture(TEXTURE, UV).rgb;
        float bright = dot(print, vec3(0.299, 0.587, 0.114));
        // Mid tones take the light; a highlight has it already and a deep shadow keeps its depth.
        float take = mix(0.45, 1.0, smoothstep(0.04, 0.45, bright)) * (1.0 - 0.45 * smoothstep(0.72, 1.0, bright));
        vec3 picture = print + clamp(light, 0.0, 1.0) * (1.0 - print) * take * 0.90;
        // Under type only a small common gain: at most 4.5 % per step, which keeps nine tenths of the type's contrast.
        vec3 plate = print * (1.0 + 0.045 * clamp(dot(light, vec3(0.45)), 0.0, 1.0));
        COLOR = vec4(mix(picture, plate, type), COLOR.a);
    } else {
        float peak = max(max(light.r, light.g), max(light.b, 0.0001));
        // It fades in and out below the level and above the name, so no edge shows.
        float cover = row ? smoothstep(0.10, 0.55, uv.x) * 0.42 : smoothstep(0.0, 0.30, uv.y) * smoothstep(1.0, 0.72, uv.y) * 0.75;
        COLOR = vec4(light / peak, clamp(peak, 0.0, 1.0) * cover * COLOR.a);
    }
}
