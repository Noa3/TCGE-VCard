// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded;

// The LED meter on a VCard pile's stand: twenty segments along the strip, lit up to the pile's public count
// (`fill`, 0..1). One material for every pile; the count and the seat colour are instance data.

instance uniform float fill = 0.0;
instance uniform vec4 tone : source_color = vec4(0.37, 0.84, 1.0, 1.0);

varying float along;

void vertex() {
    // The strip is a unit BoxMesh scaled by its node: x runs from -0.5 to 0.5 along it.
    along = VERTEX.x + 0.5;
}

void fragment() {
    float segments = 20.0;
    float index = floor(along * segments);
    float inside = step(0.18, fract(along * segments)) * step(fract(along * segments), 0.86);
    float lit = step(index + 0.5, fill * segments);
    vec3 off = tone.rgb * 0.10;
    ALBEDO = mix(vec3(0.02, 0.03, 0.045), mix(off, tone.rgb * 1.4, lit), inside);
}
