// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    private Node3D _sunlitInset = null!;
    private MeshInstance3D[] _sunlitMeshes = Array.Empty<MeshInstance3D>();
    private MeshInstance3D _sunlitInlay = null!;
    private StandardMaterial3D _sunlitMaterial = null!;
    private bool _sunlitActive;
    private float _sunlitGlow, _sunlitGlowTarget;
    private Color _sunlitEmissionBase, _sunlitEmission, _sunlitEmissionTarget;

    private void InitializeSunlitInset()
    {
        _sunlitInset = GetNode<Node3D>("SharedSunlitInset");
        _sunlitMeshes = _sunlitInset.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToArray();
        _sunlitInlay = _sunlitMeshes.Single(mesh => mesh.Name == "SunlitInlay");
        _sunlitMaterial = (StandardMaterial3D)_sunlitInlay.Mesh.SurfaceGetMaterial(0).Duplicate();
        _sunlitEmissionBase = _sunlitEmission = _sunlitEmissionTarget = _sunlitMaterial.Emission;
        _sunlitInlay.MaterialOverride = _sunlitMaterial;
    }

    private void SetSunlitPalette(float white, float blue, float black, float red, float green)
    {
        // Use the existing disclosed controller palette, independently of glow and geometry selection.
        var total = white + blue + black + red + green;
        _sunlitEmissionTarget = total <= 0 ? _sunlitEmissionBase : (
            _sunlitEmissionBase * white + new Color(.12f, .50f, .95f) * blue
            + new Color(.30f, .12f, .55f) * black + new Color(.95f, .24f, .06f) * red
            + new Color(.24f, .72f, .25f) * green) / total;
    }

    private void UpdateSunlitPresentation()
    {
        if (_sunlitInset is null) return;
        _sunlitInset.Visible = _sharedPresentation && _confluencePresentation && Quality > 0 && _sunlitActive;
        foreach (var mesh in _sunlitMeshes)
            mesh.CastShadow = mesh == _sunlitInlay || Quality < 2
                ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
    }

    private void UpdateSunlitGlow(float blend)
    {
        _sunlitGlow = Mathf.Lerp(_sunlitGlow, _sunlitGlowTarget, blend);
        _sunlitEmission = _sunlitEmission.Lerp(_sunlitEmissionTarget, blend);
        _sunlitMaterial.Emission = _sunlitEmission;
        _sunlitMaterial.EmissionEnergyMultiplier = .15f + _sunlitGlow * .85f;
    }

    private void ReleaseSunlitInset()
    {
        if (GodotObject.IsInstanceValid(_sunlitInlay)) _sunlitInlay.MaterialOverride = null;
        _sunlitMaterial?.Dispose();
    }
}
