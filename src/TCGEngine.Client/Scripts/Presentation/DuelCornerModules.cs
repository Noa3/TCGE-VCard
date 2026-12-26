// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Saved decorative corner instances, tinted only by the public game profile.</summary>
public partial class DuelCornerModules : Node3D
{
    private StandardMaterial3D? _accent;
    private MeshInstance3D[] _lights = Array.Empty<MeshInstance3D>();

    public override void _Ready()
    {
        _lights = FindChildren("Circuit", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToArray();
        _accent = new StandardMaterial3D { Metallic = .45f, Roughness = .32f, EmissionEnabled = true, EmissionEnergyMultiplier = .65f };
        foreach (var light in _lights) light.MaterialOverride = _accent;
    }

    public void Configure(MatchPresentationProfile profile, bool shown)
    {
        Visible = shown;
        if (!shown || _accent is null) return;
        var colour = new Color(profile.Accent);
        _accent.AlbedoColor = colour.Darkened(.3f); _accent.Emission = colour;
    }

    public override void _ExitTree()
    {
        foreach (var light in _lights) light.MaterialOverride = null;
        _lights = Array.Empty<MeshInstance3D>();
        _accent?.Dispose(); _accent = null;
    }
}
