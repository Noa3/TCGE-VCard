// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The house round the VCard deck: barricades, side screens, speaker stacks, the light rig with its moving heads, and
/// the audience with its light sticks, several rows deep, sinking into the dark.
/// </summary>
/// <remarks>
/// <para>
/// The towers, stacks and girders of one side stand in an editable scene (<c>Assets/VCardStage/house-side.tscn</c>, x = 0
/// is the deck's edge); it is placed on the right and, turned round, on the left. Its <c>Marker3D</c> nodes named
/// <c>Head*</c> carry the moving heads. The audience is planted here, because where nobody can stand depends on that
/// scene: rows of three figures near the deck, a simpler one behind, each block one <c>MultiMesh</c> per side so the
/// camera can drop what it does not see.
/// </para>
/// <para>
/// Nothing here stands inside the deck, the beams lean outwards, and all motion is shader time: no work per frame.
/// </para>
/// </remarks>
public partial class VCardStage3D
{
    /// <summary>Height of the pit's floor the house stands on.</summary>
    private const float PitDepth = -.9f;

    /// <summary>Rows of the audience at the sides and at the two ends, and how far apart rows and neighbours stand.</summary>
    private const int SideRows = 19, EndRows = 6, NearRows = 4, MiddleRows = 11;
    private const float RowPitch = .53f, SeatPitch = .47f;

    private readonly List<ShaderMaterial> _houseMaterials = new();
    private readonly List<(MultiMeshInstance3D Block, int Order)> _crowd = new();
    private readonly List<MultiMeshInstance3D> _halos = new();
    private MultiMeshInstance3D? _beams;

    /// <summary>Half the size of the deck, from its model.</summary>
    public Vector2 DeckHalf { get; private set; }

    private void BuildHouse(Node3D root)
    {
        root.AddChild(Pit());
        BuildBarricade(root);

        var heads = new List<Transform3D>(); var taken = new List<Rect2>();
        var scene = Asset<PackedScene>(AssetFolder + "house-side.tscn");
        foreach (var sign in new[] { 1, -1 })
        {
            var side = scene.Instantiate<Node3D>();
            side.Name = sign > 0 ? "House_Right" : "House_Left";
            side.Transform = new Transform3D(new Basis(Vector3.Up, sign > 0 ? 0 : Mathf.Pi), new Vector3(sign * DeckHalf.X, 0, 0));
            Register(root, side, default, area: false);
            foreach (var piece in side.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            {
                var at = InStage(piece);
                Dress(piece); Light(piece, at.Origin.Z >= 0 ? 1 : -1);
                var box = at * piece.GetAabb();
                if (box.Position.Y < -.5f) taken.Add(new Rect2(box.Position.X, box.Position.Z, box.Size.X, box.Size.Z).Grow(.16f));
            }
            heads.AddRange(side.FindChildren("Head*", "Marker3D", true, false).OfType<Marker3D>().Select(InStage));
        }
        BuildHeads(root, heads);
        BuildAudience(root, taken);
    }

    /// <summary>A node's place in the stage's own space, also before the stage is in the tree.</summary>
    private Transform3D InStage(Node3D node)
    {
        var at = node.Transform;
        for (var parent = node.GetParent(); parent is Node3D above && above != this; parent = above.GetParent()) at = above.Transform * at;
        return at;
    }

    private MeshInstance3D Pit()
    {
        var floor = Own(new StandardMaterial3D { AlbedoColor = new Color("020306"), Roughness = .9f, MetallicSpecular = .1f });
        return new MeshInstance3D { Name = "Pit", Mesh = Own(new PlaneMesh { Size = new Vector2(90, 70) }), MaterialOverride = floor,
            Position = new Vector3(0, PitDepth, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    private MultiMeshInstance3D Many(string name, Mesh mesh, Material material, IReadOnlyList<Transform3D> places, IReadOnlyList<Color>? data = null)
    {
        var many = Own(new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = data is not null, Mesh = mesh, InstanceCount = places.Count });
        for (var i = 0; i < places.Count; i++)
        {
            many.SetInstanceTransform(i, places[i]);
            if (data is not null) many.SetInstanceCustomData(i, data[i]);
        }
        return new MultiMeshInstance3D { Name = name, Multimesh = many, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    /// <summary>The barricade: modules in a line round the deck, cut corners included, a half each in its seat's colour.</summary>
    private void BuildBarricade(Node3D root)
    {
        const float gap = .46f, module = 1.2f;
        var half = DeckHalf + new Vector2(gap, gap); const float cut = 1.75f;
        var corners = new[] { new Vector2(half.X, 0), new Vector2(half.X, half.Y - cut), new Vector2(half.X - cut, half.Y), new Vector2(0, half.Y) };
        foreach (var side in new[] { 1, -1 })
        {
            var places = new List<Transform3D>();
            foreach (var sx in new[] { 1, -1 })
                for (var leg = 0; leg < corners.Length - 1; leg++)
                {
                    var from = corners[leg] * new Vector2(sx, side); var to = corners[leg + 1] * new Vector2(sx, side);
                    var count = Math.Max(1, Mathf.RoundToInt(from.DistanceTo(to) / module));
                    var along = (to - from) / count; var outwards = new Vector2(along.Y, -along.X).Normalized();
                    if (outwards.Dot(from + to) < 0) outwards = -outwards;
                    // Its closed side (+z) faces the audience; the length is fitted to the leg.
                    var facing = new Basis(Vector3.Up, Mathf.Atan2(outwards.X, outwards.Y)) * Basis.FromScale(new Vector3(along.Length() / module, 1, 1));
                    for (var i = 0; i < count; i++)
                    { var at = from + along * (i + .5f); places.Add(new Transform3D(facing, new Vector3(at.X, PitDepth, at.Y))); }
                }
            var line = Many("Barricade_" + SideName(side), Model("barricade"), _setMaterial!, places);
            Register(root, line, default, area: false); Light(line, side);
        }
    }

    private void BuildHeads(Node3D root, List<Transform3D> places)
    {
        if (places.Count == 0) return;
        var random = new RandomNumberGenerator { Seed = 71 };
        var data = places.Select(at => new Color(random.Randf(), random.Randf(), .5f + .5f * Mathf.Clamp(at.Origin.Z / 5f, -1, 1) * (at.Origin.X > 0 ? -1 : 1), at.Origin.Z >= 0 ? 1 : 0)).ToArray();
        Register(root, Many("RigHeads_Base", Model("head-base"), _setMaterial!, places), default, area: false);
        var pivots = places.Select(at => at * new Transform3D(Basis.Identity, new Vector3(0, .33f, 0))).ToArray();
        Register(root, Many("RigHeads", Model("head"), _headMaterial!, pivots, data), default, area: false);
        var light = HouseMaterial("vcard-beam");
        _beams = Many("RigBeams", Model("beam"), light, pivots, data);
        _beams.ExtraCullMargin = 9; // the shader stretches and turns the unit cone
        Register(root, _beams, default, area: false);
    }

    /// <summary>A material of the house that follows the turn, the cheer and the motion switch.</summary>
    private ShaderMaterial HouseMaterial(string shader)
    {
        var made = Own(new ShaderMaterial { Shader = Asset<Shader>("res://Shaders/" + shader + ".gdshader") });
        made.SetShaderParameter("near_tone", _near); made.SetShaderParameter("far_tone", _far);
        made.SetShaderParameter("deck_half", DeckHalf);
        _houseMaterials.Add(made);
        return made;
    }

    // ------------------------------------------------------------------ the audience

    private void BuildAudience(Node3D root, IReadOnlyList<Rect2> taken)
    {
        var random = new RandomNumberGenerator { Seed = 3_1415 };
        var figure = HouseMaterial("vcard-audience"); figure.SetShaderParameter("house", VCardStageStyle.House);
        var halo = HouseMaterial("vcard-halo");
        var glow = Own(new QuadMesh { Size = new Vector2(.62f, .62f) });
        var edge = DeckHalf + new Vector2(1.12f, 1.12f);

        // Blocks: per side the rows at the barricade, the middle and the back; at the two ends the rows behind the far
        // stage and behind the viewer.
        var blocks = new Dictionary<string, List<(Transform3D At, Color Data)>>();
        void Plant(string block, Vector2 at, Vector2 facing)
        {
            at += new Vector2(random.RandfRange(-.10f, .10f), random.RandfRange(-.12f, .12f));
            if (taken.Any(area => area.HasPoint(at))) return;
            var size = random.RandfRange(.92f, 1.10f);
            var basis = new Basis(Vector3.Up, Mathf.Atan2(facing.X, facing.Y) + random.RandfRange(-.28f, .28f)).Scaled(Vector3.One * size);
            var tone = random.Randf() is var luck && luck < .10f ? VCardStageStyle.Silver : luck < .17f ? VCardStageStyle.Support : at.Y > 0 ? _near : _far;
            if (!blocks.TryGetValue(block, out var people)) blocks[block] = people = new();
            people.Add((new Transform3D(basis, new Vector3(at.X, PitDepth, at.Y)), new Color(tone.R, tone.G, tone.B, random.Randf())));
        }

        var depth = edge.Y + EndRows * RowPitch;
        foreach (var sign in new[] { 1, -1 })
            for (var row = 0; row < SideRows; row++)
            {
                var block = (row < NearRows ? "Front" : row < MiddleRows ? "Middle" : "Back") + (sign > 0 ? "_Right" : "_Left");
                for (var z = -depth + (row % 2) * SeatPitch / 2; z <= depth; z += SeatPitch)
                    Plant(block, new Vector2(sign * (edge.X + row * RowPitch), z), new Vector2(-sign, -.35f * z / depth));
            }
        foreach (var sign in new[] { 1, -1 })
            for (var row = 0; row < EndRows; row++)
                for (var x = -edge.X + .3f + (row % 2) * SeatPitch / 2; x < edge.X - .3f; x += SeatPitch)
                    Plant((row < 2 ? "Front" : "Middle") + (sign > 0 ? "_NearEnd" : "_FarEnd"), new Vector2(x, sign * (edge.Y + row * RowPitch)), new Vector2(-.35f * x / edge.X, -sign));

        foreach (var (name, planted) in blocks)
        {
            // Shuffled, so that a lower quality shows every second figure and not every second row.
            var people = planted.OrderBy(_ => random.Randf()).ToArray();
            var front = name.StartsWith("Front", StringComparison.Ordinal);
            var figures = front ? new[] { "fan-a", "fan-b", "fan-c" } : new[] { "fan-far" };
            for (var kind = 0; kind < figures.Length; kind++)
            {
                var part = people.Where((_, i) => i % figures.Length == kind).ToArray();
                if (part.Length == 0) continue;
                var crowd = Many("Audience_" + name + (front ? "_" + (kind + 1) : ""), Model(figures[kind]), figure, part.Select(p => p.At).ToArray(), part.Select(p => p.Data).ToArray());
                crowd.ExtraCullMargin = 1;
                Register(root, crowd, default, area: false);
                _crowd.Add((crowd, front ? 0 : name.StartsWith("Middle", StringComparison.Ordinal) ? 1 : 2));
            }
            var lights = Many("Halos_" + name, glow, halo, people.Select(p => p.At).ToArray(), people.Select(p => p.Data).ToArray());
            lights.ExtraCullMargin = 2; lights.SortingOffset = 1;
            Register(root, lights, default, area: false);
            _halos.Add(lights);
        }
    }

    /// <summary>What the house shows at a quality: fewer figures behind, no haze and no glow at the lowest.</summary>
    private void ApplyHouseQuality()
    {
        if (_beams is not null) _beams.Visible = _quality > 0;
        foreach (var (block, order) in _crowd)
        {
            var share = _quality switch { 0 => order == 0 ? 1f : order == 1 ? .55f : 0f, 1 => order == 2 ? .6f : 1f, _ => 1f };
            block.Visible = share > 0;
            block.Multimesh.VisibleInstanceCount = share >= 1 ? -1 : Mathf.CeilToInt(block.Multimesh.InstanceCount * share);
        }
        foreach (var block in _halos)
        {
            var back = block.Name.ToString().Contains("Back", StringComparison.Ordinal);
            block.Visible = _quality > 1 || _quality == 1 && !back;
        }
    }

    private void HouseParameter(StringName name, float value)
    {
        foreach (var material in _houseMaterials) material.SetShaderParameter(name, value);
    }

    private void ForgetHouse()
    {
        _houseMaterials.Clear(); _crowd.Clear(); _halos.Clear(); _beams = null;
    }
}
