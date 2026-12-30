// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard concert stage: the finished set of a VCard match, placed and lit. Contains no game objects and no rules.
/// </summary>
/// <remarks>
/// <para>
/// <b>What it shows.</b> A live show seen from the lighting rig: a deck of glossy black panels with LED lines, hexagonal
/// pixels and the stage's own emblem on the middle line; per seat a raised <em>live stage</em> under the Active Spot and
/// its Supports, a girder of lamps behind it, a <em>Backstage</em> of four pads with a dressing-room lamp beside each,
/// and a round <em>podium</em> for the Mascot. The shared World lies on an <em>LED screen</em> between the halves. Round
/// the deck the house (<c>VCardStage3D.House</c>): barricades, screens, speakers, the light rig and the audience. The
/// viewer's half is cyan, the opponent's pink.
/// </para>
/// <para>
/// <b>Finished assets.</b> Shapes and surfaces come from <c>Assets/VCardStage</c> (built in Blender by the art build);
/// the code places them (<c>VCardStage3D.Models</c>), and the shaders move and light them.
/// </para>
/// <para>
/// <b>Readability first.</b> Everything under the cards lies flat; what stands up stands outside the deck and leans
/// away from it. The pixels go quiet round every spot (<see cref="UpdateCalm"/>), colour is in thin lines and pools.
/// Spot frames stay on every spot, so a player sees where a VTuber can stand, and carry the question lights.
/// </para>
/// <para>
/// <b>Where things stand.</b> Every place and size under the cards is read from <see cref="VCardStageLayout"/> and the
/// supplied slots; pads of another size are fitted at runtime, so stage and cards cannot drift apart.
/// </para>
/// <para>
/// <b>Cost.</b> The set is built once per stage; frames rebuilt for another card size reuse cached meshes. Motion is
/// shader work: once a frame the stage only tells its materials the beat (<c>VCardStage3D.Beat</c>) and where the pointer
/// is (<c>VCardStage3D.Answers</c>). Reduced motion and the lowest quality stop all of it (<see cref="SetState"/>).
/// </para>
/// </remarks>
public partial class VCardStage3D : Node3D
{
    private readonly List<Resource> _resources = new();
    private readonly Dictionary<ZoneId, Node3D> _frames = new();
    // Frames are rebuilt when the card size changes (full and compact display); their materials and meshes are
    // shared through these caches, so switching back and forth reuses them instead of growing _resources.
    private readonly Dictionary<(ZoneKind Kind, bool Near, string Role), Material> _materials = new();
    private ShaderMaterial? _floor;
    private Node3D? _frameRoot;
    private ImageTexture? _calm;
    private float _frameCardDepth;
    public int Generation { get; private set; }
    public IReadOnlyDictionary<ZoneId, Node3D> Frames => _frames;

    public void Configure(MatchPresentationProfile profile)
    {
        if (_floor is not null) return;
        Generation++;
        // A stage that left the tree disposed what it drew with (_ExitTree); its old children go before new ones.
        foreach (var child in GetChildren()) { RemoveChild(child); child.QueueFree(); }
        _near = new Color(profile.Accent); _far = VCardStageStyle.Live;
        LoadMaterials();

        var deck = Model("deck");
        var outer = deck.GetAabb().Size / 2; var top = HalfOf("deck", "Floor");
        DeckHalf = top == Vector2.Zero ? new Vector2(outer.X, outer.Z) : top;
        _floor = StageMaterial("floor");
        _floor.SetShaderParameter("accent", _near); _floor.SetShaderParameter("secondary", _far);
        _floor.SetShaderParameter("world_gold", VCardStageStyle.World);
        _floor.SetShaderParameter("extent", FloorSize / 2);
        _floor.SetShaderParameter("deck_half", DeckHalf);
        _floor.SetShaderParameter("active_depth", VCardStageLayout.ActiveDepth);
        _floor.SetShaderParameter("backstage_depth", VCardStageLayout.BackstageDepth);
        _floor.SetShaderParameter("backstage_half_width", VCardStageLayout.BackstageHalfWidth);
        _floor.SetShaderParameter("backstage_pitch", VCardStageLayout.BackstagePitch);
        _floor.SetShaderParameter("lamp_offset", VCardStageLayout.LampOffset);
        _floor.SetShaderParameter("outer_lamp_clearance", VCardStageLayout.OuterLampClearance);
        _floor.SetShaderParameter("world_x", VCardStageLayout.WorldX);
        _floor.SetShaderParameter("screen_half", ToGodot(VCardStageLayout.WorldScreen.HalfSize));
        var floor = new MeshInstance3D { Name = "Floor", Mesh = deck, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        for (var i = 0; i < deck.GetSurfaceCount(); i++) floor.SetSurfaceOverrideMaterial(i, Slot(deck, i) == "Floor" ? _floor : _setMaterial);
        AddChild(floor);
        floor.SetInstanceShaderParameter(ToneName, VCardStageStyle.Support);

        BuildSet();

        _frameRoot = new Node3D { Name = "SpotFrames" };
        AddChild(_frameRoot);
        UpdateCalm(Array.Empty<DuelFieldSlot>());
        ApplyTurn(_nearTurn);
        ConnectBeat(); ConnectAnswers(); ConnectWorlds();
        SetNeon(_neon);
        UpdateProcess();
    }

    private static readonly StringName NeonName = "neon";
    private float _neon = 1;

    /// <summary>How far above white the LED lines are drawn, for a glow to take them up; 1 without one.</summary>
    public void SetNeon(float neon)
    {
        _neon = neon;
        foreach (var material in new[] { _floor, _setMaterial, _topMaterial }) material?.SetShaderParameter(NeonName, neon);
    }

    /// <summary>The part of the table the floor's picture covers (<c>sizes.json</c>, <c>floor</c>).</summary>
    private static readonly Vector2 FloorSize = new(34, 22);

    /// <summary>One frame per supplied spot, rebuilt only when the spots or the card size change.</summary>
    public void SetSlots(IReadOnlyList<DuelFieldSlot> slots, float cardDepth)
    {
        if (_frameRoot is null) return;
        if (!Mathf.IsEqualApprox(_frameCardDepth, cardDepth))
        {
            foreach (var frame in _frames.Values) { _frameRoot.RemoveChild(frame); frame.QueueFree(); }
            _frames.Clear();
            _frameCardDepth = cardDepth;
        }
        var wanted = slots.Where(slot => slot.Id.Kind != ZoneKind.AttachedSupport).ToArray();
        foreach (var id in _frames.Keys.Where(id => wanted.All(slot => slot.Id != id)).ToArray())
        { var old = _frames[id]; _frameRoot.RemoveChild(old); old.QueueFree(); _frames.Remove(id); }
        foreach (var slot in wanted)
        {
            if (!_frames.TryGetValue(slot.Id, out var node))
            {
                node = BuildFrame(slot, cardDepth);
                _frameRoot.AddChild(node); _frames.Add(slot.Id, node);
            }
            // On top of the set piece the spot stands on: the live stage, the podium, the screen or the floor.
            // A Backstage spot brings its own low pad.
            node.Position = new Vector3(slot.Position.X, VCardStageLayout.SetHeight(slot.Id.Kind)
                + (slot.Id.Kind == ZoneKind.Backstage ? BackstagePadRise : 0) + FrameLift, slot.Position.Y);
            _frameSizes[slot.Id] = FrameSize(slot, cardDepth);
        }
        foreach (var id in _frameSizes.Keys.Where(id => !_frames.ContainsKey(id)).ToArray()) _frameSizes.Remove(id);
        UpdateCalm(wanted);
        ApplySpotLights();
        ReplaceSigns();
    }

    private (Vector2 At, Vector2 Half)[] _calmAreas = [];

    /// <summary>
    /// Where cards lie the floor's pixels go quiet: a small map of the table, 1 in and around every spot, fading out over
    /// about a card's third. Drawn again only when a spot moves or changes its size.
    /// </summary>
    private void UpdateCalm(IReadOnlyList<DuelFieldSlot> slots)
    {
        const int width = 136, height = 88; const float fade = .75f;
        var areas = slots.Select(slot => (ToGodot(slot.Position), _frameSizes.GetValueOrDefault(slot.Id, new Vector2(1.8f, 2.2f)) / 2)).ToArray();
        if (_floor is null || _calm is not null && areas.SequenceEqual(_calmAreas)) return;
        _calmAreas = areas;
        var data = new byte[width * height];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var at = new Vector2((x + .5f) / width - .5f, (y + .5f) / height - .5f) * FloorSize;
                var nearest = float.MaxValue;
                foreach (var (centre, half) in areas)
                {
                    var off = (at - centre).Abs() - half;
                    nearest = Math.Min(nearest, new Vector2(Math.Max(off.X, 0), Math.Max(off.Y, 0)).Length());
                }
                data[y * width + x] = (byte)(255 * (1 - Mathf.SmoothStep(.1f, fade, nearest)));
            }
        using var picture = Image.CreateFromData(width, height, false, Image.Format.L8, data);
        if (_calm is null) _calm = Own(ImageTexture.CreateFromImage(picture)); else _calm.Update(picture);
        _floor.SetShaderParameter("calm_map", _calm);
    }

    /// <summary>The outer size of a spot's frame on the floor: the card at the spot's scale plus the rim.</summary>
    private static Vector2 FrameSize(DuelFieldSlot slot, float cardDepth)
    {
        var size = new Vector2(1.3f, slot.CardDepth ?? cardDepth) * slot.CardScale;
        // The live card nearly fills its stage: its frame stays inside the stage's own light line.
        return slot.Id.Kind == ZoneKind.ActiveSpot ? size + new Vector2(.12f, .10f) : size + new Vector2(.34f, .34f);
    }

    /// <summary>Half the size the two frame models are made at, and how far a Backstage pad reaches past its frame.</summary>
    private static readonly Vector2 FrameHalf = new(.85f, 1.10f);
    private const float PadMargin = .06f, BackstagePadRise = .04f, FrameLift = .006f;

    /// <summary>
    /// A spot's light frame from the models: a silver rail, the light in it (<c>Glow</c>) and the glass (<c>Plate</c>)
    /// inside. A Backstage spot stands on a pad of its own, a low dressing-room platform.
    /// </summary>
    private Node3D BuildFrame(DuelFieldSlot slot, float cardDepth)
    {
        var kind = slot.Id.Kind; var near = slot.Position.Y >= 0;
        var size = FrameSize(slot, cardDepth);
        // The Mascot's pedestal is rounder.
        var (model, corner) = kind == ZoneKind.MascotSlot ? ("frame-round", .60f) : ("frame", .38f);
        var node = new Node3D { Name = "Frame_" + kind + "_" + (slot.Id.Owner?.Value.ToString() ?? "shared") + "_" + slot.Id.Slot };
        var tone = near ? _near : _far;

        if (kind == ZoneKind.Backstage)
        {
            var half = HalfOf("backstage-pad", "Top");
            var pad = new MeshInstance3D { Name = "Pad", Mesh = Fitted("backstage-pad", half, .36f, size / 2 + new Vector2(PadMargin, PadMargin) - half),
                Position = new Vector3(0, -BackstagePadRise - FrameLift, 0) };
            Dress(pad); pad.SetInstanceShaderParameter(ToneName, tone); pad.SetInstanceShaderParameter(LevelName, .8f);
            node.AddChild(pad);
        }
        var grow = size / 2 - FrameHalf;
        MeshInstance3D Part(string name, string part, Material material, float height)
        {
            var piece = new MeshInstance3D { Name = name, Mesh = Fitted(model + "-" + part, FrameHalf, corner, grow), MaterialOverride = material,
                Position = new Vector3(0, height, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            node.AddChild(piece);
            return piece;
        }
        Part("Plate", "plate", MaterialFor(kind, near, "plate"), .001f);
        Part("Silver", "silver", _setMaterial!, 0);
        Part("Glow", "glow", MaterialFor(kind, near, "glow"), 0);
        return node;
    }

    /// <summary>The light of a frame at rest: Backstage and the live spot in their seat's colour, Mascot mint, World gold.</summary>
    private Color FrameTone(ZoneKind kind, bool near) => kind switch
    {
        ZoneKind.Backstage => near ? _near : _far,
        ZoneKind.ActiveSpot => (near ? _near : _far).Lerp(Colors.White, .35f),
        _ => VCardStageStyle.FrameColor(kind),
    };

    private Material MaterialFor(ZoneKind kind, bool near, string role)
    {
        if (_materials.TryGetValue((kind, near, role), out var cached)) return cached;
        ShaderMaterial Glass(Color tint, float body, float rim, float glow)
        {
            var glass = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/vcard-spot-glass.gdshader") };
            glass.SetShaderParameter("tint", tint); glass.SetShaderParameter("body", body);
            glass.SetShaderParameter("rim", rim); glass.SetShaderParameter("glow", glow);
            return glass;
        }
        var light = FrameTone(kind, near);
        Material made = role switch
        {
            "plate" => Glass(VCardStageStyle.Navy.Lerp(light, .10f), .38f, .14f, 1f),
            // A spot a question can be answered with (VCardStage3D.SpotLights): mint like a lit card, gold once chosen -
            // the rim glows and the glass fills with the light, so the spot reads as clickable from across the table.
            "target" or "chosen" => new StandardMaterial3D { AlbedoColor = SpotLightColor(role), EmissionEnabled = true,
                Emission = SpotLightColor(role), EmissionEnergyMultiplier = 2.4f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            "target-plate" or "chosen-plate" => Glass(SpotLightColor(role), .34f, .40f, 1.25f),
            _ => new StandardMaterial3D { AlbedoColor = light, EmissionEnabled = true, Emission = light,
                EmissionEnergyMultiplier = kind == ZoneKind.ActiveSpot ? .9f : .6f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        };
        _materials[(kind, near, role)] = Own(made);
        return made;
    }

    private static Vector2 ToGodot(System.Numerics.Vector2 value) => new(value.X, value.Y);

    private T Own<T>(T resource) where T : Resource { _resources.Add(resource); return resource; }
    public override void _ExitTree()
    {
        ForgetWorlds();
        foreach (var resource in _resources) resource.Dispose();
        _resources.Clear();
        // The caches hold the disposed resources too; a stage that entered the tree again must build fresh ones.
        _materials.Clear(); _frames.Clear(); _frameSizes.Clear();
        ForgetSet(); ForgetHouse(); ForgetModels(); ForgetBeat(); ForgetAnswers();
        _calm = null; _calmAreas = []; _floor = null; _frameRoot = null;
    }
}
