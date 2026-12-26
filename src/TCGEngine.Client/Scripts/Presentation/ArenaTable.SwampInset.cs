// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    private Node3D _swampInset = null!;
    private MeshInstance3D[] _swampMeshes = Array.Empty<MeshInstance3D>();
    private MeshInstance3D _swampWaterMesh = null!;
    private ShaderMaterial _swampWater = null!;
    private bool _swampActive;
    private static readonly Color SwampBaseTint = new(.045f, .085f, .055f);
    private Color _swampTint = SwampBaseTint, _swampTintTarget = SwampBaseTint;

    private void InitializeSwampInset()
    {
        _swampInset = GetNode<Node3D>("SharedSwampInset");
        _swampMeshes = _swampInset.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToArray();
        _swampWaterMesh = _swampMeshes.Single(mesh => mesh.Name == "SwampWater");
        // Share the shader, not mutable palette state: ordinary blue water must remain unchanged.
        _swampWater = (ShaderMaterial)_water.Duplicate();
        _swampWater.SetShaderParameter("authored_canal", false);
        _swampWater.SetShaderParameter("calm_flow", false);
        _swampWater.SetShaderParameter("tint", _swampTint);
        _swampWaterMesh.MaterialOverride = _swampWater;
    }

    private void SetSwampPalette(float white, float blue, float black, float red, float green)
    {
        // Blend only the same disclosed, controller-balanced palette that selects the centre.
        // Normalize hue independently of intensity, preserving the original mono-black water.
        var total = white + blue + black + red + green;
        _swampTintTarget = total <= 0 ? SwampBaseTint : (
            new Color(.20f, .19f, .11f) * white + new Color(.025f, .18f, .32f) * blue
            + SwampBaseTint * black + new Color(.32f, .075f, .025f) * red
            + new Color(.035f, .26f, .11f) * green) / total;
    }

    private void UpdateSwampPalette(float blend)
    {
        _swampTint = _swampTint.Lerp(_swampTintTarget, blend);
        _swampWater.SetShaderParameter("tint", _swampTint);
    }

    private void UpdateSwampPresentation()
    {
        if (_swampInset is null) return;
        _swampInset.Visible = _sharedPresentation && _confluencePresentation && Quality > 0 && _swampActive;
        foreach (var mesh in _swampMeshes)
            mesh.CastShadow = mesh == _swampWaterMesh || Quality < 2
                ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
        _swampWater.SetShaderParameter("motion", ReducedMotion || Quality == 0 ? 0f : 1f);
        _swampWater.SetShaderParameter("detail", Quality == 0 ? 0f : 1f);
    }

    private void ReleaseSwampInset()
    {
        if (GodotObject.IsInstanceValid(_swampWaterMesh)) _swampWaterMesh.MaterialOverride = null;
        _swampWater?.Dispose();
    }
}
