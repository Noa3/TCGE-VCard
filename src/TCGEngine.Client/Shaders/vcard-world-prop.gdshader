// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

shader_type spatial;
render_mode diffuse_burley, specular_disabled;

// The props of a World's surroundings (Assets/VCardWorlds/models, made by the art tools' VCardWorlds/props.py). One material
// for every prop: the vertex colour says what a point is - r how much it glows, g how light its body is, b which of the
// World's colours it takes (0 the main light, .5 the second, 1 the accent). `sway` bends tall, soft props (kelp, trees)
// with their height. They stand in the house's dark: the key light shapes them, their glow is the World's own.
#include "res://Shaders/vcard-world.gdshaderinc"

uniform float motion = 1.0;
uniform float glow_energy = 2.2;
uniform float body_tint = 0.30;
instance uniform float sway = 0.0;
instance uniform float rise = 1.0;           // 0 sunk below the pit, 1 standing

varying vec3 tint;
varying vec3 light;
varying vec3 body;

void vertex() {
    vec3 root = MODEL_MATRIX[3].xyz;
    float t = TIME * motion;
    float h = max(VERTEX.y, 0.0);
    VERTEX.x += sway * h * h * 0.04 * sin(t * 0.9 + root.x * 0.7 + root.z * 0.4);
    VERTEX.z += sway * h * h * 0.03 * cos(t * 0.7 + root.z * 0.6);
    VERTEX.y -= (1.0 - rise) * 6.0;
    World w = world_at(root.xz);
    float pick = COLOR.b;
    light = pick < 0.1 ? world_to_a.rgb : pick > 0.9 ? world_to_c.rgb : world_to_b.rgb;
    tint = mix(world_to_b.rgb, world_to_a.rgb, 0.5);
    body = vec3(COLOR.g);
}

void fragment() {
    float glow = COLOR.r;
    // Dark bodies in the house's dark, outlined by the World's light: the silhouette reads, the key light does not grey it.
    vec3 base = mix(vec3(0.010, 0.011, 0.015), vec3(0.075, 0.075, 0.085), body.r);
    ALBEDO = mix(base, base * (0.4 + tint * 1.6), body_tint);
    ROUGHNESS = 0.9;
    float rim = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.0);
    // A big face that glows softly (a sunshade, a cloud) keeps its form: lit from above and one side, darker where it turns
    // away. Seen from the player's camera it was one flat patch of colour. Only a lamp or a neon tube shines evenly.
    vec3 lamp = (VIEW_MATRIX * vec4(normalize(vec3(-0.55, 0.60, 0.40)), 0.0)).xyz;
    float form = 0.07 + 0.60 * pow(clamp(dot(normalize(NORMAL), lamp) * 0.5 + 0.5, 0.0, 1.0), 4.0);
    form = mix(form, 1.0, smoothstep(0.45, 0.8, glow));
    // The World's own light from above on one side and its second colour from the ground: bodies get a bright and a dark side.
    vec3 n = normalize(NORMAL);
    float lit_side = pow(clamp(dot(n, lamp), 0.0, 1.0), 1.5);
    vec3 below = (VIEW_MATRIX * vec4(0.25, -0.85, 0.45, 0.0)).xyz;
    vec3 shape = world_to_a.rgb * lit_side * 0.16 + world_to_b.rgb * clamp(dot(n, normalize(below)), 0.0, 1.0) * 0.07;
    float pulse = 0.85 + 0.15 * sin(TIME * motion * 1.7 + COLOR.g * 11.0);
    EMISSION = (light * glow * glow_energy * form * pulse + shape * (0.4 + 0.6 * body.r) * (1.0 - glow) + tint * (0.04 + 0.9 * rim) * (0.35 + 0.65 * body.r)) * world_level() * world_to_a.a;
}
