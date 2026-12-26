// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

// A solid mote of a World's air (petals, leaves, ash, confetti, feathers): it covers what lies behind it, a little lit.
#include "res://Shaders/vcard-world-mote.gdshaderinc"

void fragment() {
    float c = mote(UV * 2.0 - 1.0);
    ALBEDO = tone.rgb * energy * world_level();
    ALPHA = clamp(c * tone.a, 0.0, 1.0);
}
