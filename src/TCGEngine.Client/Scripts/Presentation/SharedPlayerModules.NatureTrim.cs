// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class SharedPlayerModules
{
    private (Node3D Root, MeshInstance3D[] Meshes)[]? _natureTrims;
    private int _trimQuality = -1;
    private bool _trimConfluence;

    public void SetNatureTrim(int quality, bool confluence)
    {
        if (_natureTrims is not null && _trimQuality == quality && _trimConfluence == confluence) return;
        _natureTrims ??= FindChildren("RootboundTrim*", "Node3D", true, false).OfType<Node3D>()
            .Select(root => (root, root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
                .Concat(root is MeshInstance3D mesh ? new[] { mesh } : Array.Empty<MeshInstance3D>()).ToArray())).ToArray();
        _trimQuality = quality; _trimConfluence = confluence;
        foreach (var (root, meshes) in _natureTrims)
        {
            root.Visible = confluence && quality > 0;
            foreach (var mesh in meshes)
                mesh.CastShadow = quality == 2
                    ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }
}
