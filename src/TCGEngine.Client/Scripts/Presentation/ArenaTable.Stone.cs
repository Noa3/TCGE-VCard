// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The stone court with its landscapes. It is more than half of everything a table reads, and a table that plays on a stage of its own
/// never shows it, so it joins the table when it is first needed. An edition without such a table does not carry the scene.
/// </summary>
public partial class ArenaTable
{
    public const string StoneScene = "res://Scenes/Match/StoneCourt.tscn";

    private bool _stone;
    private int _seats;

    /// <summary>The scenes a table of this look is built from, to read them before it opens.</summary>
    public static IEnumerable<string> ScenesFor(MatchPresentationProfile profile) =>
        profile.IsStage || profile.IsDuel || !ResourceLoader.Exists(StoneScene) ? [] : [StoneScene];

    /// <summary>Brings the stone in, once. False when this edition has none.</summary>
    internal bool EnsureStone()
    {
        if (_stone) return true;
        if (!ResourceLoader.Exists(StoneScene)) return false;
        var court = GD.Load<PackedScene>(StoneScene).Instantiate();
        // Its parts stand beside the lights and the cards under their own names, as if they had always been there.
        foreach (var part in court.GetChildren()) { part.Owner = null; court.RemoveChild(part); AddChild(part); }
        court.Free();
        if (Modules is null && ResourceLoader.Exists(ModulesScene))
        {
            var modules = GD.Load<PackedScene>(ModulesScene).Instantiate<SharedPlayerModules>();
            modules.Name = "SharedPlayerModules";
            AddChild(modules);
        }
        _natureInset = GetNode<Node3D>("SharedNatureInset");
        _ruinGarden = GetNode<SharedRuinGarden>("SharedRuinGarden");
        _natureMeshes = _natureInset.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToArray();
        var mesh = GetNode<MeshInstance3D>("Surface");
        _surface = (ShaderMaterial)mesh.Mesh.SurfaceGetMaterial(0).Duplicate();
        mesh.MaterialOverride = _surface;
        var surround = GetNode<MeshInstance3D>("StoneSurround");
        _surround = (ShaderMaterial)surround.Mesh.SurfaceGetMaterial(0).Duplicate();
        surround.MaterialOverride = _surround;
        foreach (var name in new[] { "LeftRail", "RightRail", "NearSeal", "FarSeal" })
            GetNode<Node3D>(name).Visible = false;
        var canal = GetNode("Dressing").FindChild("Water", true, false) as MeshInstance3D
            ?? throw new InvalidOperationException("Arena dressing is missing its Water mesh");
        _water = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/confluence-water.gdshader") };
        canal.MaterialOverride = _water;
        canal.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        InitializeBankCuts();
        InitializeTidalInset();
        InitializeEmberInset();
        InitializeSwampInset();
        InitializeSunlitInset();
        InitializeLandforms();
        InitializeMoorRelief();
        _stone = true;
        // What was said to the table before is said to its stone now.
        _installed = null; _stoneLightState = null;
        SetQuality(GraphicsPreset, ReducedMotion);
        ConfigureStoneSeats();
        return true;
    }

    private void ConfigureStoneSeats()
    {
        var seats = _seats; var shared = _sharedPresentation;
        _surround.SetShaderParameter("table_radius", shared ? TableGeometry.Radius(seats) : 13.8f);
        Modules?.Configure(seats);
        GetNode<Node3D>("SharedCentre").Visible = shared;
        UpdateNaturePresentation();
        foreach (var name in new[] { "Base", "Surface", "Dressing" }) GetNode<Node3D>(name).Visible = !shared && !_vcardVisible;
        var surround = GetNode<MeshInstance3D>("StoneSurround");
        GetNode<SharedRuinGarden>("SharedRuinGarden").SetSeats(seats, surround.Position.Y);
        surround.Visible = !_duelVisible && !_vcardVisible;
        var floor = (PlaneMesh)surround.Mesh;
        var extent = shared ? Math.Max(Math.Max(floor.Size.X, floor.Size.Y), TableGeometry.Radius(seats) * 4) : 0;
        surround.Scale = shared ? new Vector3(extent / floor.Size.X, 1, extent / floor.Size.Y) : Vector3.One;
        var polygon = GetNode<PolygonTable>("PolygonTable");
        polygon.Visible = shared;
        if (shared) polygon.Configure(seats, _surface, _water);
        _water.SetShaderParameter("authored_canal", !shared);
        _surface.SetShaderParameter("world_extent", shared ? Vector2.One * TableGeometry.Radius(seats) : new Vector2(11, 7));
        _surface.SetShaderParameter("shared_field", shared
            ? new Vector3(TableGeometry.FieldHalfWidth(seats, 0), MathF.Tan(MathF.PI / seats), TableGeometry.BattlefieldDepth / 2)
            : Vector3.Zero);
    }
}
