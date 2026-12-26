// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// Two strongest public colours per seat; x/y atlas rows in WUBRG order,
// z secondary proportion, w coverage. An empty or concealed field has w == 0.
uniform sampler2D duel_strata : source_color, filter_linear_mipmap, repeat_disable;
uniform vec4 strata_near = vec4(0.0);
uniform vec4 strata_far = vec4(0.0);
uniform vec2 strata_life = vec2(0.0);

vec2 stratum_uv(vec2 tile, float row, float margin) {
    return vec2(tile.x, (row + clamp(tile.y, margin, 1.0-margin)) * 0.2);
}

vec2 seat_tile(vec2 pos) {
    // One full composition per seat. Rotate the far half; never mirror a repeated grid across cards.
    return vec2((pos.y < 0.0 ? -pos.x : pos.x) / 22.0 + 0.5, abs(pos.y) / 7.0);
}

float secondary_island(vec2 pos, float share) {
    // Material islands rather than averaging every pigment into grey. Larger input weights
    // occupy more of the half; the boundary never shifts the playable court.
    float contour = 0.5 + 0.24 * sin(pos.x * 0.69 + pos.y * 0.34) + 0.19 * sin(pos.y * 1.2 - pos.x * 0.34);
    return smoothstep(contour - 0.10, contour + 0.10, share);
}

vec4 seat_stratum(sampler2D atlas, vec2 pos, vec4 seat) {
    vec2 tile = seat_tile(pos);
    vec4 primary = texture(atlas, stratum_uv(tile, seat.x, .006));
    if (seat.z < .001) { return primary; }
    return mix(primary, texture(atlas, stratum_uv(tile, seat.y, .006)), secondary_island(pos, seat.z));
}

// A broad mineral stain from the same stone, without its bright hairline fractures.
// Each 416-texel seat is exactly 13 texels high at mip 5. Stay half a texel inside its row.
vec3 stratum_body(vec2 pos, vec4 seat) {
    vec2 tile = seat_tile(pos);
    vec3 primary = textureLod(duel_strata, stratum_uv(tile, seat.x, .04), 5.0).rgb;
    if (seat.z < .001) { return primary; }
    vec3 secondary = textureLod(duel_strata, stratum_uv(tile, seat.y, .04), 5.0).rgb;
    return mix(primary, secondary, secondary_island(pos,seat.z));
}
