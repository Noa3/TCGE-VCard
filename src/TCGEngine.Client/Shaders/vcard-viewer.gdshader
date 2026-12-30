// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled, fog_disabled;

// One side of the card in the viewer. The picture keeps its own colours; what moves over it is the foil, which answers to the
// angle the card is really looked at, and the reflection of two lamps in its varnish. Nothing here runs by itself: a card that
// lies still is drawn once.

#include "vcard-holo.gdshaderinc"

// Read as the numbers the file holds, because the foil is mixed in those; turned into light at the end.
uniform sampler2D face : repeat_disable, filter_linear_mipmap_anisotropic;
// The part of the picture that is shown: position and size in texture coordinates.
uniform vec4 region = vec4(0.0, 0.0, 1.0, 1.0);
// The card's own dark edge round the picture, in card widths, and its colour.
uniform float inset = 0.0;
uniform vec3 rim = vec3(0.027, 0.102, 0.169);
uniform vec2 size = vec2(1.0, 1.3968);
uniform float strength = 0.55;
uniform float varnish = 0.20;
// The back: seen from the other side, so left and right change places.
uniform bool behind = false;
// Reads a little sharper than the engine would for a picture that is shown smaller than it is.
uniform float sharpness = 0.6;
// Below the first height and from the second on stands type; 0..1 of the picture.
uniform vec2 type_edges = vec2(0.095, 0.70);

varying vec3 eye;
varying vec3 out_there;
varying vec3 facing;

void vertex() {
    eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz - VERTEX;
    out_there = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz - CAMERA_POSITION_WORLD;
    facing = mat3(MODEL_MATRIX) * NORMAL;
}

float lamp(vec2 at, vec2 centre, vec2 half_size, float blur) {
    vec2 over = smoothstep(half_size + blur, half_size - blur, abs(at - centre));
    return over.x * over.y;
}

vec3 to_light(vec3 c) {
    return mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, lessThan(c, vec3(0.04045)));
}

void fragment() {
    vec2 at = UV * size;
    vec2 inner = size - 2.0 * inset;
    vec2 uv = (at - inset) / inner;
    vec2 edge = max(fwidth(uv), vec2(0.0001));
    vec2 cover = smoothstep(-edge, edge, uv) * smoothstep(-edge, edge, 1.0 - uv);
    vec2 look_up = region.xy + clamp(uv, 0.0, 1.0) * region.zw;
    vec4 picture = texture(face, look_up, -sharpness);
    if (inset > 0.0) {
        // A stored print keeps a few pixels of the pattern it was photographed on; they fade into the card's own edge.
        vec2 off = min(uv, 1.0 - uv) * inner;
        picture.a *= smoothstep(0.003, 0.013, min(off.x, off.y));
    }
    vec3 print = mix(rim, picture.rgb, inset > 0.0 ? cover.x * cover.y * picture.a : picture.a);

    vec3 from = normalize(eye);
    if (behind) from.xz = -from.xz;
    if (look > 0) {
        // Seen straight on, the light stands where it does on a flat card; turning the card sends it across and back.
        vec2 stand = vec2(-0.25, -0.35) + sin(from.xy * vec2(3.0, -3.0));
        vec3 light = holo_light(uv, inner, stand) * strength;
        float type = max(1.0 - smoothstep(type_edges.x - 0.012, type_edges.x + 0.015, uv.y), smoothstep(type_edges.y - 0.035, type_edges.y, uv.y));
        print = mix(print, holo_print(print, light, strength, holo_open(uv), type), cover.x * cover.y);
    }

    // Two lamps behind the viewer, a wide one and a narrow one. Neither stands in a card that is held straight.
    vec3 bounce = reflect(normalize(out_there), normalize(facing));
    float shine = 0.0;
    if (bounce.z > 0.05) {
        vec2 there = bounce.xy / bounce.z;
        shine = lamp(there, vec2(-0.78, 0.55), vec2(0.30, 0.60), 0.16) + 0.6 * lamp(there, vec2(0.92, 0.10), vec2(0.07, 0.90), 0.05);
    }
    // Varnish reflects more the flatter it is looked at.
    float graze = pow(1.0 - clamp(abs(from.z), 0.0, 1.0), 3.0);
    float gloss = clamp(shine * varnish + graze * 0.22, 0.0, 1.0);
    ALBEDO = to_light(print + (vec3(0.96, 0.98, 1.0) - print) * gloss);
}
