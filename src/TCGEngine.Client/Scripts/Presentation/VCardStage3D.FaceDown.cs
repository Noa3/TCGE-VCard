// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>The small eye mark a face-down VTuber's owner sees on its back: "you know this one, the opponent does not".</summary>
public partial class VCardStage3D
{
    /// <summary>The node name of the mark on a card actor, for the screen and checks.</summary>
    public const string FaceDownMarkName = "VCardFaceDownMark";

    private QuadMesh? _markMesh;
    private ShaderMaterial? _markMaterial;

    /// <summary>A new mark lying flat, to be added to a card actor; mesh and material are shared by every mark.</summary>
    public MeshInstance3D FaceDownMark()
    {
        _markMesh ??= Own(new QuadMesh { Size = new Vector2(.62f, .3f), Orientation = PlaneMesh.OrientationEnum.Y });
        if (_markMaterial is null)
        {
            _markMaterial = Own(new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/vcard-face-down-mark.gdshader") });
            _markMaterial.SetShaderParameter("tone", _near);
        }
        // On the card's edge towards its owner, just above the face, so it never hides the back's middle.
        return new MeshInstance3D { Name = FaceDownMarkName, Mesh = _markMesh, MaterialOverride = _markMaterial,
            Position = new Vector3(0, .075f, .45f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }
}
