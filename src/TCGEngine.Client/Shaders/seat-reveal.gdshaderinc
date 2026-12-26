// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// Reserve a die opening through the authored bank from the normal player camera.
// Use the same world-space cut in depth and directional shadow passes. The cut
// terminates inside the existing stone lip; branches can still frame the outside.
uniform vec4 near_reveal = vec4(0.0);
uniform vec4 far_reveal = vec4(0.0);
uniform vec2 reveal_height = vec2(0.0);
uniform vec3 reveal_eye = vec3(0.0);
bool inside_reveal(vec3 p, vec4 seat, float y) {
    if (seat.z <= 0.0 || seat.w <= 0.0) return false;
    vec2 ground = p.xz + (p.xz-reveal_eye.xz)*((p.y-y)/max(.1,reveal_eye.y-p.y));
    vec2 q = (ground-seat.xy)/(seat.zw*1.22);
    return dot(q,q)<1.0;
}
bool reserved_for_die(vec3 p) {
    return inside_reveal(p,near_reveal,reveal_height.x) || inside_reveal(p,far_reveal,reveal_height.y);
}
