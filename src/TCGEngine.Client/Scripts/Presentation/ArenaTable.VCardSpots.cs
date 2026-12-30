// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    /// <summary>How far above white the VCard stage draws its LED lines while a glow takes them up.</summary>
    private const float VCardNeon = 1.7f;

    /// <summary>The VCard stage while it is the table's set piece; null on every other table.</summary>
    public VCardStage3D? VCardStage => _vcardVisible ? _vcardStage : null;

    /// <summary>
    /// The VCard stage lets everything brighter than white shine - its LED lines, lava, lamps - which card faces and texts never
    /// are, and has the glow from the middle quality on.
    /// </summary>
    partial void ConfigureStageGlow(bool advanced)
    {
        if (_vcardVisible)
        {
            if (Graphics.Glow == GraphicsOptions.Auto) _environment.GlowEnabled |= advanced && Quality > 0;
            _environment.GlowHdrThreshold = 1; _environment.GlowHdrScale = .5f;
            _environment.GlowIntensity = .7f; _environment.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive;
        }
        if (_vcardStage is null) return;
        _vcardStage.SetNeon(_environment.GlowEnabled ? VCardNeon : 1);
        _vcardStage.Mist = ShowMist;
        ShowMist(_vcardStage.MistColour, _vcardStage.MistAmount);
    }

    /// <summary>The mist of a VCard World: it lies in the pit round the deck, below everything a player reads.</summary>
    private void ShowMist(Color colour, float amount)
    {
        var on = _vcardVisible && Quality > 0 && amount > .001f;
        _environment.FogEnabled = on;
        if (!on) return;
        _environment.FogMode = Godot.Environment.FogModeEnum.Exponential;
        _environment.FogDensity = 0;
        _environment.FogHeight = -.12f; _environment.FogHeightDensity = .75f * amount;
        _environment.FogLightColor = colour; _environment.FogLightEnergy = .13f;
        _environment.FogSunScatter = 0; _environment.FogAerialPerspective = 0;
    }
}
