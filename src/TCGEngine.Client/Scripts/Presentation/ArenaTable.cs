// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable : Node3D
{
    private ShaderMaterial _surface = null!, _water = null!;
    private ShaderMaterial _surround = null!;
    private Godot.Environment _environment = null!;
    private EnvironmentWeights _nearTarget, _farTarget;
    private Vector4 _near, _far;
    private float _nearGreen, _farGreen;
    private readonly Vector4[] _sectorData = new Vector4[6], _sectorWeights = new Vector4[6];
    private readonly EnvironmentWeights[] _sectorTargets = new EnvironmentWeights[6];
    private int _sectorCount;
    private Node3D _natureInset = null!;
    private SharedRuinGarden _ruinGarden = null!;
    private MeshInstance3D[] _natureMeshes = Array.Empty<MeshInstance3D>();
    private bool _sharedPresentation;
    public bool ReducedMotion { get; private set; }
    public int Quality { get; private set; } = 1;
    public Vector4 NearWeights => _near;
    public float NearGreen => _nearGreen;

    /// <summary>
    /// The seat modules of a shared table of three to six players. They belong to the tables of the games that seat
    /// that many players; an edition without such a game carries neither the scene nor its models.
    /// </summary>
    private const string ModulesScene = "res://Scenes/Match/SharedTables/SharedPlayerModules.tscn";

    private SharedPlayerModules? Modules => GetNodeOrNull<SharedPlayerModules>("SharedPlayerModules");

    public override void _Ready()
    {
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
        var world = GetNode<WorldEnvironment>("WorldEnvironment");
        _environment = (Godot.Environment)world.Environment.Duplicate();
        world.Environment = _environment;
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
        GetViewport().SizeChanged += UpdateTableResolution;
        GetWindow().SizeChanged += UpdateTableResolution;
        SetQuality(1, false);
    }

    // An edition's own table body (its game's Table folder); called after every change of the shared table's dressing.
    partial void DressEditionTable();

    public void SetSharedTable(int seats)
    {
        var shared = seats is >= 3 and <= 6;
        _tableSides = shared ? seats : 0;
        _sharedPresentation = shared;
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
        DressEditionTable();
    }


    public void Apply(PlayerView view)
    {
        var seats = TableLayout.IsShared(view) ? TableLayout.Seats(view) : Array.Empty<TableSeat>();
        SetCouncilSeats(seats);
        var palette = EnvironmentInfluence.ForControllers(view, view.Players.Select(p => p.Id).Append(view.Viewer), out var publicCards);
        ApplyLivingFields(view, seats, palette, publicCards);
        ApplyMoorBanks(view, palette);
        SetEmberInfluence(palette);
        _sectorCount = seats.Count;
        _surface.SetShaderParameter("seat_count", _sectorCount);
        var inputPlayer = PlayerHudPresentation.PublicInputPlayer(view);
        for (var i = 0; i < 6; i++)
        {
            _sectorTargets[i] = i < _sectorCount ? palette[seats[i].Player] : default;
            _sectorData[i] = i < _sectorCount ? new Vector4(seats[i].X, seats[i].Z, _sectorData[i].Z,
                seats[i].Player == inputPlayer ? 2 : seats[i].Player == view.ActivePlayer ? 1 : 0) : Vector4.Zero;
        }
        _nearPriority = inputPlayer == view.Viewer;
        var acting = view.Players.FirstOrDefault(p => PlayerHudPresentation.SeatHasInput(view, p));
        float side = acting is null ? 0f : acting.Id == view.Viewer ? 1f : -1f;
        _surface.SetShaderParameter("acting_side", view.Outcome is null && view.Players.Count == 2 ? side : 0f);
        _duelStage?.SetState(ReducedMotion, Quality, _nearPriority);
        _vcardStage?.SetState(ReducedMotion, Quality, _nearPriority);
        _nearTarget = palette[view.Viewer];
        var others = view.Players.Where(p => p.Id != view.Viewer).ToArray();
        // Multiple opponents share the far ambience; each half remains public-only.
        var far = others.Select(p => palette[p.Id]).ToArray();
        _farTarget = far.Length == 0 ? default : new(far.Average(w => w.White), far.Average(w => w.Blue),
            far.Average(w => w.Black), far.Average(w => w.Red), far.Average(w => w.Green));
        DressEditionTable();
    }

    public void SetQuality(int quality, bool reducedMotion)
    {
        GraphicsPreset = Math.Clamp(quality, 0, 3);
        Quality = Math.Min(GraphicsPreset, 2); ReducedMotion = reducedMotion;
        SetLivingVisibility();
        AdvanceMoorRing(0);
        RefreshLandformVisibility();
        RefreshMoorRelief();
        _surround.SetShaderParameter("normal_strength", Quality == 0 ? 0f : .6f);
        UpdateNaturePresentation();
        _duelStage?.SetState(ReducedMotion, Quality, _nearPriority); SetOwnDuelTableState();
        _vcardStage?.SetState(ReducedMotion, Quality, _nearPriority);
        GetNode<DirectionalLight3D>("KeyLight").ShadowEnabled = Quality > 0;
        ConfigureRendering();
        UpdateDuelStoneLighting();
        _surface.SetShaderParameter("motion", reducedMotion || Quality == 0 ? 0f : 1f);
        _surface.SetShaderParameter("detail", Quality == 0 ? 0f : 1f);
        _water.SetShaderParameter("motion", reducedMotion || Quality == 0 ? 0f : 1f);
        _water.SetShaderParameter("detail", Quality == 0 ? 0f : 1f);
        DressEditionTable();
    }

    public override void _Process(double delta)
    {
        AnimateLamps((float)delta);
        AdvanceMoorRing(delta);
        var a = ReducedMotion ? 1f : 1 - Mathf.Exp(-(float)delta * 1.2f);
        UpdateEmberHeat(a, delta);
        UpdateSunlitGlow(a);
        UpdateSwampPalette(a);
        _ruinGarden.UpdatePalette(a);
        _near = _near.Lerp(new Vector4(_nearTarget.White, _nearTarget.Blue, _nearTarget.Black, _nearTarget.Red), a);
        _far = _far.Lerp(new Vector4(_farTarget.White, _farTarget.Blue, _farTarget.Black, _farTarget.Red), a);
        _nearGreen = Mathf.Lerp(_nearGreen, _nearTarget.Green, a);
        _farGreen = Mathf.Lerp(_farGreen, _farTarget.Green, a);
        _surface.SetShaderParameter("near_weights", _near);
        _surface.SetShaderParameter("far_weights", _far);
        _surface.SetShaderParameter("near_green", _nearGreen);
        _surface.SetShaderParameter("far_green", _farGreen);
        for (var i = 0; i < _sectorCount; i++)
        {
            var w = _sectorTargets[i];
            _sectorWeights[i] = _sectorWeights[i].Lerp(new Vector4(w.White, w.Blue, w.Black, w.Red), a);
            _sectorData[i].Z = Mathf.Lerp(_sectorData[i].Z, w.Green, a);
        }
        _surface.SetShaderParameter("seat_data", _sectorData);
        _surface.SetShaderParameter("seat_weights", _sectorWeights);
        var total = (_near + _far) * .5f;
        var greenPair = _nearGreen + _farGreen;
        if (_sectorCount > 0)
        {
            // One physical shared channel: fold the already disclosed, interpolated sectors equally.
            // The near/far split remains the two-player presentation, not a viewer-biased shared mix.
            total = Vector4.Zero; var green = 0f;
            for (var i = 0; i < _sectorCount; i++)
            { total += _sectorWeights[i]; green += _sectorData[i].Z; }
            total /= _sectorCount;
            greenPair = green * 2 / _sectorCount;
        }
        _water.SetShaderParameter("tint", new Color(.025f + total.W * .17f + total.X * .10f,
            .14f + greenPair * .07f, .18f + total.Y * .10f + total.Z * .08f));
    }

    public override void _ExitTree()
    {
        GetWindow().SizeChanged -= UpdateTableResolution;
        GetViewport().SizeChanged -= UpdateTableResolution;
        ReleaseLivingFields(); ReleaseBankCuts(); ReleaseMoorFinishes(); ReleaseSunlitInset();
        ReleaseSwampInset(); ReleaseEmberInset(); ReleaseTidalInset();
        _surface?.Dispose(); _water?.Dispose(); _surround?.Dispose(); _environment?.Dispose();
    }
}
