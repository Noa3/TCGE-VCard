// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard stage wearing the World in play: while a World lies face up on the shared World Spot the venue takes its
/// look - the light of the house, the floor's pattern, the ground round the deck, what stands in the dark, the air and the
/// big screens - and a change of World is an event: the lights dip and a wave from the World Spot carries the new look out.
/// </summary>
/// <remarks>
/// <para>
/// <b>Finished assets.</b> Every look is a <see cref="VCardWorldLook"/> resource (<c>Assets/VCardWorlds</c>) naming its
/// base, colours, floor pattern, particle scenes and surroundings scene (<c>Scenes/Match/VCardWorlds</c>); the shaders
/// read the colours (<c>vcard-world.gdshaderinc</c>). This file only loads, places and times them.
/// </para>
/// <para>
/// <b>Readable and the same game.</b> Cards, frames, the seats' colours and the question lights are never tinted; the
/// World takes the pixels, the haze, the beams, the crowd's sticks and the ground. The floor under the cards stays calm.
/// Without a World every strength is 0 and the stage draws what it drew before, to the pixel.
/// </para>
/// <para>
/// <b>Never in the way.</b> A look is loaded on a worker as soon as the viewer holds the World or it is played
/// (<see cref="ResourceLoader.LoadThreadedRequest"/>); the change starts when it is there and decides nothing. Joining,
/// reconnecting and a replay seek show the look at once; reduced motion fades it in plainly with resting particles.
/// Quality 0 shows colours, floor and screens only; 1 half the particles; 2 all of them.
/// </para>
/// </remarks>
public partial class VCardStage3D
{
    private static readonly StringName FromA = "world_from_a", FromB = "world_from_b", FromC = "world_from_c", FromPattern = "world_from_pattern",
        ToA = "world_to_a", ToB = "world_to_b", ToC = "world_to_c", ToPattern = "world_to_pattern", FrontName = "world_front", WaveName = "world_wave",
        ClearName = "world_clear", ClearOnName = "world_clear_on", ScreenName = "world_screen", ScreenOnName = "world_screen_on", RiseName = "rise";

    /// <summary>A look's values as the shaders take them (linear colours, strength in the main colour's alpha).</summary>
    private readonly record struct WorldTone(Vector4 A, Vector4 B, Vector4 C, Vector4 Pattern)
    {
        public static readonly WorldTone None = new(default, default, default, new Vector4(0, 1, 0, 1));
        public static WorldTone Of(VCardWorldLook look)
        {
            static Vector4 Linear(Color colour, float alpha) { var l = colour.SrgbToLinear(); return new(l.R, l.G, l.B, alpha); }
            return new(Linear(look.ResolvedMain, look.ResolvedStrength), Linear(look.ResolvedSecond, 1), Linear(look.ResolvedAccent, 1),
                new Vector4(look.ResolvedPattern, look.ResolvedPatternScale, look.ResolvedPatternFill, look.ResolvedPatternSpeed));
        }
    }

    private sealed class Dressing
    {
        public Node3D? Surroundings;
        public readonly List<GeometryInstance3D> Props = new();
        public readonly List<ShaderMaterial> Materials = new();
        public readonly List<GpuParticles3D> Air = new();
        public readonly List<Node> Roots = new();
        public Vector4[] Clearings = new Vector4[8];
    }

    private readonly Dictionary<string, VCardWorldLook> _looks = new(StringComparer.Ordinal);
    private readonly HashSet<string> _loading = new(StringComparer.Ordinal), _missing = new(StringComparer.Ordinal);
    private readonly List<(Dressing Dressing, double Until)> _leaving = new();
    private ShaderMaterial[] _worldMaterials = [];
    private ShaderMaterial? _groundMaterial;
    private MeshInstance3D? _ground;
    private Node3D? _worldRoot;
    private SubViewport? _screenPort;
    private VCardWorldScreen? _screenFace;
    private VCardWorldEntry? _wanted, _shown;
    private VCardWorldLook? _shownLook;
    private CardView? _wantedCard;
    private WorldTone _from = WorldTone.None, _to = WorldTone.None;
    private Texture2D? _fromFloor, _toFloor;
    private static readonly StringName FloorFromName = "world_floor_from", FloorToName = "world_floor_to";
    private Dressing? _dressing, _outgoing;
    private double _shiftAt = -1, _worldClock;
    private bool _shiftPlain, _shiftSwapped, _worldInstant, _worldSeen;
    private float _screenOn, _clearOn, _clearOff;

    /// <summary>The World whose look the stage wears or changes into (null: none), for checks.</summary>
    public string? WorldLookKey => _shown?.Key;

    /// <summary>How many changes of World the stage has shown, and how many of them as the event, for checks.</summary>
    public int WorldChanges { get; private set; }
    public int WorldEvents { get; private set; }

    /// <summary>Where the change stands now, for checks.</summary>
    public VCardWorldMoment WorldMoment { get; private set; } = VCardWorldShift.Standing;

    /// <summary>True while a change runs or a look is still loading.</summary>
    public bool WorldBusy => _shiftAt >= 0 || _loading.Count > 0 || _leaving.Count > 0 || _pictureRead is not null || _wanted?.Key != _shown?.Key && _wanted is not null && !_missing.Contains(_wanted.Key);

    /// <summary>The World's surroundings standing now, and the particle systems in its air, for checks.</summary>
    public Node3D? WorldSurroundings => _dressing?.Surroundings;
    public IReadOnlyList<GpuParticles3D> WorldAir => _dressing?.Air ?? (IReadOnlyList<GpuParticles3D>)Array.Empty<GpuParticles3D>();

    /// <summary>The looks loaded and kept now, for checks: they never grow past the World in play and the ones in hand.</summary>
    public int WorldLooksKept => _looks.Count;

    /// <summary>What the big screens show: nothing, the World's stored picture, or its name with the element's emblem.</summary>
    public string WorldScreenShows => _screenOn <= 0 || _screenFace is null ? "none" : _screenFace.ShowsPicture ? "picture" : "name";

    /// <summary>The picture the big screens show while a World is in play, for checks.</summary>
    public Texture2D? WorldScreenPicture => _screenPort?.GetTexture();

    /// <summary>The game whose picture folder is read for the World's picture (the match screen's artwork game).</summary>
    public string? PictureGame { get; set; }

    private void UpdateProcess() => SetProcess(Moves || WorldBusy);

    private void ConnectWorlds()
    {
        var root = this;
        _worldMaterials = new[] { _floor, _setMaterial, _topMaterial, _headMaterial, _wallMaterial, _screen }.OfType<ShaderMaterial>().Concat(_houseMaterials).ToList()
            .Append(_groundMaterial = Own(new ShaderMaterial { Shader = Asset<Shader>("res://Shaders/vcard-world-ground.gdshader") })).ToArray();
        _groundMaterial.SetShaderParameter("deck_half", DeckHalf);
        _ground = new MeshInstance3D { Name = "WorldGround", Mesh = Own(new PlaneMesh { Size = new Vector2(90, 70) }), MaterialOverride = _groundMaterial,
            Position = new Vector3(0, PitDepth + .004f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        root.AddChild(_ground);
        _worldRoot = new Node3D { Name = "World" };
        root.AddChild(_worldRoot);
        foreach (var material in _worldMaterials) material.SetShaderParameter(FrontName, new Vector4(VCardStageLayout.WorldX, 0, 1e6f, 1));
    }

    /// <summary>Takes the World in play from a view the screen applied; <paramref name="instant"/> when a player joins, reconnects or seeks.</summary>
    public void ApplyWorld(PlayerView view, bool instant)
    {
        if (_floor is null) return;
        foreach (var world in VCardWorldLooks.WorthLoading(view)) Want(world.Key);
        var playing = VCardWorldLooks.InPlay(view);
        _wantedCard = playing is null ? null : WorldCard(view);
        if (playing?.Key != _wanted?.Key || !_worldSeen)
        {
            _wanted = playing;
            _worldInstant = instant || !_worldSeen;
        }
        _worldSeen = true;
        ForgetUnwanted(view);
        TryBeginChange();
        UpdateProcess();
    }

    private static CardView? WorldCard(PlayerView view)
    {
        var spot = view.Zones.FirstOrDefault(zone => zone.Zone.Kind == ZoneKind.WorldZone && zone.Zone.Owner is null);
        var top = spot?.Cards.LastOrDefault(card => card.Revealed);
        return top is null ? null : view.AllKnownCards.FirstOrDefault(card => card.Id == top.Id);
    }

    private void Want(string key)
    {
        var path = VCardWorldLooks.LookPath(key);
        if (_looks.ContainsKey(key) || _loading.Contains(key) || _missing.Contains(key)) return;
        if (!ResourceLoader.Exists(path) || ResourceLoader.LoadThreadedRequest(path, "", false) != Error.Ok) { _missing.Add(key); GD.PushWarning("The VCard World look cannot be loaded: " + path); return; }
        _loading.Add(key);
    }

    private void PollLooks()
    {
        foreach (var key in _loading.ToArray())
        {
            var path = VCardWorldLooks.LookPath(key);
            var status = ResourceLoader.LoadThreadedGetStatus(path);
            if (status == ResourceLoader.ThreadLoadStatus.InProgress) continue;
            _loading.Remove(key);
            if (status == ResourceLoader.ThreadLoadStatus.Loaded && ResourceLoader.LoadThreadedGet(path) is VCardWorldLook look) _looks[key] = look;
            else { _missing.Add(key); GD.PushWarning("The VCard World look cannot be loaded: " + path); }
        }
    }

    /// <summary>Only the looks of the World in play, the one shown and the Worlds in the viewer's hand are kept.</summary>
    private void ForgetUnwanted(PlayerView view)
    {
        var keep = VCardWorldLooks.WorthLoading(view).Select(world => world.Key).Append(_shown?.Key).Append(_wanted?.Key).OfType<string>().ToHashSet();
        foreach (var key in _looks.Keys.Where(key => !keep.Contains(key)).ToArray()) _looks.Remove(key);
    }

    private void TryBeginChange()
    {
        if (_wanted?.Key == _shown?.Key)
        {
            if (_wanted is not null && _screenFace is not null && _shiftAt < 0) RequestWorldPicture();
            return;
        }
        VCardWorldLook? look = null;
        if (_wanted is not null)
        {
            if (_missing.Contains(_wanted.Key)) return;
            if (!_looks.TryGetValue(_wanted.Key, out look)) { Want(_wanted.Key); return; }
        }
        // A change that is still running ends where it was going; the next one starts from there.
        if (_shiftAt >= 0) EndChange();
        WorldChanges++;
        _from = _shownLook is null ? WorldTone.None : WorldTone.Of(_shownLook);
        _to = look is null ? WorldTone.None : WorldTone.Of(look);
        _fromFloor = _shownLook?.ResolvedFloor; _toFloor = look?.ResolvedFloor;
        _shown = _wanted; _shownLook = look;
        _outgoing = _dressing; _dressing = look is null ? null : Dress(look);
        _clearOff = _clearOn;
        SetTones();
        if (_worldInstant)
        {
            _worldInstant = false;
            if (_outgoing is not null) { Leave(_outgoing, now: true); _outgoing = null; }
            _shiftAt = -1;
            Swap(true);
            ShowMoment(VCardWorldShift.Standing);
            _from = _to; _fromFloor = _toFloor; SetTones();
            return;
        }
        WorldEvents++;
        _shiftAt = _worldClock; _shiftPlain = _reduced; _shiftSwapped = false;
        if (_outgoing is not null) foreach (var air in _outgoing.Air) air.Emitting = false;
    }

    private void TickWorld(double delta)
    {
        _worldClock += delta;
        PollLooks();
        PollWorldPicture();
        if (_wanted?.Key != _shown?.Key) TryBeginChange();
        if (_shiftAt >= 0)
        {
            var moment = VCardWorldShift.At(_worldClock - _shiftAt, _shiftPlain);
            if (moment.Swapped && !_shiftSwapped) Swap(false);
            ShowMoment(moment);
            if (moment.Done) EndChange();
        }
        foreach (var (dressing, until) in _leaving.ToArray())
            if (_worldClock >= until) { Free(dressing); _leaving.RemoveAll(entry => ReferenceEquals(entry.Dressing, dressing)); }
        UpdateProcess();
    }

    private void EndChange()
    {
        if (!_shiftSwapped) Swap(false);
        _shiftAt = -1;
        _from = _to; _fromFloor = _toFloor; SetTones();
        ShowMoment(VCardWorldShift.Standing);
    }

    /// <summary>The middle of a change: the old surroundings have sunk, the screens and the crowd's clearings turn to the new World.</summary>
    private void Swap(bool instant)
    {
        _shiftSwapped = true;
        if (_outgoing is not null) { Leave(_outgoing, now: instant); _outgoing = null; }
        var clearings = _dressing?.Clearings ?? new Vector4[8];
        foreach (var material in _houseMaterials) material.SetShaderParameter(ClearName, clearings);
        if (_dressing is not null) foreach (var air in _dressing.Air) { air.Emitting = true; if (instant || _reduced) air.Preprocess = air.Lifetime; }
        ApplyWorldQuality();
        ShowScreen();
    }

    private void ShowMoment(VCardWorldMoment moment)
    {
        WorldMoment = moment;
        var since = _shiftAt < 0 ? VCardWorldShift.Seconds : _worldClock - _shiftAt;
        Variant front = new Vector4(VCardStageLayout.WorldX, 0, float.IsPositiveInfinity(moment.Front) ? 1e6f : moment.Front, moment.Fade);
        Variant wave = new Vector4(moment.Dip, moment.Edge, 0, 0);
        foreach (var material in _worldMaterials) { material.SetShaderParameter(FrontName, front); material.SetShaderParameter(WaveName, wave); }
        // The crowd steps back in while the old surroundings sink, and aside again where the new ones rise.
        var plain = _shiftPlain || _shiftAt < 0;
        var rise = plain ? (float)Math.Clamp(since / (_shiftAt < 0 ? 1 : VCardWorldShift.PlainSeconds), 0, 1) : (float)Math.Clamp((since - .55) / .9, 0, 1);
        var sink = plain ? 1 - rise : (float)Math.Clamp(1 - since / .45, 0, 1);
        rise = 1 - (1 - rise) * (1 - rise) * (1 - rise);
        _clearOn = _shiftSwapped ? (_dressing is null ? 0 : rise) : _clearOff * sink;
        foreach (var material in _houseMaterials) material.SetShaderParameter(ClearOnName, _clearOn);
        if (_dressing is not null) Raise(_dressing, _shiftSwapped ? rise : 0, moment.Dip);
        if (_outgoing is not null) Raise(_outgoing, sink, moment.Dip);
        var showing = _shown is not null;
        _screenOn = _shiftSwapped ? (showing ? Math.Min(1, (float)(plain ? rise : (since - .45) / .3)) : 0) : _shownLook is null ? Math.Max(0, _screenOn * sink) : _screenOn * sink;
        if (!_shiftSwapped && _outgoing is null && _from.A.W == 0) _screenOn = 0;
        _wallMaterial?.SetShaderParameter(ScreenOnName, Math.Clamp(_screenOn, 0, 1));
        ShowMist(_shiftAt < 0 ? 1 : (float)Math.Clamp(since / (plain ? VCardWorldShift.PlainSeconds : VCardWorldShift.Seconds), 0, 1));
        if (_ground is not null) _ground.Visible = _from.A.W > 0 || _to.A.W > 0;
    }

    /// <summary>Told when the mist of the World in the pit changes: its colour and how much of it there is (0..1).</summary>
    public Action<Color, float>? Mist { get; set; }
    public Color MistColour { get; private set; } = Colors.Black;
    public float MistAmount { get; private set; }

    /// <summary>The mist follows the change of World: from the old look's light to the new one's.</summary>
    private void ShowMist(float share)
    {
        var amount = Mathf.Lerp(_from.A.W, _to.A.W, share);
        var from = _from.A.W > 0 ? _from.A : _to.A; var to = _to.A.W > 0 ? _to.A : _from.A;
        var tone = from.Lerp(to, share);
        // A cream or golden World would fill the pit with bright haze: its mist is taken down to the light of a deep colour.
        var light = .2126f * tone.X + .7152f * tone.Y + .0722f * tone.Z;
        tone *= Math.Min(1, .22f / Math.Max(light, .01f));
        var colour = new Color(tone.X, tone.Y, tone.Z).LinearToSrgb();
        if (Mathf.IsEqualApprox(amount, MistAmount) && colour.IsEqualApprox(MistColour)) return;
        (MistColour, MistAmount) = (colour, amount);
        Mist?.Invoke(colour, amount);
    }

    private void SetTones()
    {
        foreach (var material in _worldMaterials)
        {
            material.SetShaderParameter(FromA, _from.A); material.SetShaderParameter(FromB, _from.B); material.SetShaderParameter(FromC, _from.C);
            material.SetShaderParameter(FromPattern, _from.Pattern);
            material.SetShaderParameter(ToA, _to.A); material.SetShaderParameter(ToB, _to.B); material.SetShaderParameter(ToC, _to.C);
            material.SetShaderParameter(ToPattern, _to.Pattern);
        }
        foreach (var material in new[] { _floor, _groundMaterial }.OfType<ShaderMaterial>())
        {
            material.SetShaderParameter(FloorFromName, _fromFloor ?? _toFloor);
            material.SetShaderParameter(FloorToName, _toFloor ?? _fromFloor);
        }
        if (_ground is not null) _ground.Visible = _from.A.W > 0 || _to.A.W > 0;
        _groundMaterial?.SetShaderParameter("ground", _shownLook?.ResolvedSky ?? VCardStageStyle.House);
    }

    // ------------------------------------------------------------------ surroundings and air

    private Dressing Dress(VCardWorldLook look)
    {
        var dressing = new Dressing();
        var tone = WorldTone.Of(look);
        ShaderMaterial Own(ShaderMaterial source)
        {
            var copy = (ShaderMaterial)source.Duplicate();
            copy.SetShaderParameter(ToA, tone.A); copy.SetShaderParameter(ToB, tone.B); copy.SetShaderParameter(ToC, tone.C);
            copy.SetShaderParameter(ToPattern, tone.Pattern); copy.SetShaderParameter(MotionName, _reduced || _quality == 0 ? 0f : 1f);
            dressing.Materials.Add(copy);
            return copy;
        }
        if (look.ResolvedSurroundings?.Instantiate() is Node3D set)
        {
            set.Name = "Surroundings";
            _worldRoot!.AddChild(set);
            dressing.Surroundings = set; dressing.Roots.Add(set);
            foreach (var piece in set.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>())
            {
                if (piece.MaterialOverride is ShaderMaterial shared) piece.MaterialOverride = Own(shared);
                piece.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                piece.SetInstanceShaderParameter(RiseName, 0f);
                dressing.Props.Add(piece);
            }
            var marks = set.FindChildren("Clear*", "Marker3D", true, false).OfType<Marker3D>().Take(8).ToArray();
            for (var i = 0; i < marks.Length; i++)
                dressing.Clearings[i] = new Vector4(marks[i].GlobalPosition.X, marks[i].GlobalPosition.Z, marks[i].GizmoExtents, 0);
        }
        foreach (var scene in look.ResolvedParticles)
        {
            if (scene.Instantiate() is not Node3D air) continue;
            _worldRoot!.AddChild(air); dressing.Roots.Add(air);
            foreach (var system in air.FindChildren("*", "GPUParticles3D", true, false).OfType<GpuParticles3D>().Prepend(air as GpuParticles3D).OfType<GpuParticles3D>())
            {
                if (system.MaterialOverride is ShaderMaterial shared) system.MaterialOverride = Own(shared);
                system.Emitting = false;
                system.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                dressing.Air.Add(system);
            }
        }
        return dressing;
    }

    private static void Raise(Dressing dressing, float rise, float dip)
    {
        foreach (var piece in dressing.Props) piece.SetInstanceShaderParameter(RiseName, rise);
        Variant wave = new Vector4(dip, 0, 0, 0);
        foreach (var material in dressing.Materials) material.SetShaderParameter(WaveName, wave);
    }

    private void Leave(Dressing dressing, bool now)
    {
        foreach (var air in dressing.Air) air.Emitting = false;
        if (now) { Free(dressing); return; }
        var longest = dressing.Air.Count == 0 ? 0 : dressing.Air.Max(air => air.Lifetime / Math.Max(.01, air.SpeedScale));
        dressing.Surroundings?.SetDeferred(Node3D.PropertyName.Visible, false);
        _leaving.Add((dressing, _worldClock + Math.Min(longest, 6) + .2));
    }

    private static void Free(Dressing dressing)
    {
        foreach (var root in dressing.Roots) if (IsInstanceValid(root)) root.QueueFree();
        dressing.Roots.Clear(); dressing.Surroundings = null;
        // The copies go with their nodes; disposing them here would release them under a node that is still drawn.
        dressing.Materials.Clear(); dressing.Props.Clear(); dressing.Air.Clear();
    }

    /// <summary>Quality 0: no particles and only the surroundings' main pieces; 1 half the particles; 2 everything.</summary>
    private void ApplyWorldQuality()
    {
        var motion = _reduced || _quality == 0 ? 0f : 1f;
        foreach (var dressing in new[] { _dressing, _outgoing }.OfType<Dressing>())
        {
            foreach (var material in dressing.Materials) material.SetShaderParameter(MotionName, motion);
            foreach (var air in dressing.Air)
            {
                air.Visible = _quality > 0;
                air.AmountRatio = _quality > 1 ? 1f : .5f;
                // Reduced motion: the air stands still where it is.
                air.SpeedScale = _reduced ? 0 : 1;
            }
            if (dressing.Surroundings is { } set)
                foreach (var detail in set.FindChildren("Detail*", "Node3D", true, false).OfType<Node3D>()) detail.Visible = _quality > 0;
        }
        _groundMaterial?.SetShaderParameter(MotionName, motion);
    }

    // ------------------------------------------------------------------ the big screens

    private void ShowScreen()
    {
        if (_shown is null) return;
        if (_screenPort is null)
        {
            _screenPort = new SubViewport { Name = "WorldScreen", Size = new Vector2I(256, 336), TransparentBg = false, Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
            _screenFace = Asset<PackedScene>("res://Scenes/Match/VCardWorlds/world-screen.tscn").Instantiate<VCardWorldScreen>();
            _screenPort.AddChild(_screenFace);
            _worldRoot!.AddChild(_screenPort);
            _wallMaterial?.SetShaderParameter(ScreenName, _screenPort.GetTexture());
        }
        _screenFace!.Show(_shown.Name, _shown.Element, _wantedCard is not null && _pictureKey == PictureKeyOf(_wantedCard) ? _picture : null,
            _shownLook?.ResolvedScreenTint ?? Colors.White);
        _screenPort.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        RequestWorldPicture();
    }

    private void ForgetWorlds()
    {
        foreach (var dressing in new[] { _dressing, _outgoing }.OfType<Dressing>().Concat(_leaving.Select(entry => entry.Dressing))) Free(dressing);
        _leaving.Clear(); _dressing = _outgoing = null;
        _looks.Clear(); _loading.Clear(); _missing.Clear();
        _worldMaterials = []; _groundMaterial = null; _ground = null; _worldRoot = null; _screenPort = null; _screenFace = null;
        _wanted = _shown = null; _shownLook = null; _fromFloor = _toFloor = null; _wantedCard = null; _from = _to = WorldTone.None; _shiftAt = -1; _worldSeen = false;
        _screenOn = _clearOn = _clearOff = 0;
        MistAmount = 0; Mist?.Invoke(MistColour, 0);
        ReleaseWorldPicture();
    }
}
