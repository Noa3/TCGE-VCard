// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    private Node3D _tidalInset = null!;
    private MeshInstance3D[] _tidalMeshes = Array.Empty<MeshInstance3D>();
    private MeshInstance3D _tidalWaterMesh = null!;

    private void InitializeTidalInset()
    {
        _tidalInset = GetNode<Node3D>("SharedTidalInset");
        _tidalMeshes = _tidalInset.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToArray();
        _tidalWaterMesh = _tidalMeshes.Single(mesh => mesh.Name == "TidalWater");
        // Borrow the existing public-palette/motion material; snapshots create no extra water state.
        _tidalWaterMesh.MaterialOverride = _water;
    }

    private void UpdateTidalPresentation()
    {
        if (_tidalInset is null) return;
        _tidalInset.Visible = _sharedPresentation && _confluencePresentation && Quality > 0 && !_emberActive && !_swampActive && !_sunlitActive;
        foreach (var mesh in _tidalMeshes)
            mesh.CastShadow = mesh == _tidalWaterMesh || Quality < 2
                ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
    }

    private void ReleaseTidalInset()
    {
        if (GodotObject.IsInstanceValid(_tidalWaterMesh)) _tidalWaterMesh.MaterialOverride = null;
    }
}
