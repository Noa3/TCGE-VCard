// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley;

// A flat felt well under the existing pile. No collision, disclosure, or card-shaped hologram.
uniform vec4 trim_color : source_color;
instance uniform float mark = 0.0;
instance uniform float vacant = 0.0;

float line_at(float d, float w) {
    float aa = max(.003, fwidth(d)*.65);
    return 1.0-smoothstep(w-aa,w+aa,abs(d));
}

void fragment() {
    vec2 p = (UV-.5)*vec2(1.63,2.11);
    vec2 q = abs(p)-vec2(.67,.91);
    float d = length(max(q,vec2(0.0)))+min(max(q.x,q.y),0.0)-.122;
    if (d > 0.0) { discard; }
    float edge = line_at(d+.038,.015);
    float stops = smoothstep(.40,.53,abs(p.x))*smoothstep(.66,.77,abs(p.y));
    float inset = smoothstep(.006,.18,-d);
    // Graveyard: two stacked chevrons. Exile: a broken orbit. Command: a crown.
    float glyph = 0.0;
    vec3 ink = trim_color.rgb;
    if (mark == 1.0) {
        float y = p.y+.63*abs(p.x);
        glyph = max(line_at(y-.01,.026),line_at(y-.21,.026))*(1.0-smoothstep(.208,.23,abs(p.x)));
        ink = mix(ink,vec3(.62,.50,.85),.64);
    } else if (mark == 2.0) {
        glyph = line_at(length(p)-.208,.024)*smoothstep(.045,.09,abs(p.y+p.x));
        glyph = max(glyph,line_at(p.y+p.x,.027)*(1.0-smoothstep(.30,.33,length(p))));
        ink = mix(ink,vec3(.11,.68,.91),.72);
    } else if (mark == 3.0) {
        vec2 crown = vec2(abs(p.x),p.y);
        float cut = max(crown.x-.22,max(crown.y-.12,-crown.y-.14+1.29*min(crown.x,.22-crown.x)));
        glyph = max(line_at(cut,.021),line_at(p.y-.20,.021)*step(abs(p.x),.22));
    }
    float metal = max(edge*(.48+.52*stops),glyph*vacant*.62);
    ALBEDO = mix(vec3(.009,.015,.023)*(.44+.56*inset),ink*.5,metal);
    ROUGHNESS = mix(.88,.34,metal);
    METALLIC = metal*.68;
    EMISSION = ink*(.15*metal+.07*stops*edge);
    // Preserve dark felt and the empty-slot marks on the sRGB fallback path.
    if (OUTPUT_IS_SRGB) {
        ALBEDO = sqrt(ALBEDO);
        EMISSION = sqrt(EMISSION);
    }
}
