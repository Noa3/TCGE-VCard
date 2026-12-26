// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// Seat-space binding for the same natural material in a rectangular duel or a polygon sector.
// None of these values come from a deck list or a private resource pool.
uniform int habitat_count = 0;
uniform float habitat_swell : hint_range(0.0,1.0) = 1.0;
uniform vec4 habitat_ink[6];
uniform vec4 habitat_climate[6]; // green fraction, relative life, room/seat seed, expression
uniform float habitat_motifs[6];
// x: district, y: expression, z: snow cover, w: disclosed night face. Same parcel index as ink.
uniform vec4 habitat_district[6];
// x: WUBRG bit mask (1/2/4/8/16), y: colour count, z: disclosed {C} land intensity, w: reserved.
uniform vec4 habitat_geology[6];

bool habitat_quartz_waste(vec4 geology, vec4 district) {
    return geology.z > 0.0 && geology.y < .5 && (district.y <= 0.0 || int(district.x) == 2);
}

float habitat_quartz_strength(vec4 geology) {
    return smoothstep(0.0,1.0,geology.z);
}

vec4 habitat_ground_district(vec4 district, vec4 geology, bool quartz_waste) {
    if (quartz_waste) {
        // Use the existing fractured plates even without a separate Wastes district signal.
        district.x = 2.0;
        district.y = max(district.y,smoothstep(0.0,.32,geology.z));
    } else if (tlb_has_deposits(geology)) {
        // Keep demarcated terrain readable underneath a strong named district.
        district.y *= .77;
    }
    return district;
}

int habitat_parcel(vec2 ground, out vec2 local, out float coverage) {
    if (habitat_count == 2) {
        float side = ground.y < 0.0 ? -1.0 : 1.0;
        local = vec2(ground.x+.45,abs(ground.y)-2.6);
        // The entire physical half is the landscape; reserve just the brass compass and seam.
        coverage = smoothstep(.055,.26,abs(ground.y)) * smoothstep(3.04,3.47,length(ground));
        return side < 0.0 ? 1 : 0;
    }
    int pick=0; float best=-1.e8;
    for(int i=0;i<6;i++) {
        if(i>=habitat_count) { break; }
        float dist=dot(ground, seat_data[i].xy);
        if(dist>best) { best=dist; pick=i; }
    }
    vec2 n=normalize(seat_data[pick].xy); vec2 off=ground-seat_data[pick].xy;
    local=vec2(dot(off,vec2(n.y,-n.x)),dot(off,n));
    // Top geometry already ends at the physical rim. Use the actual sector bisectors,
    // not the smaller card placement outline. Leave a narrow joint between neighbours.
    float slope=shared_field.y;
    float seam=(dot(ground,n)*slope-abs(local.x))/sqrt(1.0+slope*slope);
    coverage=smoothstep(.035,.32,seam)*smoothstep(3.34,3.78,length(ground));
    return pick;
}

float habitat_relief(vec2 ground) {
    if(habitat_count<2) { return 0.0; }
    float mask; vec2 p; int s=habitat_parcel(ground,p,mask);
    vec4 c=habitat_climate[s];
    if(mask*c.w<.001) { return 0.0; }
    // Real interpolated relief, bounded below the playing cards (actors rest at .1 metres).
    // The larger silhouettes are meshes on the margins; never slide the card actors to fit terrain.
    vec4 geology=habitat_geology[s];
    vec4 d=habitat_district[s];
    bool quartz_waste=habitat_quartz_waste(geology,d);
    d=habitat_ground_district(d,geology,quartz_waste);
    float relief=0.0;
    if (d.y < 1.0 || !quartz_waste) {
        relief=biome_height(p,habitat_ink[s],c.x,c.y,c.z,TIME*motion,habitat_swell,geology);
    }
    if (d.y>0.0) { relief=mix(relief,district_height(p,int(d.x),c.z,c.y,0.0,d.w),d.y); }
    if (geology.z>0.0) {
        vec3 fault=dgr_quartz(p,c.z,quartz_waste);
        relief+=habitat_quartz_strength(geology)*(quartz_waste
            ? .21*fault.x-.15*fault.y : .046*fault.x-.033*fault.y);
    }
    if (d.z>0.0) { relief+=.085*dgr_drift(p+dgr_key(c.z),c.y,d.z).x; }
    return .056 * mask * c.w * clamp(relief,0.0,1.0);
}
