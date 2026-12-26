// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    private Node3D _emberInset = null!;
    private MeshInstance3D[] _emberMeshes = Array.Empty<MeshInstance3D>();
    private MeshInstance3D _emberChannels = null!;
    private StandardMaterial3D _emberMaterial = null!;
    private bool _emberActive;
    private float _emberHeat, _emberHeatTarget;
    private Color _emberEmissionBase, _emberEmission, _emberEmissionTarget;
    private double _emberPulseTime;
    private bool EmberPulseActive => Quality == 2 && !ReducedMotion && _emberInset.Visible;

    private void InitializeEmberInset()
    {
        _emberInset = GetNode<Node3D>("SharedEmberInset");
        _emberMeshes = _emberInset.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToArray();
        _emberChannels = _emberMeshes.Single(mesh => mesh.Name == "EmberChannels");
        _emberMaterial = (StandardMaterial3D)_emberChannels.Mesh.SurfaceGetMaterial(0).Duplicate();
        _emberEmissionBase = _emberEmission = _emberEmissionTarget = _emberMaterial.Emission;
        _emberChannels.MaterialOverride = _emberMaterial;
    }

    private void SetEmberInfluence(IReadOnlyDictionary<PlayerId, EnvironmentWeights> palette)
    {
        // Reuse the snapshot-local disclosed battlefield projection, equally weighted per controller.
        // No card definitions or retained hidden metadata are inspected by this component.
        float white = 0, blue = 0, black = 0, red = 0, green = 0;
        foreach (var weight in palette.Values)
        { white += weight.White; blue += weight.Blue; black += weight.Black; red += weight.Red; green += weight.Green; }
        SetSwampPalette(white, blue, black, red, green);
        SetSunlitPalette(white, blue, black, red, green);
        _ruinGarden.SetPalette(white, blue, black, red, green);
        var total = white + blue + black + red + green;
        // Hue follows the same disclosed palette as geometry; population still drives heat separately.
        // Keep the imported mono-red and empty-palette endpoint, never mutate the borrowed material.
        _emberEmissionTarget = total <= 0 ? _emberEmissionBase : (
            new Color(1f, .84f, .46f) * white + new Color(.10f, .32f, .95f) * blue
            + new Color(.25f, .05f, .55f) * black + _emberEmissionBase * red
            + new Color(.25f, .78f, .10f) * green) / total;
        _emberActive = red > .01f && red > white && red > blue && red > black && red > green;
        _swampActive = black > .01f && black > white && black > blue && black > red && black > green;
        _sunlitActive = white > .01f && white > blue && white > black && white > red && white > green;
        _emberHeatTarget = palette.Count == 0 ? 0 : Mathf.Clamp(red * 4 / palette.Count, 0, 1);
        _sunlitGlowTarget = palette.Count == 0 ? 0 : Mathf.Clamp(white * 4 / palette.Count, 0, 1);
        UpdateNaturePresentation();
    }

    private void UpdateEmberPresentation()
    {
        if (_emberInset is null) return;
        _emberInset.Visible = _sharedPresentation && _confluencePresentation && Quality > 0 && _emberActive && !_swampActive;
        if (!EmberPulseActive) { _emberPulseTime = 0; ApplyEmberEnergy(); }
        foreach (var mesh in _emberMeshes)
            mesh.CastShadow = mesh == _emberChannels || Quality < 2
                ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
    }

    private void UpdateEmberHeat(float blend, double delta)
    {
        _emberHeat = Mathf.Lerp(_emberHeat, _emberHeatTarget, blend);
        _emberEmission = _emberEmission.Lerp(_emberEmissionTarget, blend);
        _emberMaterial.Emission = _emberEmission;
        _emberPulseTime = EmberPulseActive && double.IsFinite(delta) && delta > 0
            ? (_emberPulseTime + delta) % 6.0 : EmberPulseActive ? _emberPulseTime : 0;
        ApplyEmberEnergy();
    }

    private void ApplyEmberEnergy()
    {
        // Slow, low-amplitude breathing uses the existing owned material, never extra lights.
        var pulse = EmberPulseActive ? 1f + .08f * (float)Math.Sin(_emberPulseTime * Math.Tau / 6.0) : 1f;
        _emberMaterial.EmissionEnergyMultiplier = (.3f + _emberHeat * 1.5f) * pulse;
    }

    private void ReleaseEmberInset()
    {
        if (GodotObject.IsInstanceValid(_emberChannels)) _emberChannels.MaterialOverride = null;
        _emberMaterial?.Dispose();
    }
}
