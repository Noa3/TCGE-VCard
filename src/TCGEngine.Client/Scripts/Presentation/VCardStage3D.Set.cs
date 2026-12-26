// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;
using static TCGEngine.Client.Presentation.VCardStageLayout;

namespace TCGEngine.Client.Presentation;

/// <summary>The VCard set pieces under and between the cards: live stages, truss lines, Backstage lamps, Mascot podiums, the World's screen.</summary>
/// <remarks>
/// Built once per stage (<see cref="VCardStage3D.Configure"/>) from the models of <c>Assets/VCardStage</c>, fitted to the
/// layout's sizes; the pieces never move, only their light and the lamps' materials change with the game
/// (<c>VCardStage3D.Cues</c>). Every piece is registered by name in <see cref="SetPieces"/> with the floor area it
/// covers, which is what the native check projects against the cards.
/// </remarks>
public partial class VCardStage3D
{
    private static readonly StringName ToneName = "tone", LevelName = "level", PoolName = "pool";
    private readonly Dictionary<string, Node3D> _setPieces = new();
    private readonly Dictionary<string, Rect2> _setAreas = new();
    private readonly Dictionary<(int Side, int Slot), MeshInstance3D[]> _lamps = new();
    // Every piece lit in a seat's colour, with its side: they follow the turn and the combat flash together.
    private readonly List<(GeometryInstance3D Piece, int Side)> _lit = new();
    private ShaderMaterial? _screen;
    private StandardMaterial3D? _lampOn, _lampOff;
    private Color _near, _far;

    /// <summary>The set pieces by name (<c>LiveStage_Near</c>, <c>Truss_Far</c>, <c>WorldScreen</c>, ...), for checks.</summary>
    public IReadOnlyDictionary<string, Node3D> SetPieces => _setPieces;

    /// <summary>The floor area each set piece covers, in table units (x across, y towards the viewer), for checks.</summary>
    public IReadOnlyDictionary<string, Rect2> SetAreas => _setAreas;

    private static string SideName(int side) => side > 0 ? "Near" : "Far";

    private void BuildSet()
    {
        var root = new Node3D { Name = "Set" };
        AddChild(root);
        _lampOn = Own(new StandardMaterial3D { AlbedoColor = new Color("ffbf6e"), EmissionEnabled = true,
            Emission = VCardStageStyle.DressingLamp, EmissionEnergyMultiplier = 2.2f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
        _lampOff = Own(new StandardMaterial3D { AlbedoColor = new Color("3a2a1a"), EmissionEnabled = true,
            Emission = VCardStageStyle.DressingLamp, EmissionEnergyMultiplier = .08f, Roughness = .4f });

        foreach (var side in new[] { 1, -1 })
        {
            var name = SideName(side);
            // The far half is the near one turned round, like the cards' places: its models face the other way.
            var turned = new Vector3(0, side > 0 ? 0 : Mathf.Pi, 0);

            // The live stage: a raised deck under the Active Spot and its Supports, a spotlight pool on the performer.
            var stage = LiveStage(side);
            var live = Pad("LiveStage_" + name, "live-pad", .55f, ToGodot(stage.HalfSize), ToGodot(stage.Center), turned);
            Register(root, live, Area(stage)); Light(live, side);
            live.SetInstanceShaderParameter(PoolName, new Vector4(0, side * ActiveDepth, 1.15f, 1));

            BuildTruss(root, side, turned);

            // The dressing-room lamps: a short column of bulbs beside every Backstage slot, lit while a VTuber waits.
            for (var slot = 0; slot < BackstageSlots; slot++)
            {
                var at = BackstageLamp(side, slot);
                var lamp = new Node3D { Name = $"Lamp_{name}_{slot + 1}", Position = new Vector3(at.X, 0, at.Y) };
                var mount = new MeshInstance3D { Name = "Mount", Mesh = Model("vanity") };
                Dress(mount); lamp.AddChild(mount);
                var bulbs = new MeshInstance3D[3];
                for (var b = 0; b < 3; b++)
                {
                    bulbs[b] = new MeshInstance3D { Name = "Bulb" + b, Mesh = Model("bulb"), MaterialOverride = _lampOff,
                        Position = new Vector3(0, .062f, (b - 1) * .34f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                    lamp.AddChild(bulbs[b]);
                }
                _lamps[(side, slot)] = bulbs;
                Register(root, lamp, new Rect2(at.X - .07f, at.Y - .62f, .14f, 1.24f));
            }

            // The Mascot's podium: round, a little lower than the stage, in mint.
            var podiumAt = ToGodot(Podium(side));
            var podium = new MeshInstance3D { Name = "Podium_" + name, Mesh = Model("podium"), Position = new Vector3(podiumAt.X, 0, podiumAt.Y) };
            var scale = PodiumRadius / Math.Max(.1f, HalfOf(podium.Mesh, "Top").X);
            podium.Scale = new Vector3(scale, 1, scale);
            Dress(podium);
            Register(root, podium, new Rect2(podiumAt - new Vector2(PodiumRadius, PodiumRadius), new Vector2(PodiumRadius, PodiumRadius) * 2));
            Light(podium, side, VCardStageStyle.Mascot);
            podium.SetInstanceShaderParameter(PoolName, new Vector4(podiumAt.X, podiumAt.Y, .8f, .6f));
        }

        // The World's LED screen between the halves.
        var screenRect = WorldScreen;
        _screen = Own(new ShaderMaterial { Shader = Asset<Shader>("res://Shaders/vcard-led-screen.gdshader") });
        _screen.SetShaderParameter("gold", VCardStageStyle.World);
        _screen.SetShaderParameter("near_tone", _near); _screen.SetShaderParameter("far_tone", _far);
        _screen.SetShaderParameter("half_size", ToGodot(screenRect.HalfSize));
        var world = Pad("WorldScreen", "world-screen", .34f, ToGodot(screenRect.HalfSize), ToGodot(screenRect.Center), Vector3.Zero, _screen, "Screen", .095f);
        Register(root, world, Area(screenRect));
        world.SetInstanceShaderParameter(ToneName, VCardStageStyle.World);

        BuildHouse(root);
    }

    /// <summary>
    /// A pad from its model, fitted to the layout's half size. <paramref name="slot"/> is the face that measures it and
    /// <paramref name="border"/> how far the pad reaches past that face.
    /// </summary>
    private MeshInstance3D Pad(string name, string model, float corner, Vector2 half, Vector2 at, Vector3 turned, Material? screen = null, string slot = "Top", float border = 0)
    {
        var made = HalfOf(Model(model), slot) + new Vector2(border, border);
        var pad = new MeshInstance3D { Name = name, Mesh = Fitted(model, made, corner, half - made), Position = new Vector3(at.X, 0, at.Y), Rotation = turned };
        Dress(pad, screen);
        return pad;
    }

    /// <summary>
    /// The girder between the stage and the Backstage, repeated from one bay, with small lamps turned towards the stage -
    /// the line that makes the row behind it the wings.
    /// </summary>
    private void BuildTruss(Node3D root, int side, Vector3 turned)
    {
        var truss = new Node3D { Name = "Truss_" + SideName(side), Position = new Vector3(0, BackstagePadRise, side * TrussDepth) };
        var bay = Model("stage-truss").GetAabb().Size.X;
        var count = Math.Max(1, Mathf.RoundToInt(BackstageHalfWidth * 2 / bay));
        var fit = BackstageHalfWidth * 2 / count;
        var girder = Many("Girder", Model("stage-truss"), _setMaterial!, Enumerable.Range(0, count)
            .Select(i => new Transform3D(Basis.FromScale(new Vector3(fit / bay, 1, 1)), new Vector3(-BackstageHalfWidth + (i + .5f) * fit, 0, 0))).ToArray());
        // Between the Backstage slots, so no lamp sits beside a card's middle. The model looks at -z: the near stage lies there.
        var lamps = Many("Pars", Model("par"), _setMaterial!, Enumerable.Range(0, BackstageSlots + 1)
            .Select(i => new Transform3D(Basis.FromEuler(turned), new Vector3((i - BackstageSlots / 2f) * BackstagePitch, 0, 0))).ToArray());
        truss.AddChild(girder); truss.AddChild(lamps);
        Register(root, truss, new Rect2(-BackstageHalfWidth, side * TrussDepth - .1f, BackstageHalfWidth * 2, .2f));
        Light(girder, side); Light(lamps, side);
    }

    private void Register(Node3D root, Node3D piece, Rect2 floorArea, bool area = true)
    {
        root.AddChild(piece);
        _setPieces[piece.Name] = piece;
        if (area) _setAreas[piece.Name] = floorArea;
        if (piece is GeometryInstance3D geometry) geometry.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    /// <summary>Gives a piece its seat's colour (or another) and lets it follow that seat's light.</summary>
    private void Light(GeometryInstance3D piece, int side, Color? tone = null)
    {
        piece.SetInstanceShaderParameter(ToneName, tone ?? (side > 0 ? _near : _far));
        _lit.Add((piece, side));
    }

    private static Rect2 Area(SetRect rect) => new(rect.Left, rect.Far, rect.HalfSize.X * 2, rect.HalfSize.Y * 2);

    private void ForgetSet()
    {
        _setPieces.Clear(); _setAreas.Clear(); _lamps.Clear(); _lit.Clear();
        _screen = null; _lampOn = null; _lampOff = null;
        _cueView = null; _turnKnown = false; _markMesh = null; _markMaterial = null;
    }
}
