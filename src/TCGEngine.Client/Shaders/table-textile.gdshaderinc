// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// All colours from .tres are sRGB. The embroidery and loom textures are linear data.
uniform bool tailored = false;
uniform sampler2D embroidery : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D loom : filter_linear_mipmap, repeat_enable;
uniform vec4 felt : source_color;
uniform vec4 metal_thread : source_color;
uniform vec4 live_thread : source_color;
uniform vec4 rail_grain : source_color;
uniform float thread_light = 0.0;
uniform float acting_side = 0.0;

// Use planar metres, not screen pixels, for the stitch spacing. The woven filaments
// collapse to a quiet average under minification; broad dye clouds remain readable.
void textile(vec2 uv, vec2 m, float nap, float rim, float trim, float pulse,
        out vec3 dye, out vec3 slopes, out vec3 light, out float gloss, out float foil) {
    vec4 thread = texture(loom, m / 3.8);
    vec4 grain = texture(loom, m / vec2(4.3, 7.1));
    float gold = texture(embroidery, uv).r;
    float stitch = max(gold, trim);
    float nap_light = .84 + .27 * thread.b + .10 * nap;
    float vignette = clamp(1.16 - dot(uv-.5, uv-.5)*1.19, .55, 1.0);
    float cloud = texture(loom, uv * vec2(1.12,.23)).a;
    vec3 cloth = felt.rgb * nap_light * vignette * (.81+.34*cloud);
    vec3 wood = rail_grain.rgb * (.27+grain.a*grain.a*.88);
    dye = mix(mix(cloth, wood, rim), metal_thread.rgb * (.37+.42*thread.b), stitch);
    foil = .75*stitch;
    gloss = mix(mix(thread.b+.07, .39+.16*grain.a, rim), .31, stitch);
    slopes = vec3(mix(thread.rg, vec2(.5), .5*rim), 1.0);
    light = live_thread.rgb * (thread_light*gold*gold*.47 + pulse);
}
