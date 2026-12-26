// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Retained decorative exterior instances; only public table geometry and presentation settings.</summary>
public partial class SharedRuinGarden : Node3D
{
    private Node3D[] _modules = Array.Empty<Node3D>();
    private MeshInstance3D[] _meshes = Array.Empty<MeshInstance3D>();
    private MeshInstance3D[] _ferns = Array.Empty<MeshInstance3D>();
    private StandardMaterial3D _fernMaterial = null!;
    private Color _authoredFern, _fernTint, _fernTarget;
    private int _seats = -1, _quality = -1;
    private bool _confluence;
    private bool _reduced;
    private double _breezeTime;
    private (MeshInstance3D Mesh, int Corner)[] _sway = Array.Empty<(MeshInstance3D, int)>();

    public override void _Ready()
    {
        _modules = GetChildren().OfType<Node3D>().ToArray();
        _meshes = FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToArray();
        _ferns = _meshes.Where(mesh => mesh.Mesh.SurfaceGetMaterial(0)?.ResourceName == "Ruin_Fern").ToArray();
        if (_ferns.Length != _modules.Length || _ferns.Length == 0)
            throw new InvalidOperationException("Ruin garden requires one authored Ruin_Fern material batch per module.");
        // Imported meshes/materials remain borrowed; all retained ferns share one owned override.
        _fernMaterial = (StandardMaterial3D)_ferns[0].Mesh.SurfaceGetMaterial(0).Duplicate();
        // glTF imports retain COLOR_0 arrays without enabling their material use here.
        // Apply growth/edge colours on the owned override; colorless legacy meshes stay white-multiplied.
        _fernMaterial.VertexColorUseAsAlbedo = true;
        _authoredFern = _fernTint = _fernTarget = _fernMaterial.AlbedoColor;
        foreach (var fern in _ferns) fern.MaterialOverride = _fernMaterial;
        _sway = _modules.SelectMany((module, corner) => module.FindChildren("*", "MeshInstance3D", true, false)
            .OfType<MeshInstance3D>().Where(mesh => mesh.Mesh is ArrayMesh data
                && data.GetBlendShapeCount() == 1 && data.GetBlendShapeName(0) == "Breeze")
            .Select(mesh => (mesh, corner))).ToArray();
        if (_sway.Length != _modules.Length * 2)
            throw new InvalidOperationException("Each ruin requires its authored fern and rachis Breeze batches.");
        RefreshVisibility();
    }

    public void SetPalette(float white, float blue, float black, float red, float green)
    {
        // Inputs are the existing controller-balanced disclosed battlefield palette, not definitions.
        // Keep neutral/green exactly authored and vary only foliage, never roots, geometry or shadows.
        var total = white + blue + black + red + green;
        _fernTarget = total <= 0 ? _authoredFern : (
            Tint(1.35f, 1.05f, .68f) * white + Tint(.65f, .90f, 1.5f) * blue
            + Tint(.45f, .55f, .70f) * black + Tint(1.6f, .60f, .35f) * red
            + _authoredFern * green) / total;
    }

    public void UpdatePalette(float blend)
    {
        if (_fernTint.IsEqualApprox(_fernTarget)) return;
        _fernTint = _fernTint.Lerp(_fernTarget, blend);
        _fernMaterial.AlbedoColor = _fernTint;
    }

    private Color Tint(float red, float green, float blue) => new(
        Mathf.Clamp(_authoredFern.R * red, 0, 1), Mathf.Clamp(_authoredFern.G * green, 0, 1),
        Mathf.Clamp(_authoredFern.B * blue, 0, 1), _authoredFern.A);

    public void SetSeats(int seats, float groundHeight)
    {
        if (_seats == seats && Mathf.IsEqualApprox(Position.Y, groundHeight)) return;
        _seats = seats;
        Position = new Vector3(0, groundHeight, 0);
        if (seats is >= 3 and <= 6)
        {
            var outline = TableGeometry.Outline(seats);
            ReadOnlySpan<float> yawOffsets = [-.18f, .12f, -.07f, .21f, -.13f, .05f];
            for (var i = 0; i < seats; i++)
            {
                var vertex = outline[i];
                var outward = System.Numerics.Vector2.Normalize(vertex);
                // The triangular far apex has little screen-space depth behind its rim.
                // A compact retained group keeps card scale, the floor pivot and minimum clearance.
                var compactApex = seats == 3 && i == 2;
                _modules[i].Scale = Vector3.One * (compactApex ? .65f : 1f);
                var center = vertex + outward * (compactApex ? .9f : 2.8f);
                _modules[i].Position = new Vector3(center.X, 0, center.Y);
                // Fixed cosmetic variation keeps the shared asset from forming a repeated radial stamp.
                _modules[i].Rotation = new Vector3(0, MathF.Atan2(outward.X, outward.Y) + yawOffsets[i], 0);
            }
        }
        RefreshVisibility();
    }

    public void SetPresentation(int quality, bool confluence, bool reducedMotion = false)
    {
        quality = Math.Clamp(quality, 0, 2);
        if (_quality == quality && _confluence == confluence && _reduced == reducedMotion) return;
        _quality = quality; _confluence = confluence; _reduced = reducedMotion;
        foreach (var mesh in _meshes)
            mesh.CastShadow = quality == 2 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        var shared = _seats is >= 3 and <= 6;
        Visible = shared && _confluence && _quality > 0;
        for (var i = 0; i < _modules.Length; i++) _modules[i].Visible = shared && i < _seats;
        UpdateSwayState();
    }

    private bool SwayEnabled => _quality == 2 && !_reduced && _confluence && _seats is >= 3 and <= 6 && IsVisibleInTree();

    private void UpdateSwayState()
    {
        var active = SwayEnabled;
        if (!active)
            foreach (var (mesh, _) in _sway)
                if (GodotObject.IsInstanceValid(mesh)) mesh.SetBlendShapeValue(0, 0);
        SetProcess(active);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && IsNodeReady()) UpdateSwayState();
    }

    public override void _Process(double delta)
    {
        if (!SwayEnabled) { UpdateSwayState(); return; }
        _breezeTime = (_breezeTime + Math.Max(0, delta)) % (Math.Tau / .9);
        foreach (var (mesh, corner) in _sway)
            mesh.SetBlendShapeValue(0, _modules[corner].IsVisibleInTree()
                ? (float)Math.Sin(_breezeTime * .9 + corner * 1.173) : 0);
    }

    public override void _ExitTree()
    {
        SetProcess(false);
        foreach (var fern in _ferns)
            if (GodotObject.IsInstanceValid(fern) && fern.MaterialOverride == _fernMaterial) fern.MaterialOverride = null;
        _fernMaterial?.Dispose();
    }
}
