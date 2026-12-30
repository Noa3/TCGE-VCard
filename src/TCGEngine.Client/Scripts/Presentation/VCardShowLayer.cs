// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The show over the VCard table: a VTuber's entrance (the house goes dark, a spotlight finds the spot, the card comes down
/// into it, shows itself and lands) and the moment of a combat (both Power Levels meet). A press anywhere ends it.
/// </summary>
/// <remarks>
/// <para>
/// The pictures are finished scenes (<c>Scenes/Match/VCardShow</c>); this class only moves them. It holds nothing up: the
/// match behind it is already where the view says, and a view that takes the card away ends its entrance.
/// </para>
/// <para>
/// <b>The press that ends it is used up</b>, together with the second event Godot makes of a finger's touch: a player who
/// taps the show away must not play a card or turn a page with the same tap.
/// </para>
/// </remarks>
public partial class VCardShowLayer : Control
{
    private const string Folder = "res://Scenes/Match/VCardShow/";
    private const float ArriveAt = .22f, HeroAt = .95f, FallAt = 1.70f, LandAt = 1.92f, EntranceEnds = 2.65f;
    private const float MeetAt = .95f, ResultAt = 1.12f, DuelEnds = 2.75f;
    /// <summary>How long the swing lasts: the loudest moment of <c>attack.wav</c> lies there and runs into the blow.</summary>
    public const float SwingSeconds = .35f;

    /// <summary>How long one entrance lasts when nobody ends it.</summary>
    public const float EntranceSeconds = EntranceEnds;

    /// <summary>What the show needs of the table it plays on.</summary>
    /// <param name="Actor">The body of a card on the table, or null when it has gone.</param>
    /// <param name="Place">A point of the table as this layer sees it.</param>
    /// <param name="Landed">The card touches its spot: the stage answers.</param>
    /// <param name="Met">Both cards of a combat meet.</param>
    /// <param name="Swung">Both cards draw back to strike, <see cref="SwingSeconds"/> before they meet.</param>
    /// <param name="Badge">The seat badge of a side (true the viewer's), which takes the point the show brings.</param>
    /// <param name="Stage">The live-stage set, which answers the blow and darkens for the finale; null at any other table.</param>
    /// <param name="PointLanded">The point reaches the winner's badge (true the viewer's).</param>
    public sealed record Table(Camera3D Camera, Node3D World, Func<CardInstanceId, CardActor3D?> Actor, Func<Vector3, Vector2> Place,
        Action<VCardEntrance> Landed, Action<VCardDuel> Met, Action<VCardDuel>? Swung = null,
        Func<bool, VCardSeatBadge?>? Badge = null, Func<VCardStage3D?>? Stage = null, Action<bool>? PointLanded = null);

    private abstract record Act;
    private sealed record Enter(VCardEntrance Who) : Act { public bool Landed; public bool Begun; }
    /// <param name="Last">The combat ends the match: its finale follows the blow.</param>
    /// <param name="MatchPoint">The sides this point brings to match point.</param>
    /// <param name="Still">Reduced motion: one still picture, no blow, no flight.</param>
    private sealed record Fight(VCardDuel Who, VCardFinale? Last, (bool Near, bool Far) MatchPoint, bool Still) : Act
    {
        public bool Swung; public bool Met; public bool Begun; public bool Held; public bool Landed; public bool Burst; public bool Called;
    }
    /// <summary>The end of a match without a combat (a concession, a lost connection), or after one with reduced motion.</summary>
    private sealed record Ending(VCardFinale Who, bool Still) : Act { public bool Begun; }

    private Table _table = null!;
    private readonly Queue<Act> _acts = new();
    private readonly List<Action> _afterwards = new();
    private Act? _now;
    private float _age;
    private int _frames;
    private ulong _swallowUntil;
    private Node3D? _lights;
    private Control? _entrance, _duel;

    /// <summary>True from the view that brings a moment until the last one has ended.</summary>
    public bool Playing => _now is not null || _acts.Count > 0;

    /// <summary>The entrance or combat shown now, and what was shown so far, for checks.</summary>
    public string Showing => _now switch
    {
        Enter enter => "entrance:" + enter.Who.Name, Fight { Last: not null } fight when _age >= FinaleFrom(fight) => "finale", Fight => "duel",
        Ending => "finale", _ => ""
    };
    public int EntrancesShown { get; private set; }
    public int DuelsShown { get; private set; }
    public int Skipped { get; private set; }

    /// <summary>Seconds into the moment shown now, for checks.</summary>
    public float Age => _age;

    /// <summary>Raised once when nothing is left to show.</summary>
    public event Action? Finished;

    public void Connect(Table table) => _table = table;

    public override void _Ready()
    {
        Name = "VCardShow"; MouseFilter = MouseFilterEnum.Ignore; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        SetProcess(false); SetProcessInput(false);
    }

    /// <summary>Queues a VTuber's entrance; its card leaves the table until the show brings it.</summary>
    public void Play(VCardEntrance entrance)
    {
        _table.Actor(entrance.Card)?.SetInFlight(true);
        Queue(new Enter(entrance));
    }

    public void Play(VCardDuel duel) => Play(duel, null, default, false);

    /// <summary>
    /// Queues a combat. The point it gives is held back in the winner's badge until the show brings it there; a last point
    /// (<paramref name="last"/>) gets the finale, <paramref name="still"/> the reduced-motion picture.
    /// </summary>
    public void Play(VCardDuel duel, VCardFinale? last, (bool Near, bool Far) matchPoint, bool still)
    {
        var fight = new Fight(duel, last, matchPoint, still);
        if (!still && duel.Winner != 0) fight.Held = _table.Badge?.Invoke(duel.Winner > 0)?.HoldPoint() == true;
        Queue(fight);
    }

    /// <summary>Queues the end of a match that no combat decided.</summary>
    public void Play(VCardFinale finale, bool still) => Queue(new Ending(finale, still));

    /// <summary>Queues the match-point call alone (reduced motion keeps it as a still band).</summary>
    public void Play((bool Near, bool Far) matchPoint, string near, string far, bool still) => Queue(new Call(matchPoint, near, far, still));

    /// <summary>Runs something once the show is over, or at once when none plays.</summary>
    public void Then(Action action) { if (Playing) _afterwards.Add(action); else action(); }

    private void Queue(Act act)
    {
        _acts.Enqueue(act);
        SetProcess(true); SetProcessInput(true);
    }

    /// <summary>Ends everything where it was going: every card lies on its spot.</summary>
    public void Finish()
    {
        if (!Playing) return;
        if (_now is { } act) End(act);
        while (_acts.TryDequeue(out var next)) End(next);
        _now = null;
        Close();
    }

    public override void _Input(InputEvent @event)
    {
        var pointer = @event is InputEventMouseButton or InputEventScreenTouch;
        if (pointer && Time.GetTicksMsec() < _swallowUntil) { GetViewport().SetInputAsHandled(); return; }
        if (!Playing || Waiting) { if (!Playing && Time.GetTicksMsec() >= _swallowUntil) SetProcessInput(false); return; }
        if (@event is not (InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } or InputEventScreenTouch { Pressed: true }
            or InputEventKey { Pressed: true, Echo: false })) return;
        Skipped++;
        _swallowUntil = Time.GetTicksMsec() + 220;
        GetViewport().SetInputAsHandled();
        Finish();
    }

    /// <summary>Nothing begins behind the curtain that covers a table being built.</summary>
    private static bool Waiting => LoadingCurtain.Current is { Active: true };

    public override void _Process(double delta)
    {
        if (!Playing) { if (Time.GetTicksMsec() >= _swallowUntil) { SetProcess(false); SetProcessInput(false); } return; }
        if (Waiting || !IsVisibleInTree()) return;
        if (_now is null) { _now = _acts.Dequeue(); _age = 0; _frames = 0; }
        // A moment's first frames may take long (a table's first ones do) and must not eat its beginning. After them the
        // time is the real one: a device that draws five pictures a second shows fewer of them, not a longer show.
        _age += Math.Min((float)delta, _frames++ < 3 ? 1 / 30f : .25f) * Rate(_now, _age);
        var going = _now switch { Enter enter => Step(enter), Fight fight => Step(fight), Ending ending => Step(ending), Call call => Step(call), _ => false };
        if (going) return;
        End(_now); _now = null;
        if (_acts.Count == 0) Close();
    }

    private void Close()
    {
        if (_lights is not null) _lights.Visible = false;
        if (_entrance is not null) _entrance.Visible = false;
        if (_duel is not null) _duel.Visible = false;
        ClosePoint();
        var after = _afterwards.ToArray(); _afterwards.Clear();
        foreach (var action in after) action();
        Finished?.Invoke();
    }

    private void End(Act act)
    {
        if (act is Enter enter)
        {
            if (_table.Actor(enter.Who.Card) is { } actor) { actor.SetInFlight(false); actor.SetCombatPose(Transform3D.Identity); }
            if (!enter.Landed) { enter.Landed = true; _table.Landed(enter.Who); }
            if (_entrance is not null) _entrance.Visible = false;
            if (_lights is not null) { _lights.GetNode<Node3D>("Hero").Visible = false; _lights.GetNode<GeometryInstance3D>("Pool").Transparency = 1; }
        }
        else if (act is Fight fight)
        {
            if (!fight.Met) { fight.Met = true; _table.Met(fight.Who); if (!fight.Still) _table.Stage?.Invoke()?.Strike(fight.Who.Winner, fight.Last is not null); }
            Land(fight);
            if (_duel is not null) _duel.Visible = false;
            EndPoint();
        }
        else EndPoint();
    }

    // ------------------------------------------------------------------ an entrance

    private bool Step(Enter act)
    {
        if (_table.Actor(act.Who.Card) is not { } actor) return false;
        var t = _age;
        if (!act.Begun) { act.Begun = true; EntrancesShown++; actor.SetInFlight(false); Dress(act.Who); }
        var camera = _table.Camera.GlobalTransform;
        var rest = actor.GlobalTransform; var spot = actor.LandingCenter;

        // The card shows itself on the way from the camera to its spot: as large as it gets without leaving it.
        var reading = camera.Basis.Orthonormalized();
        var hero = camera.Origin.Lerp(spot, .50f) + reading.Y * .20f;
        var arrive = Ease(Part(t, ArriveAt, HeroAt)); var push = Part(t, HeroAt, FallAt);
        var turn = (1 - Overshoot(Part(t, ArriveAt, HeroAt + .12f))) * -1.25f + .05f * Mathf.Sin((t - HeroAt) * 2.2f) * push;
        // A card's face looks along its own Y and its top along -Z: turned to the camera, upright.
        var facing = new Basis(reading.Y, turn) * new Basis(reading.X, reading.Z, -reading.Y);
        var size = rest.Basis.Scale * (1 + .05f * push);
        var shown = new Transform3D(new Basis(facing.X * size.X, facing.Y * size.Y, facing.Z * size.Z), hero + reading.Y * ((1 - arrive) * 3.4f));
        var fall = Part(t, FallAt, LandAt); fall *= fall;
        var pose = fall <= 0 ? shown : shown.InterpolateWith(rest, fall);
        actor.SetCombatPose(t >= LandAt ? Transform3D.Identity : rest.AffineInverse() * pose);

        if (t >= LandAt && !act.Landed)
        {
            act.Landed = true; _table.Landed(act.Who);
            foreach (var paper in new[] { "Strips", "Stars" }) _lights!.GetNode<GpuParticles3D>(paper).Restart();
        }

        var dark = Part(t, 0, .28f) * (1 - Part(t, LandAt + .08f, EntranceEnds - .1f));
        var beam = Part(t, .10f, .42f) * (1 - Part(t, LandAt, LandAt + .45f));
        Light(actor, spot, reading, hero, t, arrive, fall, beam);
        Paint(act.Who, spot, t, dark, beam);
        return t < EntranceEnds;
    }

    /// <summary>The lights in the room: the burst behind the card and the pool on its spot.</summary>
    private void Light(CardActor3D actor, Vector3 spot, Basis reading, Vector3 hero, float t, float arrive, float fall, float beam)
    {
        var lights = _lights!; var behind = lights.GetNode<Node3D>("Hero");
        lights.GlobalTransform = new Transform3D(Basis.Identity, spot);
        behind.GlobalTransform = new Transform3D(reading, hero - reading.Z * .35f);
        behind.Visible = t < LandAt;
        var burst = arrive * (1 - fall);
        var rays = behind.GetNode<MeshInstance3D>("Rays");
        rays.Transparency = 1 - .62f * burst; rays.Rotation = new Vector3(0, 0, t * .22f); rays.Scale = Vector3.One * (.75f + .25f * arrive);
        behind.GetNode<MeshInstance3D>("Glow").Transparency = 1 - .55f * burst;
        var flash = t < LandAt ? 0 : 1 - Part(t, LandAt, LandAt + .55f);
        lights.GetNode<MeshInstance3D>("Pool").Transparency = 1 - Mathf.Clamp(.45f * beam * (t < LandAt ? 1 : 0) + .9f * flash, 0, 1);
        lights.GetNode<MeshInstance3D>("Pool").Scale = Vector3.One * (1 + .7f * (t < LandAt ? 0 : 1 - flash));
    }

    /// <summary>The house going dark, the spotlight's haze and the band with the name.</summary>
    private void Paint(VCardEntrance who, Vector3 spot, float t, float dark, float beam)
    {
        var picture = _entrance!; var at = _table.Place(spot);
        var reach = Size.Length() * 1.05f;
        var shade = picture.GetNode<TextureRect>("Dark");
        shade.Size = Vector2.One * reach * 2; shade.Position = at - shade.Size / 2; shade.SelfModulate = new Color(1, 1, 1, .90f * dark);
        var cone = picture.GetNode<TextureRect>("Cone"); var height = Math.Max(at.Y + 90, 200);
        cone.Size = new Vector2(Math.Max(520, height * .72f), height + 40); cone.Position = new Vector2(at.X - cone.Size.X / 2, -40);
        // The haze lies over the picture: it makes way for the card it shows.
        cone.SelfModulate = Tone(who) with { A = .55f * beam * (1 - Ease(Part(t, ArriveAt, HeroAt)) + .5f * Part(t, FallAt, LandAt)) };

        var band = picture.GetNode<PanelContainer>("Band");
        var arrive = Ease(Part(t, HeroAt - .30f, HeroAt + .05f)); var leave = Part(t, LandAt + .25f, EntranceEnds);
        var room = Size; var place = band.GetCombinedMinimumSize();
        band.Size = place;
        // Beside the card, towards the middle of the table where nothing has to be read meanwhile.
        var y = who.Near ? at.Y - room.Y * .30f : at.Y + room.Y * .16f;
        var goal = new Vector2(Mathf.Clamp(at.X - place.X - room.X * .10f, 24, room.X - place.X - 24), Mathf.Clamp(y, 24, room.Y - place.Y - 24));
        band.Position = goal + new Vector2((1 - arrive) * -160 - leave * leave * 60, 0);
        band.Modulate = new Color(1, 1, 1, arrive * (1 - leave));
    }

    private void Dress(VCardEntrance who)
    {
        _lights ??= Stage(); _entrance ??= Picture("Entrance.tscn", "Band/Row/Words/Name", "Band/Row/Level/Value");
        _lights.Visible = true; _entrance.Visible = true; _lights.GetNode<Node3D>("Hero").Visible = false;
        var tone = Tone(who);
        foreach (var light in new[] { "Hero/Rays", "Hero/Glow" })
            ((StandardMaterial3D)_lights.GetNode<MeshInstance3D>(light).GetSurfaceOverrideMaterial(0)).AlbedoColor = tone.Lightened(.18f);
        _entrance.GetNode<Label>("Band/Row/Words/Owner").Text = who.Owner;
        _entrance.GetNode<Label>("Band/Row/Words/Name").Text = who.Name;
        _entrance.GetNode<Label>("Band/Row/Level/Value").Text = "PL " + who.Level;
        var band = _entrance.GetNode<PanelContainer>("Band");
        ((StyleBoxFlat)band.GetThemeStylebox("panel")).BorderColor = Side(who.Near);
        ((StyleBoxFlat)_entrance.GetNode<PanelContainer>("Band/Row/Level").GetThemeStylebox("panel")).BgColor = Side(who.Near);
        band.Modulate = Colors.Transparent; band.ResetSize();
    }

    private Node3D Stage()
    {
        var lights = GD.Load<PackedScene>(Folder + "Entrance3D.tscn").Instantiate<Node3D>();
        _table.World.AddChild(lights);
        return lights;
    }

    private Control Picture(string scene, params string[] titles)
    {
        var picture = GD.Load<PackedScene>(Folder + scene).Instantiate<Control>();
        AddChild(picture); picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var title in titles) FrontendStyle.Inscribe(picture.GetNode<Label>(title), 700, 1);
        return picture;
    }

    private static Color Side(bool near) => near ? VCardStageStyle.Backstage : VCardStageStyle.Live;
    private static Color Tone(VCardEntrance who) => VCardStageStyle.ElementColor(who.Element) ?? Side(who.Near);

    // ------------------------------------------------------------------ a combat

    private CardFace? _nearFace, _farFace;

    private bool Step(Fight act)
    {
        // Reduced motion shows the moment after the blow, standing still.
        var t = act.Still ? MeetAt + .9f : _age; var who = act.Who;
        if (!act.Begun) { act.Begun = true; DuelsShown++; Dress(who); DressPoint(act); }
        var picture = _duel!;
        if (!act.Still && t >= MeetAt - SwingSeconds && !act.Swung) { act.Swung = true; if (t < MeetAt) _table.Swung?.Invoke(who); }
        if (!act.Still && t >= MeetAt && !act.Met) { act.Met = true; _table.Met(who); Blow(act); }
        var leave = act.Still ? 0 : act.Last is not null ? Part(t, FinaleFrom(act), FinaleFrom(act) + .30f)
            : act.MatchPoint != default ? Part(t, CallFrom - .08f, CallFrom + .2f) : Part(t, DuelEnds - .28f, DuelEnds);
        picture.Modulate = new Color(1, 1, 1, Part(t, 0, .16f) * (1 - leave));

        // Both sides come in, draw back a little and meet; the higher level pushes the other one away after a short hold.
        var come = Ease(Part(t, .05f, .42f)); var back = Part(t, .58f, MeetAt - .10f); var meet = Part(t, MeetAt - .10f, MeetAt); meet *= meet;
        var after = Overshoot(Part(t, MeetAt + HoldSeconds, MeetAt + HoldSeconds + .34f)); if (t < MeetAt + HoldSeconds) after = 0;
        var away = (1 - come) * Size.X * .60f + 74 * back * (1 - meet);
        // The meeting shakes the picture and the table for a moment, and the eye is pushed towards it.
        var shake = t < MeetAt ? 0 : (act.Last is not null ? 14 : 10) * (1 - Part(t, MeetAt, MeetAt + .38f));
        var middle = new Vector2(Size.X / 2 + shake * Mathf.Sin(t * 95), Size.Y * .40f + shake * Mathf.Cos(t * 81));
        Push(picture, middle, t, act);
        var height = Mathf.Min(Size.Y * .46f, Size.X * .30f);
        Face(_nearFace!, -1, who.Winner * 1); Face(_farFace!, 1, who.Winner * -1);
        var below = middle.Y + height * .5f + 14;
        Plate("Near", -1, who.Winner); Plate("Far", 1, -who.Winner);

        var rays = picture.GetNode<TextureRect>("Rays"); var burst = Part(t, MeetAt - .02f, MeetAt + .06f) * (1 - .55f * Part(t, MeetAt + .1f, DuelEnds));
        rays.PivotOffset = rays.Size / 2; rays.Rotation = t * .18f; rays.Scale = Vector2.One * (Size.Y / 760) * (.8f + .5f * Part(t, MeetAt, DuelEnds));
        rays.Position = middle - rays.Size / 2;
        rays.SelfModulate = (who.Winner == 0 ? new Color("ffd36b") : Side(who.Winner > 0)) with { A = .85f * burst };

        var result = picture.GetNode<PanelContainer>("Result"); result.Size = result.GetCombinedMinimumSize();
        var told = Ease(Part(t, ResultAt, ResultAt + .22f));
        result.Position = new Vector2((Size.X - result.Size.X) / 2, Math.Min(below + picture.GetNode<Control>("Near").Size.Y * 1.08f + 14, Size.Y - result.Size.Y - 20) + (1 - told) * 26);
        result.Modulate = new Color(1, 1, 1, told);
        PaintPoint(act, t);
        Finale(act, t);
        return _age < Ends(act);

        void Face(CardFace face, int side, int won)
        {
            var scale = height / CardFace.FaceSize.Y * (won > 0 ? 1 + .12f * after : won < 0 ? 1 - .12f * after : 1);
            var width = height / CardFace.FaceSize.Y * CardFace.FaceSize.X;
            // Edge to edge when they meet; the beaten card is thrown back and tilts.
            var at = middle + new Vector2(side * (width * .52f + away + (won < 0 ? width * .80f * after : won > 0 ? -width * .10f * after : 0)), won < 0 ? height * .10f * after : 0);
            face.Scale = Vector2.One * scale; face.PivotOffset = CardFace.FaceSize / 2; face.Position = at - CardFace.FaceSize / 2;
            face.Rotation = side * (.05f + .10f * back * (1 - meet) + (won < 0 ? .30f * after : -.05f * after));
            face.Modulate = won < 0 ? Colors.White.Lerp(new Color(.30f, .33f, .42f), Mathf.Clamp(after, 0, 1)) : Colors.White;
        }

        void Plate(string name, int side, int won)
        {
            var plate = picture.GetNode<PanelContainer>(name); plate.Size = plate.GetCombinedMinimumSize();
            var edge = middle.X + side * (10 + away);
            plate.Position = new Vector2(side < 0 ? edge - plate.Size.X : edge, below);
            plate.PivotOffset = new Vector2(side < 0 ? plate.Size.X : 0, plate.Size.Y / 2);
            plate.Scale = Vector2.One * Math.Min(1, (Size.X / 2 - 30) / plate.Size.X) * (won > 0 ? 1 + .08f * after : won < 0 ? 1 - .10f * after : 1);
            plate.Modulate = won < 0 ? Colors.White.Lerp(new Color(.45f, .48f, .55f, .85f), Mathf.Clamp(after, 0, 1)) : Colors.White;
        }
    }

    private void Dress(VCardDuel who)
    {
        if (_duel is null)
        {
            _duel = Picture("Duel.tscn", "Near/Row/Words/Name", "Near/Row/Value", "Far/Row/Words/Name", "Far/Row/Value", "Result/Words");
            foreach (var far in new[] { true, false })
            {
                var face = new CardFace { Name = far ? "FarFace" : "NearFace", MouseFilter = MouseFilterEnum.Ignore, Detailed = true };
                _duel.AddChild(face); _duel.MoveChild(face, _duel.GetNode("Near").GetIndex());
                if (far) _farFace = face; else _nearFace = face;
            }
        }
        _duel.Visible = true;
        _nearFace!.SetCard(who.Near); _farFace!.SetCard(who.Far);
        Fill(_duel.GetNode<Control>("Near"), who.NearOwner, who.Near.Name, who.NearLevel);
        Fill(_duel.GetNode<Control>("Far"), who.FarOwner, who.Far.Name, who.FarLevel);
        // Every key is written out: an edition's export keeps only the texts whose whole key stands in the code.
        var words = (Math.Sign(who.Winner), who.ByBackstage) switch
        {
            (> 0, false) => "match.vcard.duel.won", (> 0, true) => "match.vcard.duel.won_backstage",
            (< 0, false) => "match.vcard.duel.lost", (< 0, true) => "match.vcard.duel.lost_backstage",
            _ => "match.vcard.duel.tie"
        };
        _duel.GetNode<Label>("Result/Words").Text = who.Winner < 0 ? UiLocalization.Text(words, who.FarOwner) : UiLocalization.Text(words);
    }

    private static void Fill(Control plate, string owner, string name, int level)
    {
        plate.GetNode<Label>("Row/Words/Owner").Text = owner; plate.GetNode<Label>("Row/Words/Name").Text = name;
        plate.GetNode<Label>("Row/Value").Text = level.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    // ------------------------------------------------------------------ time

    private static float Part(float t, float from, float to) => Mathf.Clamp((t - from) / (to - from), 0, 1);
    private static float Ease(float part) => 1 - Mathf.Pow(1 - part, 3);

    /// <summary>Goes a little past its goal and comes back.</summary>
    private static float Overshoot(float part) { var left = part - 1; return 1 + 2.4f * left * left * left + 1.4f * left * left; }

    public override void _ExitTree() { _acts.Clear(); _afterwards.Clear(); _now = null; }
}
