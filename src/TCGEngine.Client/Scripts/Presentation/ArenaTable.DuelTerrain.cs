// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    // Matches the five strips in duel-strata.png. Ties preserve this public, stable order.
    private static readonly string[] Landforms = ["White", "Blue", "Black", "Red", "Green"];
    private Node3D[][] _landforms = [];
    private Vector4 _nearLand, _farLand;

    private void InitializeLandforms()
    {
        _landforms = new[] { "NearLandforms", "FarLandforms" }.Select(side => {
            var root = GetNode<Node3D>(side);
            var forms = Landforms.Select(name => (Node3D)(root.FindChild(name, true, false)
                ?? throw new InvalidOperationException($"Missing {side}/{name}"))).ToArray();
            foreach (var form in forms) form.Visible = false;
            root.Visible = true;
            return forms;
        }).ToArray();
    }

    private static Vector4 ReadLand(EnvironmentWeights w)
    {
        Span<float> weights = stackalloc float[] { w.White, w.Blue, w.Black, w.Red, w.Green };
        int first = 0, second = 1;
        if (weights[second] > weights[first]) (first,second) = (second,first);
        for (int i=2; i<weights.Length; i++)
        {
            if (weights[i] > weights[first]) { second = first; first = i; }
            else if (weights[i] > weights[second]) second = i;
        }
        float pair = weights[first] + weights[second];
        return pair <= 0 ? Vector4.Zero : new(first, second, weights[second] / pair, Mathf.Clamp(w.Total*1.70f,0,1));
    }

    private void PublishLandforms()
    {
        _surface.SetShaderParameter("strata_near", _nearLand); _surface.SetShaderParameter("strata_far", _farLand);
        _surface.SetShaderParameter("strata_life", new Vector2(_moorNear.Surface.Z, _moorFar.Surface.Z));
        _surround.SetShaderParameter("strata_near", _nearLand); _surround.SetShaderParameter("strata_far", _farLand);
        RefreshLandformVisibility();
    }

    private void RefreshLandformVisibility()
    {
        for (int s = 0; s < _landforms.Length; s++)
        {
            var seat = s == 0 ? _nearLand : _farLand;
            // At an exact tie the floor mixes both landscapes. Don't claim a single dominant landmark.
            for (int i = 0; i < Landforms.Length; i++) _landforms[s][i].Visible = !TailoredDuel && Quality > 0 && seat.W > .12f && seat.Z < .499f && i == (int)seat.X;
        }
    }
}
