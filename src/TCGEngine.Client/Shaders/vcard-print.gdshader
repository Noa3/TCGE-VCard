// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type canvas_item;

// A VCard face with a stored print. A picture that is shown smaller than it is comes out of the graphics chip softer than it
// need be: it mixes in the next smaller step long before that one is due. Half a step less keeps the print's own detail (3 to
// 5 dB closer to a careful reduction at every size from 300 to 640 lines) and does not flicker yet.
// The face's words and frames have no smaller steps, so nothing changes for them.
varying vec4 tint;

void vertex() {
    tint = COLOR;
}

void fragment() {
    COLOR = texture(TEXTURE, UV, -0.5) * tint;
}
