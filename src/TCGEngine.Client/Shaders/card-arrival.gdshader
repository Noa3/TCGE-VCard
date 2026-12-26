// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
uniform sampler2D seal : filter_linear_mipmap, repeat_disable;
uniform vec4 tint : source_color = vec4(0.4, 1.0, 0.7, 1.0);
uniform float progress = 0.0;
uniform float style = 0.0;
uniform float reveal = 0.0;
uniform bool column = false;
uniform float strength = 1.0;
void fragment() {
    float fade = smoothstep(0.0, 0.09, progress) * (1.0 - smoothstep(0.52, 1.0, progress));
    float mask = 0.0;
    if (column) {
        float lanes = UV.x * (style > 0.5 ? 18.0 : 26.0);
        float lane = floor(lanes);
        float seed = fract(sin(lane * 37.71) * 15731.19);
        float y = fract(seed + progress * (0.65 + seed * 0.55));
        float dot_x = abs(fract(lanes) - 0.5);
        float dot_y = abs((1.0 - UV.y) - y);
        float width = style > 0.5 ? 0.10 : 0.19;
        mask = (1.0 - smoothstep(width, width * 2.0, dot_x)) * (1.0 - smoothstep(0.007, 0.026, dot_y));
        mask *= smoothstep(0.0,0.1,1.0-UV.y) * (1.0-smoothstep(0.6,1.0,1.0-UV.y));
        mask *= 0.75 * (1.0 - reveal * 0.6);
    } else {
        vec2 p = UV * 2.0 - 1.0;
        float r = length(p);
        float angle = atan(p.y,p.x);
        float a = progress * (style > 0.5 ? -0.22 : 0.12);
        mat2 rot = mat2(vec2(cos(a),-sin(a)),vec2(sin(a),cos(a)));
        float art = texture(seal, (rot * p) * 0.5 + 0.5).r;
        float band = smoothstep(0.58,0.65,r) * (1.0-smoothstep(0.91,0.97,r));
        // Fast initial impact, slow settling edge. Widen sub-pixel rings without adding energy.
        float settle = 1.0 - (1.0 - progress) * (1.0 - progress);
        float wave_r = 0.68 + settle * 0.22;
        float spread = max(0.026, fwidth(r));
        float wave = (1.0 - smoothstep(0.005,spread,abs(r-wave_r))) * 0.45 * (0.026 / spread);
        float halo = exp(-abs(r - 0.79) * 24.0) * 0.14;
        if (style > 0.5) {
            float sides = style > 1.5 ? 4.0 : 6.0;
            float sector = 6.283185 / sides;
            float polygon = cos(floor(0.5 + angle / sector) * sector - angle) * r;
            float ring = 1.0-smoothstep(0.006,0.018,abs(polygon - 0.69));
            float inner = 1.0-smoothstep(0.004,0.012,abs(polygon - 0.61));
            float arc = fract(angle * 2.8 + progress * 0.5);
            float segments = smoothstep(.20,.30,arc) * (1.0 - smoothstep(.94,1.0,arc));
            art = ring + inner * segments * 0.55;
            halo *= 1.5;
        }
        mask = (art * 0.62 + wave * 0.7 + halo * (1.0 + .8 * (1.0 - settle))) * band;
    }
    float alpha = clamp(mask * fade * strength,0.0,0.8);
    ALBEDO = tint.rgb;
    EMISSION = tint.rgb * (style > 0.5 ? 1.25 : 0.6);
    ALPHA = alpha;
}
