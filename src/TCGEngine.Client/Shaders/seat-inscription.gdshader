// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley;

uniform sampler2D slate : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D slate_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D slate_orm : filter_linear_mipmap, repeat_enable;
instance uniform vec4 public_tint : source_color = vec4(0.16, 0.32, 0.35, 1.0);

varying vec3 die_local;
varying vec2 tangent_xz;
varying vec2 binormal_xz;

void vertex() {
    die_local = VERTEX;
    tangent_xz = TANGENT.xz;
    binormal_xz = BINORMAL.xz;
}

void fragment() {
    vec3 grain = texture(slate, UV).rgb;
    vec3 orm = texture(slate_orm, UV).rgb;
    // One fine scored oval around the emblem. Soften its edge at distance; leave the counter alone.
    vec2 seal = (die_local.xz - vec2(0.0,-0.335)) / vec2(0.495,0.310);
    float radius = length(seal);
    float aa = max(fwidth(radius) * 0.65, 0.005);
    float score = (1.0 - smoothstep(0.008, 0.012 + aa, abs(radius-1.0))) * step(0.088, die_local.y);
    // A turned groove in the broad face, not a second brass rim. The well and the
    // pierced glyphs have real edges; confine the lapidary finish to the upper face.
    vec2 p = die_local.xz;
    float r = length(p);
    float face = smoothstep(.086,.089,die_local.y)*(1.0-smoothstep(.654,.668,r));
    float d = r-.538;
    float fw = max(.002,fwidth(r)*.55);
    float hollow = (1.0-smoothstep(.009,.019+fw,abs(d)))*face;
    float lip = (1.0-smoothstep(.003,.012+fw,abs(abs(d)-.020)))*face;
    vec2 radial = p/max(.001,r);
    vec2 slope = p*.64*face - radial*sign(d)*lip*.34;
    // Texture and broader polish share the imported tangent frame. Keep the slate
    // dielectric; its colour follows only the already-public seat pigment.
    vec3 mineral = vec3(.014,.050,.059) + .46*public_tint.rgb;
    vec3 bed = mix(grain,vec3(.038,.053,.061),.50*face);
    ALBEDO = (.002 + bed) * mineral * (1.0-.56*hollow) * (1.0-.42*score);
    vec3 sampled = texture(slate_normal, UV).rgb;
    vec2 tilt = vec2(dot(slope,tangent_xz),dot(slope,binormal_xz));
    NORMAL_MAP = vec3(clamp(.5+(sampled.xy-.5)*.82+.5*tilt,vec2(.025),vec2(.975)),sampled.z);
    NORMAL_MAP_DEPTH = 1.0;
    ROUGHNESS = clamp(orm.g * mix(.72,.43,face) + .24*hollow + .10*score,.24,.82);
    // The freshly lapped shoulder reflects the sky; the recessed, rough cut does not.
    SPECULAR = mix(.51,.24,hollow);
    AO = orm.r * (1.0-.47*hollow) * (1.0-.18*score);
    METALLIC = orm.b;
}
