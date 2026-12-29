// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Bounded physical stacks. Unknown identities never enter a card surface.</summary>
public partial class TabletopZones3D : Node3D
{
    private readonly Dictionary<ZoneId, Node3D> _piles = new();
    private readonly Dictionary<ZoneKind, StandardMaterial3D> _materials = new();
    private PackedScene _card = null!;
    private PackedScene? _deck;
    private BoxMesh _pad = null!, _stack = null!;
    private ShaderMaterial _edges = null!;
    private PlaneMesh _pocket = null!;
    private ShaderMaterial _lining = null!;
    private bool _showPockets;

    /// <summary>The table draws the piles' places itself: no pads, no pedestal, the cards lie on the table.</summary>
    internal bool HideStands { get; set; }

    internal void SetPocketStyle(bool visible, Color accent)
    {
        _lining.SetShaderParameter("trim_color", accent);
        if (visible == _showPockets) return;
        _showPockets = visible;
        foreach (var pile in _piles.Values) pile.GetNode<Node3D>("Pocket").Visible = visible;
    }
    private OpponentHands3D? _backSource;
    public IReadOnlyDictionary<ZoneId, Node3D> Piles => _piles;

    public void SetPublicBackSource(OpponentHands3D source)
    {
        if (ReferenceEquals(_backSource, source)) return;
        if (_backSource is not null) _backSource.PublicBacksChanged -= RefreshPublicBacks;
        _backSource = source;
        _backSource.PublicBacksChanged += RefreshPublicBacks;
        RefreshPublicBacks();
    }

    private void RefreshPublicBacks()
    {
        if (!IsInsideTree()) return;
        foreach (var (id, pile) in _piles)
            pile.GetNode<CardActor3D>("Face").SetPublicBackTexture(
                VCardPileBack(id, pile) ??
                (id.Kind == ZoneKind.Library && id.Owner is { } owner ? _backSource?.PublicBackTexture(owner) : null));
    }

    public override void _Ready()
    {
        _card = GD.Load<PackedScene>("res://Scenes/Match/CardActor3D.tscn");
        _pad = new BoxMesh { Size = Vector3.One };
        _lining = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/pile-pocket.gdshader") };
        _pocket = new PlaneMesh { Size = new Vector2(1.63f, 2.11f), Material = _lining };
        _stack = new BoxMesh { Size = new Vector3(1.3f, 1, 1.82f) };
        _edges = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/card-stack-edges.gdshader") };
        SetProcess(false);
    }

    /// <summary>Stands a deck on its obsidian pedestal or takes it away. The model is read when the first table shows it: a stage never does.</summary>
    private void ShowPedestal(Node3D pile, bool shown)
    {
        var pedestal = pile.GetNodeOrNull<Node3D>("ObsidianPedestal");
        if (pedestal is null && shown)
        {
            _deck ??= GD.Load<PackedScene>("res://Assets/Environment/Stone/obsidian-deck.glb");
            pedestal = _deck.Instantiate<Node3D>(); pedestal.Name = "ObsidianPedestal";
            pile.AddChild(pedestal);
        }
        if (pedestal is not null) pedestal.Visible = shown;
    }

    public void Apply(IReadOnlyList<TabletopZone> zones, IReadOnlyDictionary<CardInstanceId, CardView> known,
        MatchPresentationProfile? presentation = null)
    {
        foreach (var id in _piles.Keys.Where(id => !zones.Any(z => z.Id == id)).ToArray())
        { var old = _piles[id]; RemoveChild(old); old.QueueFree(); _piles.Remove(id); ForgetPilePulse(id); }
        foreach (var zone in zones)
        {
            if (!_piles.TryGetValue(zone.Id, out var pile))
            {
                pile = new Node3D { Name = "Pile_" + zone.Id.Kind + "_" + zone.Id.Owner!.Value.Value + "_" + zone.Id.Slot };
                AddChild(pile); _piles.Add(zone.Id, pile);
                if (!_materials.TryGetValue(zone.Id.Kind, out var material))
                {
                    var color = zone.Id.Kind switch { ZoneKind.Graveyard => new Color("92829f"),
                        ZoneKind.Exile or ZoneKind.Banished => new Color("4b99ae"),
                        ZoneKind.CommandZone or ZoneKind.ExtraDeck => new Color("ba9458"), _ => new Color("537e77") };
                    material = new StandardMaterial3D { AlbedoColor = color.Darkened(.7f), Metallic = .35f,
                        Roughness = .6f, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = .14f };
                    _materials.Add(zone.Id.Kind, material);
                }
                var pocket = new MeshInstance3D { Name = "Pocket", Mesh = _pocket, Visible = _showPockets,
                    Position = Vector3.Down * .035f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                pile.AddChild(pocket);
                pocket.SetInstanceShaderParameter("mark", zone.Id.Kind switch
                {
                    ZoneKind.Graveyard => 1f, ZoneKind.Exile => 2f, ZoneKind.CommandZone => 3f, _ => 0f
                });
                var pad = new Node3D { Name = "Pad" }; pile.AddChild(pad);
                if (zone.Id.Kind == ZoneKind.Library) pad.Visible = false;
                foreach (var sign in new[] { -1, 1 })
                {
                    pad.AddChild(new MeshInstance3D { Mesh = _pad, MaterialOverride = material,
                        Position = new Vector3(sign * .76f, 0, 0), Scale = new Vector3(.035f, .045f, 2.02f) });
                    pad.AddChild(new MeshInstance3D { Mesh = _pad, MaterialOverride = material,
                        Position = new Vector3(0, 0, sign * 1.01f), Scale = new Vector3(1.52f, .045f, .035f) });
                }
                pile.AddChild(new MeshInstance3D { Name = "Stack", Mesh = _stack, MaterialOverride = _edges });
                var card = _card.Instantiate<CardActor3D>(); card.Name = "Face"; pile.AddChild(card);
                card.SetDisplayMode(CardDisplayMode.Full);
            }
            pile.Position = new Vector3(zone.Position.X, .08f, zone.Position.Y);
            pile.Rotation = new Vector3(0, zone.Yaw, 0); pile.Scale = Vector3.One * zone.Scale;
            pile.GetNode<MeshInstance3D>("Pocket").SetInstanceShaderParameter("vacant", zone.Count == 0 ? 1f : 0f);
            var height = TabletopPileAppearance.Height(zone.Count);
            var support = zone.Id.Kind == ZoneKind.Library && !HideStands ? .23f : .04f;
            if (HideStands)
            {
                pile.GetNode<Node3D>("Pad").Visible = pile.GetNode<Node3D>("Pocket").Visible = false;
                ShowPedestal(pile, false);
                support = -.03f;
            }
            else if (zone.Id.Kind == ZoneKind.Library) ShowPedestal(pile, presentation is not { IsStage: true });
            var stack = pile.GetNode<MeshInstance3D>("Stack"); stack.Visible = zone.Count > 0;
            stack.SetInstanceShaderParameter("layer_count", (float)TabletopPileAppearance.Layers(zone.Count));
            stack.Scale = new Vector3(1, height, 1); stack.Position = new Vector3(0, height / 2 + support, 0);
            var face = pile.GetNode<CardActor3D>("Face"); face.Visible = zone.Count > 0;
            face.SetPublicBackTexture(zone.Id.Kind == ZoneKind.Library && zone.Id.Owner is { } owner
                ? _backSource?.PublicBackTexture(owner) : null);
            var reference = zone.Top ?? new CardRefView(default, null, false, false, false, false);
            var data = zone.Top is { } top && known.TryGetValue(top.Id, out var visible) ? visible : null;
            face.SetCard(reference, data, presentation); face.MoveTo(new Vector3(0, height + support + .05f, 0), 0, true);
            if (!HideStands) ApplyVCardPile(zone, pile, face, presentation);
        }
    }

    public override void _ExitTree()
    {
        ClearPilePulses();
        foreach (var pulse in _pilePulses.Values) pulse.Material.Dispose();
        _pilePulses.Clear();
        if (_backSource is not null) _backSource.PublicBacksChanged -= RefreshPublicBacks;
        _backSource = null;
        foreach (var material in _materials.Values) material.Dispose();
        DisposeVCardPiles();
        _pocket?.Dispose(); _lining?.Dispose();
        _pad?.Dispose(); _stack?.Dispose(); _edges?.Dispose();
    }
}
