// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>The light one coin throws on the stage's floor: where, how bright (0..1), how wide in table units, in which colour.</summary>
public readonly record struct CoinFloorLight(Vector2 At, float Light, float Radius, Color Tone);

/// <summary>What touched the floor: a coin for the first time, its second hop, a coin that is a Crit, or a throw of nothing but Crits.</summary>
public enum CoinTouch { Landing, Bounce, Crit, AllCrit }

/// <summary>
/// The VCard table's coin throw: a real coin of the edition (<c>Assets/VCardCoin</c>) thrown over the stage, followed by a spot
/// and a light ring, landing with a small bounce, answered by the stage and a word.
/// </summary>
/// <remarks>
/// <para>
/// <b>Only shows.</b> The result is the outcome's; the coin turns to land on the side it names (see <see cref="VCardCoinPlan"/>), and
/// nothing is decided, delayed or sent here. The stage steps this view with its own clock; a click or key makes the stage jump
/// to the end, and reduced motion lays the coins still on their places.
/// </para>
/// <para>
/// <b>Where.</b> The first coin lands on the stage's emblem on the middle line, further coins follow towards the middle in rows
/// of five. A place that would leave the play area or touch the hand, a seat or a panel is not used: the throw then lands in the
/// middle of the table. The places are markers in <c>coin-throw.tscn</c>.
/// </para>
/// <para>
/// <b>In time with the music.</b> When the music gives a beat, the first touch of the table is moved onto the next beat if that
/// asks for at most .3 s of waiting (or onto the last one if it was at most .12 s ago); more coins follow on the half beats.
/// </para>
/// <para>
/// <b>The stage answers.</b> A Crit makes the stage flash and the audience cheer (<see cref="Cheer"/>) and plays the hit sound; a
/// miss lands quietly. The crowd's voice is not used: a flip is not a big event. The floor's hexagons light up under the coins
/// (<see cref="FloorLight"/>) and rings run out from where they touch (<see cref="FloorRing"/>), in gold for a Crit.
/// </para>
/// <para>
/// <b>Nothing shows early.</b> Until a coin has touched the table its light, on the floor and in its ring, is the same for both sides.
/// </para>
/// </remarks>
public sealed class VCardCoinThrow : ICoinThrowView
{
    public const string ScenePath = "res://Assets/VCardCoin/coin-throw.tscn";
    private const int PerRow = 5;
    private const float Pitch = 1.75f;
    /// <summary>The most coins that get a word of their own under them; more are told by the count alone.</summary>
    private const int WordsUpTo = 3;

    private sealed class Piece(VCardCoinPlan plan, Node3D root)
    {
        public VCardCoinPlan Plan { get; } = plan;
        public Node3D Root { get; } = root;
        public Node3D Body => Root.GetNode<Node3D>("Body");
        public MeshInstance3D Ring => Root.GetNode<MeshInstance3D>("Ring");
        public GpuParticles3D Trail => Root.GetNode<GpuParticles3D>("Trail");
        public GpuParticles3D Burst => Root.GetNode<GpuParticles3D>("Burst");
        public bool Touched { get; set; }
        public bool Tossed { get; set; }
        public bool Hopped { get; set; }
        public Rect2 Rect { get; set; }
    }

    private readonly Node3D _scene;
    private readonly SpotLight3D _spot;
    private readonly Node3D _template, _coins;
    private readonly Marker3D _launchNear, _launchFar, _anchor, _center;
    private readonly Vector3 _bodyScale;
    private readonly float _spotEnergy, _spotAngle;
    private readonly Camera3D _camera;
    private readonly Func<Vector3, Vector2> _project;
    private readonly Func<IReadOnlyList<Rect2>, bool> _isFree;
    private readonly List<Piece> _pieces = new();
    private RandomOutcomeView? _outcome;
    private double _last;
    private bool _hitSounded;
    /// <summary>The flip is for a Crit (the outcome says so); any other flip is heads and tails, shown calmly.</summary>
    private bool _crit;
    private bool _nearSide;
    private bool _floorLit;
    private Color _tint;
    private readonly List<CoinFloorLight> _lights = new();
    /// <summary>Whether the coins stand in a column (several coins on the emblem's side): their words then stand beside them, not under.</summary>
    private bool _column;
    private StyleBoxFlat? _critPlate, _missPlate;

    /// <summary>The music's beat, or null; asked once when a throw begins.</summary>
    public Func<StageBeat>? BeatSource { get; set; }

    /// <summary>Plays a table sound (the first touch, a Crit); set by the match screen.</summary>
    public Action<MatchSoundKind>? Sound { get; set; }

    /// <summary>The stage lights up for a Crit and the seat's side of the audience cheers (true: the viewer's seat).</summary>
    public Action<bool>? Cheer { get; set; }

    /// <summary>Lights the floor under the coins, every frame of a throw and once with none at its end; false when the floor stands still.</summary>
    public Func<IReadOnlyList<CoinFloorLight>, bool>? FloorLight { get; set; }

    /// <summary>A coin touched the floor there (true: the viewer's seat threw it).</summary>
    public Action<CoinTouch, Vector2, bool>? FloorRing { get; set; }

    /// <summary>Whether a player is the one whose side of the table this screen shows nearest.</summary>
    public Func<PlayerId, bool>? IsNear { get; set; }

    /// <summary>Coins on the table now, for checks.</summary>
    public int Showing => _pieces.Count;

    /// <summary>The first touch of every coin of the throw in seconds, for checks.</summary>
    public IReadOnlyList<double> Contacts => _pieces.Select(piece => piece.Plan.Contact).ToArray();

    /// <summary>The plans of the coins on the table, for checks.</summary>
    internal IReadOnlyList<VCardCoinPlan> Plans => _pieces.Select(piece => piece.Plan).ToArray();

    /// <summary>The follow spot, for checks.</summary>
    internal SpotLight3D Spot => _spot;

    /// <summary>The coin nodes in throw order, for checks.</summary>
    internal IReadOnlyList<Node3D> CoinNodes => _pieces.Select(piece => piece.Root).ToArray();

    /// <summary>How many Crit coins have touched the table so far in this throw, for checks.</summary>
    public int CritTouches { get; private set; }

    /// <summary>How many times the throw asked for the beat to be met and by how much, for checks.</summary>
    public double LastBeatShift { get; private set; }

    public VCardCoinThrow(Node3D parent, Camera3D camera, Func<Vector3, Vector2> project, Func<IReadOnlyList<Rect2>, bool> isFree)
    {
        _camera = camera; _project = project; _isFree = isFree;
        _scene = GD.Load<PackedScene>(ScenePath).Instantiate<Node3D>();
        _scene.Name = "CoinThrow"; _scene.Visible = false;
        parent.AddChild(_scene);
        _spot = _scene.GetNode<SpotLight3D>("Spot");
        _template = _scene.GetNode<Node3D>("Coin");
        _coins = _scene.GetNode<Node3D>("Coins");
        _launchNear = _scene.GetNode<Marker3D>("LaunchNear"); _launchFar = _scene.GetNode<Marker3D>("LaunchFar");
        _anchor = _scene.GetNode<Marker3D>("Anchor"); _center = _scene.GetNode<Marker3D>("Center");
        _bodyScale = _template.GetNode<Node3D>("Body").Scale;
        _spotEnergy = _spot.LightEnergy; _spotAngle = _spot.SpotAngle;
        _spot.Visible = false;
    }

    /// <summary>Whether this view still hangs in the given world (a screen that was rebuilt needs a new one).</summary>
    public bool IsAttachedTo(Node world) => GodotObject.IsInstanceValid(_scene) && _scene.GetParent() == world;

    public bool Handles(RandomOutcomeView outcome) => outcome.Kind == RandomOutcomeKind.Coin && outcome.Results.Count > 0;

    // ------------------------------------------------------------------ timing

    public OutcomeLayout Layout(RandomOutcomeView outcome) => ToLayout(outcome, PlanThrow(outcome, 1, 0, new Vector3(), _ => new Vector3()));

    private static List<VCardCoinPlan> PlanThrow(RandomOutcomeView outcome, double stretch, double beatStep, Vector3 start, Func<int, Vector3> rest)
    {
        var count = outcome.Results.Count;
        var stagger = VCardCoinPlan.Stagger(count, beatStep);
        var plans = new List<VCardCoinPlan>(count);
        for (var i = 0; i < count; i++)
        {
            var place = rest(i);
            plans.Add(VCardCoinPlan.For(outcome.Sequence, i, count, outcome.Results[i], stagger, stretch, (start.X, start.Y, start.Z), (place.X, place.Y, place.Z)));
        }
        return plans;
    }

    private static OutcomeLayout ToLayout(RandomOutcomeView outcome, IReadOnlyList<VCardCoinPlan> plans)
    {
        var pieces = plans.Select(plan => new OutcomePiece(plan.Index, plan.Result, plan.Index / PerRow, plan.Index % PerRow, 0, 0, 0, 0,
            plan.Delay, plan.Landed - plan.Delay, 0, 0, 0, 0, Array.Empty<int>())).ToArray();
        // The coin stays a short while: the result is read at once and the next throw may wait.
        return new OutcomeLayout(outcome.Sequence, pieces, (plans.Count + PerRow - 1) / PerRow, Math.Min(PerRow, plans.Count)) { Hold = 1.4, QueuedHold = .5 };
    }

    public OutcomeLayout Begin(RandomOutcomeView outcome, OutcomeLayout layout)
    {
        End();
        _outcome = outcome; _crit = outcome.Crit == true; _last = -1; _hitSounded = false; CritTouches = 0; LastBeatShift = 0;
        _nearSide = IsNear?.Invoke(outcome.Who) ?? true;
        var launch = (_nearSide ? _launchNear : _launchFar).GlobalPosition;
        var (stretch, step) = MeetBeat(outcome);
        var places = ChoosePlaces(outcome.Results.Count);
        var plans = PlanThrow(outcome, stretch, step, launch, i => places[i]);
        _scene.Visible = true; _spot.Visible = !ClientPreferences.SteadyLights;
        var tint = _tint = _nearSide ? new Color(.2f, .9f, 1f) : new Color(1f, .35f, .75f);
        _spot.LightColor = tint.Lerp(Colors.White, .85f);
        foreach (var plan in plans)
        {
            var root = (Node3D)_template.Duplicate();
            root.Name = "Coin" + plan.Index; root.Visible = false;
            _coins.AddChild(root);
            var ring = root.GetNode<MeshInstance3D>("Ring");
            if (ring.GetSurfaceOverrideMaterial(0) is { } material) { var own = (StandardMaterial3D)material.Duplicate(); own.AlbedoColor = tint with { A = 0 }; ring.SetSurfaceOverrideMaterial(0, own); }
            var piece = new Piece(plan, root);
            piece.Rect = RestRect(new Vector3(plan.RestX, plan.RestY, plan.RestZ));
            _pieces.Add(piece);
        }
        return ToLayout(outcome, plans);
    }

    /// <summary>
    /// How much the flight must stretch to put the first touch on a beat (waiting at most .3 s, or hurrying at most .12 s), and
    /// the gap between coins in seconds (a whole number of half beats); (1, 0) without a beat.
    /// </summary>
    private (double Stretch, double Step) MeetBeat(RandomOutcomeView outcome)
    {
        var beat = BeatSource?.Invoke() ?? default;
        if (beat.Tempo is < 60 or > 220) return (1, 0);
        var seconds = 60.0 / beat.Tempo;
        var plain = PlanThrow(outcome, 1, 0, new Vector3(), _ => new Vector3())[0];
        var contact = VCardCoinPlan.WindUp + plain.Flight;
        var at = beat.Position + contact / seconds;
        var late = (Math.Ceiling(at) - at) * seconds;       // seconds until the next beat
        var early = (at - Math.Floor(at)) * seconds;        // seconds since the last
        var shift = late <= .3 ? late : early <= .12 ? -early : 0;
        LastBeatShift = shift;
        var half = seconds / 2;
        return ((plain.Flight + shift) / plain.Flight, Math.Max(1, Math.Round(.3 / half)) * half);
    }

    // ------------------------------------------------------------------ where the coins lie

    private Vector3[] ChoosePlaces(int count)
    {
        Vector3[]? chosen = null;
        foreach (var (anchor, column) in new[] { (_anchor.GlobalPosition, true), (_center.GlobalPosition, false) })
        {
            // A column only where the anchor stands off the middle line; one coin needs no column.
            var asColumn = column && Math.Abs(anchor.X) > .5f && count > 1;
            _column = asColumn;
            chosen = Places(count, anchor, column && Math.Abs(anchor.X) > .5f);
            var rects = chosen.Select(place => Grow(RestRect(place), count)).ToArray();
            if (_isFree(rects)) return chosen;
        }
        return chosen!;
    }

    /// <summary>A coin's rectangle with room for its word (beside it in a column, else under it) and for the count under all of them.</summary>
    private Rect2 Grow(Rect2 rect, int count) =>
        rect.GrowIndividual(_column && count <= WordsUpTo ? 130 : 10, 6, 10, count > 1 ? 46 : count <= WordsUpTo ? 46 : 8);

    /// <summary>
    /// Where the coins lie: on the anchor and, for more, in a column along the middle line's emblem (rows of five, the next column
    /// a pitch nearer the middle); without an anchor in a row across the middle.
    /// </summary>
    private static Vector3[] Places(int count, Vector3 anchor, bool column)
    {
        var places = new Vector3[count];
        for (var i = 0; i < count; i++)
        {
            if (column)
            {
                var c = i / PerRow; var r = i % PerRow;
                var inColumn = Math.Min(PerRow, count - c * PerRow);
                places[i] = new Vector3(anchor.X - Math.Sign(anchor.X) * c * Pitch, anchor.Y, anchor.Z + (r - (inColumn - 1) / 2f) * Pitch);
                continue;
            }
            var row = i / PerRow; var inRow = Math.Min(PerRow, count - row * PerRow);
            places[i] = new Vector3(anchor.X + (i % PerRow - (inRow - 1) / 2f) * Pitch, anchor.Y,
                anchor.Z + ((row + 1) / 2) * (row % 2 == 1 ? -1 : 1) * Pitch * .95f);
        }
        return places;
    }

    private Rect2 RestRect(Vector3 place)
    {
        var centre = _project(place);
        var side = Math.Abs(_project(place + new Vector3(VCardCoinPlan.CoinRadius, 0, 0)).X - centre.X);
        var deep = Math.Abs(_project(place + new Vector3(0, 0, VCardCoinPlan.CoinRadius)).Y - centre.Y);
        deep = Math.Max(deep, side * .55f);
        return new Rect2(centre.X - side, centre.Y - deep, side * 2, deep * 2);
    }

    public IReadOnlyList<Rect2> Landing(OutcomeLayout layout) => _pieces.Select(piece => piece.Rect).ToArray();

    // ------------------------------------------------------------------ posing

    public void Update(OutcomeLayout layout, double time, float opacity, bool reducedMotion)
    {
        if (_pieces.Count == 0 || _outcome is null) return;
        var visible = opacity > 0;
        _scene.Visible = visible;
        var fade = reducedMotion ? 1f : Math.Clamp(opacity * 1.6f, 0, 1);
        var centre = new Vector3(); var maxTension = 0f; var shown = 0;
        var poses = new List<(Piece Piece, CoinPose Pose)>();
        foreach (var piece in _pieces)
        {
            var pose = reducedMotion ? piece.Plan.Still() : piece.Plan.At(time);
            poses.Add((piece, pose));
            if (!pose.Visible) continue;
            centre += new Vector3(pose.X, pose.Y * .5f, pose.Z); shown++; maxTension = Math.Max(maxTension, pose.Tension);
        }
        if (shown > 0) centre /= shown;
        LightFloor(poses, fade, time, reducedMotion);
        var spread = 0f;
        foreach (var (piece, pose) in poses)
        {
            Apply(piece, pose, fade, reducedMotion);
            if (pose.Visible) spread = Math.Max(spread, new Vector2(pose.X - centre.X, pose.Z - centre.Z).Length());
            Events(piece, pose, time, reducedMotion);
        }
        if (shown > 0) AimSpot(centre, spread, maxTension, time, fade, reducedMotion, poses.All(item => time >= item.Piece.Plan.Landed));
        if (poses.All(item => reducedMotion || time >= item.Piece.Plan.Landed) && !_hitSounded)
        {
            _hitSounded = true;
            if (_crit)
            {
                Sound?.Invoke(Crits > 0 ? MatchSoundKind.CoinCrit : MatchSoundKind.CoinMiss);
                // Every coin a Crit: the stage answers once more, at the count.
                if (_outcome.Results.Count > 1 && Crits == _outcome.Results.Count)
                {
                    Cheer?.Invoke(_nearSide);
                    FloorRing?.Invoke(CoinTouch.AllCrit, new Vector2(centre.X, centre.Z), _nearSide);
                }
            }
        }
        _last = time;
    }

    /// <summary>How strongly a coin lights the table: the same for both sides until it has touched it.</summary>
    internal static float LightOf(CoinPose pose, bool touched, bool heads) => pose.Glow * (!touched ? .8f : heads ? 1f : .6f);

    /// <summary>The seat's colour, and gold once a Crit has touched the table.</summary>
    private Color ToneOf(Piece piece, bool touched) => touched && _crit && piece.Plan.Result == 1 ? VCardStageStyle.World : _tint;

    private void LightFloor(List<(Piece Piece, CoinPose Pose)> poses, float fade, double time, bool reduced)
    {
        _lights.Clear();
        foreach (var (piece, pose) in poses)
        {
            if (!pose.Visible || fade <= 0) continue;
            var high = Math.Max(0, pose.Y - piece.Plan.RestY);
            var touched = reduced || time >= piece.Plan.Contact;
            var light = LightOf(pose, touched, piece.Plan.Result == 1) * fade / (1 + .22f * high);
            _lights.Add(new(new Vector2(pose.X, pose.Z), light, 1.5f + .30f * high, ToneOf(piece, touched)));
        }
        _floorLit = FloorLight?.Invoke(_lights) == true;
    }

    private void Apply(Piece piece, CoinPose pose, float fade, bool reduced)
    {
        var show = pose.Visible && fade > 0;
        piece.Root.Visible = show;
        if (!show) return;
        piece.Root.GlobalPosition = new Vector3(pose.X, pose.Y, pose.Z);
        var axis = new Vector3(MathF.Cos(pose.Phi), 0, MathF.Sin(pose.Phi));
        var across = new Vector3(-MathF.Sin(pose.Phi), 0, MathF.Cos(pose.Phi));
        var turn = new Basis(Vector3.Up, pose.Yaw) * new Basis(across, pose.Tilt) * new Basis(axis, pose.Flip);
        piece.Body.Basis = turn.Scaled(_bodyScale * (reduced ? 1 : fade * fade * (3 - 2 * fade)));
        // The ring lies on the table under the coin and closes in as the coin comes down.
        var ring = piece.Ring;
        ring.GlobalPosition = new Vector3(pose.X, piece.Plan.RestY - .04f, pose.Z);
        // Where the floor's own hexagons answer, the ring only holds them together.
        var strength = LightOf(pose, reduced || piece.Touched, piece.Plan.Result == 1) * fade * (_floorLit ? .45f : 1f);
        var size = 1.15f - .3f * pose.Tension + .08f * Math.Clamp((pose.Y - piece.Plan.RestY) / 3f, 0, 1);
        ring.Scale = new Vector3(size, 1, size);
        if (ring.GetSurfaceOverrideMaterial(0) is StandardMaterial3D material) material.AlbedoColor = ToneOf(piece, reduced || piece.Touched) with { A = Math.Clamp(strength, 0, 1) };
        piece.Trail.Emitting = !reduced && pose.Phase == CoinPhase.Flight;
    }

    private void Events(Piece piece, CoinPose pose, double time, bool reduced)
    {
        // Each moment happens once, whenever the clock passes it. A skipped throw jumps over the toss: the coin already lies.
        if (!reduced && !piece.Tossed && time >= piece.Plan.Delay + VCardCoinPlan.WindUp)
        {
            piece.Tossed = true;
            if (time < piece.Plan.Contact) Sound?.Invoke(MatchSoundKind.CoinToss);
        }
        // The sound of the landing holds both bounces and the rattle, at FirstBounce and SecondBounce after the touch.
        if (!piece.Touched && (reduced || time >= piece.Plan.Contact)) Touch(piece, reduced);
        if (piece.Hopped || !reduced && time < piece.Plan.Contact + VCardCoinPlan.FirstBounce) return;
        piece.Hopped = true;
        // Only a hop that is seen sends a ring: not one of a skipped throw, nor of a coin that lay still when motion was switched
        // on. More coins than words would only pile rings on rings.
        if (!reduced && time < piece.Plan.Landed + .1 && _pieces.Count <= WordsUpTo) FloorRing?.Invoke(CoinTouch.Bounce, new Vector2(pose.X, pose.Z), _nearSide);
    }

    private void Touch(Piece piece, bool reduced)
    {
        piece.Touched = true;
        Sound?.Invoke(MatchSoundKind.CoinLand);
        FloorRing?.Invoke(_crit && piece.Plan.Result == 1 ? CoinTouch.Crit : CoinTouch.Landing, new Vector2(piece.Plan.RestX, piece.Plan.RestZ), _nearSide);
        if (piece.Plan.Result != 1 || !_crit) return;
        CritTouches++;
        Cheer?.Invoke(_nearSide);
        if (reduced) return;
        var burst = piece.Burst;
        burst.GlobalPosition = new Vector3(piece.Plan.RestX, piece.Plan.RestY + .1f, piece.Plan.RestZ);
        burst.Restart();
    }

    private void AimSpot(Vector3 centre, float spread, float tension, double time, float fade, bool reduced, bool landed)
    {
        _spot.GlobalPosition = centre + new Vector3(0, 7.2f, .7f);
        _spot.LookAt(centre, Vector3.Forward);
        var wide = Mathf.RadToDeg(MathF.Atan((spread + 1.5f) / 7.4f));
        var angle = Math.Max(_spotAngle * .75f, wide) * (1 - .3f * tension);
        _spot.SpotAngle = Math.Clamp(angle, 10, 55);
        var rise = reduced ? 1f : (float)Math.Clamp(time / .25, 0, 1);
        var crit = _outcome?.Results.Any(result => result == 1) == true;
        var lift = landed ? (crit ? 1.0f : .7f) : 1 + .5f * tension;
        _spot.LightEnergy = _spotEnergy * rise * fade * lift;
    }

    public void End()
    {
        foreach (var piece in _pieces) { piece.Root.Visible = false; piece.Root.GetParent()?.RemoveChild(piece.Root); piece.Root.QueueFree(); }
        _pieces.Clear(); _outcome = null; _floorLit = false;
        FloorLight?.Invoke([]);
        if (GodotObject.IsInstanceValid(_scene)) _scene.Visible = false;
        if (GodotObject.IsInstanceValid(_spot)) { _spot.Visible = false; }
    }

    // ------------------------------------------------------------------ words

    private int Crits => _outcome?.Results.Count(result => result == 1) ?? 0;

    private StyleBoxFlat Plate(bool crit)
    {
        if (crit) return _critPlate ??= MakePlate(MatchStyle.Gold, .92f);
        return _missPlate ??= MakePlate(new Color("7f8aa3"), .85f);
    }

    private static StyleBoxFlat MakePlate(Color border, float alpha)
    {
        var plate = new StyleBoxFlat { BgColor = new Color(.012f, .06f, .11f, alpha), BorderColor = border };
        plate.SetBorderWidthAll(2); plate.SetCornerRadiusAll(11);
        return plate;
    }

    private (string Text, int Size) WordOf(bool heads) => _crit
        ? (UiLocalization.Text(heads ? "random.vcard.crit" : "random.vcard.miss"), heads ? 24 : 19)
        : (UiLocalization.Text(heads ? "random.vcard.heads" : "random.vcard.tails"), 20);

    /// <summary>The words now on the table, for checks: one per coin (up to three) and the count.</summary>
    internal IReadOnlyList<string> WordTexts => (_pieces.Count <= WordsUpTo ? _pieces.Select(piece => WordOf(piece.Plan.Result == 1).Text) : Enumerable.Empty<string>())
        .Concat(_pieces.Count > 1 ? new[] { CountText() } : Array.Empty<string>()).ToArray();

    private Rect2 WordRect(Control stage, Piece piece, bool crit)
    {
        var (text, size) = WordOf(crit);
        var font = stage.GetThemeDefaultFont();
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X + 26;
        var height = font.GetHeight(size) + 8;
        if (_column && _pieces.Count > 1) return new Rect2(piece.Rect.Position.X - width - 8, piece.Rect.GetCenter().Y - height / 2, width, height);
        return new Rect2(piece.Rect.GetCenter().X - width / 2, piece.Rect.End.Y + 4, width, height);
    }

    private Rect2 CountRect(Control stage, string text)
    {
        var font = stage.GetThemeDefaultFont();
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, 26).X + 34;
        var height = font.GetHeight(26) + 10;
        var box = _pieces.Select(piece => piece.Rect).Aggregate((a, b) => a.Merge(b));
        var below = box.End.Y + 6;
        return new Rect2(box.GetCenter().X - width / 2, below, width, height);
    }

    public IReadOnlyList<Rect2> Words(Control stage, OutcomeLayout layout)
    {
        var found = new List<Rect2>();
        if (_pieces.Count == 0 || _outcome is null) return found;
        if (_pieces.Count <= WordsUpTo) found.AddRange(_pieces.Select(piece => WordRect(stage, piece, piece.Plan.Result == 1)));
        if (_pieces.Count > 1) found.Add(CountRect(stage, CountText()));
        return found;
    }

    private string CountText() => UiLocalization.Text(_crit ? "random.vcard.count" : "random.vcard.count_heads", Crits, _outcome?.Results.Count ?? 0);

    public void Draw(Control stage, OutcomeLayout layout, double time, float opacity, bool reducedMotion)
    {
        if (_pieces.Count == 0 || _outcome is null) return;
        var font = stage.GetThemeDefaultFont();
        if (_pieces.Count <= WordsUpTo)
            foreach (var piece in _pieces)
            {
                var local = reducedMotion ? 1 : time - piece.Plan.Landed;
                if (local < 0) continue;
                var crit = piece.Plan.Result == 1;
                var rect = WordRect(stage, piece, crit);
                DrawPlate(stage, font, rect, WordOf(crit).Text, WordOf(crit).Size, crit && _crit, Pop(local), opacity);
            }
        if (_pieces.Count > 1)
        {
            var done = _pieces.Max(piece => piece.Plan.Landed) + .15;
            var local = reducedMotion ? 1 : time - done;
            if (local >= 0)
            {
                var text = CountText();
                DrawPlate(stage, font, CountRect(stage, text), text, 26, _crit && Crits > 0, Pop(local), opacity);
            }
        }
    }

    /// <summary>A plate pops in with a small overshoot over .2 s.</summary>
    private static float Pop(double local)
    {
        var t = (float)Math.Clamp(local / .2, 0, 1);
        return t < 1 ? 1 + .22f * MathF.Sin(t * MathF.PI) - (1 - t) * (1 - t) * .6f : 1;
    }

    private void DrawPlate(Control stage, Font font, Rect2 rect, string text, int size, bool crit, float scale, float opacity)
    {
        var centre = rect.GetCenter();
        stage.DrawSetTransform(centre, 0, new Vector2(scale, scale));
        var local = new Rect2(-rect.Size / 2, rect.Size);
        var plate = Plate(crit);
        plate.BgColor = plate.BgColor with { A = (crit ? .92f : .85f) * opacity }; plate.BorderColor = plate.BorderColor with { A = opacity };
        stage.DrawStyleBox(plate, local);
        var colour = crit ? new Color("ffe9a8") : new Color("b9c4d6");
        colour.A = opacity;
        var baseline = (font.GetAscent(size) - font.GetDescent(size)) / 2;
        stage.DrawStringOutline(font, new Vector2(-rect.Size.X / 2, baseline), text, HorizontalAlignment.Center, rect.Size.X, size, 4, new Color(0, 0, 0, .8f * opacity));
        stage.DrawString(font, new Vector2(-rect.Size.X / 2, baseline), text, HorizontalAlignment.Center, rect.Size.X, size, colour);
        stage.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
