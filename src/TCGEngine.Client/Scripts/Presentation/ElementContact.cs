// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

// Visual vocabulary, not game rules or deck classification. Numbers are also used by the contact material.
internal enum TerrainElement { None, Meadow, Water, Mire, Fire, Wood, Wastes, Snow }
internal enum ContactFinish { None, Quench, Estuary, Burn, TidalSand, Peat, Hedgerow, Fumarole, Glass, Ice, Frost, Scree }

internal static class ElementContact
{
    public static TerrainElement Read(EnvironmentWeights colour, DistrictSignals district)
    {
        if (district.Snow>0) return TerrainElement.Snow;
        if (district.Kind==2 && colour.Total==0) return TerrainElement.Wastes;
        Span<float> w=stackalloc float[]{colour.White,colour.Blue,colour.Black,colour.Red,colour.Green};
        int best=0; float next=0;
        for(int i=1;i<w.Length;i++) {
            if(w[i]>w[best]) { next=w[best]; best=i; } else next=Math.Max(next,w[i]);
        }
        // An even two-colour mix has no single material front. It still keeps its mixed ground finish.
        return w[best]>0 && w[best]>1.15f*next ? (TerrainElement)(best+1) : TerrainElement.None;
    }

    public static ContactFinish Between(TerrainElement a,TerrainElement b)
    {
        if(a>b) (a,b)=(b,a);
        if(a==TerrainElement.None || a==b) return ContactFinish.None;
        return (a,b) switch {
            (TerrainElement.Water,TerrainElement.Fire) or (TerrainElement.Fire,TerrainElement.Snow)=>ContactFinish.Quench,
            (TerrainElement.Water,TerrainElement.Snow)=>ContactFinish.Ice,
            (_,TerrainElement.Snow)=>ContactFinish.Frost,
            (TerrainElement.Fire,TerrainElement.Wastes)=>ContactFinish.Glass,
            (TerrainElement.Water,TerrainElement.Wastes) or (TerrainElement.Meadow,TerrainElement.Water)=>ContactFinish.TidalSand,
            (_,TerrainElement.Wastes)=>ContactFinish.Scree,
            (TerrainElement.Water,TerrainElement.Mire) or (TerrainElement.Water,TerrainElement.Wood)=>ContactFinish.Estuary,
            (TerrainElement.Mire,TerrainElement.Fire)=>ContactFinish.Fumarole,
            (TerrainElement.Meadow,TerrainElement.Fire) or (TerrainElement.Fire,TerrainElement.Wood)=>ContactFinish.Burn,
            (TerrainElement.Meadow,TerrainElement.Mire) or (TerrainElement.Mire,TerrainElement.Wood)=>ContactFinish.Peat,
            (TerrainElement.Meadow,TerrainElement.Wood)=>ContactFinish.Hedgerow,
            _=>ContactFinish.None
        };
    }
}
