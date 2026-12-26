// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley;

// One material for all piles; quantities are public, bounded instance data.
instance uniform float layer_count = 1.0;
uniform float groove_strength : hint_range(0.0, 1.0) = 0.65;
varying float stack_height;
varying float side_face;

void vertex() {
    // The shared unit-height BoxMesh is scaled by the renderer, not rebuilt per card.
    stack_height = VERTEX.y + 0.5;
    // Slight skew of a thick stack, not of its selectable top card or hit area.
    VERTEX.xz += vec2(.012,-.009) * (1.0-stack_height) * smoothstep(2.0,24.0,layer_count);
    side_face = 1.0 - abs(NORMAL.y);
}

void fragment() {
    float layers = clamp(layer_count, 1.0, 200.0);
    float fine_phase = stack_height * layers;
    float fine_visibility = 1.0 - smoothstep(0.25, 0.75, fwidth(fine_phase));
    float fine = pow(0.5 + 0.5 * cos(fine_phase * 6.2831853), 6.0) * fine_visibility;
    // Small bundles remain legible at table distance. Fade unresolved detail instead of aliasing.
    float bundle_phase = stack_height * clamp(layers / 10.0, 1.0, 3.0);
    float bundle_visibility = 1.0 - smoothstep(0.25, 0.75, fwidth(bundle_phase));
    float bundles = pow(0.5 + 0.5 * cos(bundle_phase * 6.2831853), 8.0) * bundle_visibility;
    float grooves = (fine * 0.36 + bundles * 0.2) * groove_strength * side_face;
    // Warm paper between the sleeve seams. Share the existing distance fade.
    float paper = side_face * bundles * groove_strength;
    ALBEDO = mix(vec3(0.63, 0.64, 0.58), vec3(.72, .665, .54), paper) * (1.0 - grooves);
    ROUGHNESS = mix(.88, .96, paper);
    METALLIC = 0.0;
}
