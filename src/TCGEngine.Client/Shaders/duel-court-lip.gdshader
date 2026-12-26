// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley;
uniform sampler2D stone : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D stone_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D stone_orm : filter_linear_mipmap, repeat_enable;
varying float arris;
void vertex() { arris = VERTEX.y; }
void fragment() {
    vec3 slate = texture(stone, UV).rgb;
    vec3 finish = texture(stone_orm, UV).rgb;
    float wire = smoothstep(.055,.064,arris);
    ALBEDO = mix(slate * vec3(.24,.29,.32),vec3(.32,.21,.10) * (.8 + slate.r),wire);
    NORMAL_MAP = texture(stone_normal, UV).rgb;
    NORMAL_MAP_DEPTH = mix(.50,.17,wire);
    AO = finish.r;
    ROUGHNESS = mix(clamp(finish.g,.70,.92),.36,wire);
    METALLIC = wire*.73;
    SPECULAR = mix(.26,.52,wire);
}
