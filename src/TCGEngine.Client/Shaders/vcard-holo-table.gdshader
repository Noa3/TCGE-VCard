// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled, fog_disabled;

// The light of a VCard version on the table: laid over the card's face, whose picture stays the one that was drawn once.
// Where the light stands follows from the place on the stage and a slow sweep, like a spot that wanders over the cards.

#include "vcard-holo.gdshaderinc"

uniform float strength = 0.3;
// 0 holds the sweep still (reduced motion).
uniform float drift = 1.0;
uniform vec2 size = vec2(1.0, 1.0);
// The whole print lies on the table instead of the square tile.
uniform bool whole_print = false;
// A turned card writes name and level upright, a quarter turn from its picture (CardFace.Turned).
uniform bool turned = false;
varying flat vec2 stand;

void vertex() {
    vec2 place = NODE_POSITION_WORLD.xz;
    stand = vec2(sin(place.x * 0.55 + TIME * 0.42 * drift), sin(place.y * 0.60 + TIME * 0.31 * drift + 1.3)) * 0.85;
}

void fragment() {
    vec2 at = turned ? vec2(1.0 - UV.y, UV.x) : UV;
    float keep;
    if (whole_print) {
        keep = smoothstep(0.09, 0.12, UV.y) * (1.0 - smoothstep(0.66, 0.70, UV.y));
    } else {
        // Level at the upper left, chips and name along the foot.
        keep = smoothstep(0.125, 0.175, length(at - vec2(0.1375))) * (1.0 - smoothstep(0.55, 0.68, at.y));
    }
    // Mixed in rather than added: a bright picture keeps its colours instead of burning out.
    vec3 light = holo_light(UV, size, stand);
    float peak = max(max(light.r, light.g), max(light.b, 0.0001));
    ALBEDO = pow(light / peak, vec3(2.2));
    // The rainbow covers the whole card, the shards only parts of it: small and from above it needs less.
    ALPHA = clamp(peak, 0.0, 1.0) * strength * keep * (look == 1 ? 0.62 : 0.90);
}
