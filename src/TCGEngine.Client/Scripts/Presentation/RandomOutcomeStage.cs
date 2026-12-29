// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Draws the coin flips and die rolls the rules made onto the table: coins turning over and dice tumbling in, landing
/// with their result face up, a caption above them, then fading. One throw at a time; later throws queue.
/// </summary>
/// <remarks>
/// <para>
/// <b>Same on every screen.</b> Paths, spins and tumbling faces come from <see cref="RandomOutcomePresentation.Layout"/>
/// (a hash of the outcome's sequence); the pieces land in the middle of the play area the match screen names, in
/// logical pixels, so every player and spectator - at any window size - sees the same throw.
/// </para>
/// <para>
/// <b>Never in the way.</b> The stage sits above the rendered table but below the seat crests, the hand, the prompt
/// card and every panel, takes no input, and its area excludes the hand strip and the side rail.
/// </para>
/// </remarks>
public partial class RandomOutcomeStage : Control
{
    private sealed class Throw(RandomOutcomeView outcome, OutcomeLayout layout, MatchHistoryText caption, ICoinThrowView? view)
    {
        public RandomOutcomeView Outcome { get; } = outcome;
        public OutcomeLayout Layout { get; set; } = layout;
        public MatchHistoryText Caption { get; } = caption;
        /// <summary>The table's own view of this coin throw, or null for the stage's flat drawing.</summary>
        public ICoinThrowView? View { get; } = view;
        public double Time { get; set; }
    }

    /// <summary>More throws than this waiting are dropped from the table (the history keeps them).</summary>
    public const int QueueLimit = 6;

    private readonly Queue<Throw> _waiting = new();
    private Throw? _current;
    private PanelContainer _captionPanel = null!;
    private Label _caption = null!;
    private Font? _font;

    /// <summary>Where throws land, in this control's coordinates; set by the match screen.</summary>
    public Func<Rect2>? AreaProvider { get; set; }

    /// <summary>
    /// What the screen draws above the stage that the caption must not touch (pile captions, seat panels), in this
    /// control's coordinates; set by the match screen. The caption keeps its usual place unless it would touch one.
    /// </summary>
    public Func<IReadOnlyList<Rect2>>? ObstacleProvider { get; set; }

    public bool ReducedMotion { get; set; }

    /// <summary>
    /// Asked for each coin throw that comes onto the table: the table's own view of it, or null for the flat coin. Set by the
    /// match screen.
    /// </summary>
    public Func<ICoinThrowView?>? CoinViewProvider { get; set; }

    /// <summary>Whether the throw on the table is drawn by a table view that a click or key can skip.</summary>
    public bool Skippable => _current is { View: not null } && !Landed;

    /// <summary>The throw on the table now, or null.</summary>
    public RandomOutcomeView? Current => _current?.Outcome;

    /// <summary>Seconds since the current throw began.</summary>
    public double CurrentTime => _current?.Time ?? 0;

    public int Waiting => _waiting.Count;

    /// <summary>
    /// Whether this throw is still queued or in the air: a text elsewhere on screen (a plaque of a game's table option) must not
    /// name its result before the pieces land, or it gives away what the caption holds back.
    /// </summary>
    internal bool IsUnresolved(long sequence) =>
        _waiting.Any(item => item.Outcome.Sequence == sequence) || (_current?.Outcome.Sequence == sequence && !Landed);

    /// <summary>Raised once when the current throw comes to rest.</summary>
    internal event Action? ThrowLanded;

    /// <summary>The last throws that reached the table, in order (at most 64; for checks).</summary>
    public IReadOnlyList<long> Shown => _shown;
    private readonly List<long> _shown = new();

    public string CaptionText => _caption?.Text ?? "";
    public Control CaptionPanel => _captionPanel;

    public override void _Ready()
    {
        Name = "RandomOutcomes"; MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _captionPanel = new PanelContainer { Name = "OutcomeCaption", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _captionPanel.AddThemeStyleboxOverride("panel", MatchStyle.Box(new Color(UiLook.Now.Plate + "e0"), MatchStyle.Gold, 10));
        AddChild(_captionPanel);
        _caption = MatchStyle.Label("", 19, MatchStyle.Text);
        _caption.Name = "Text"; _caption.MouseFilter = MouseFilterEnum.Ignore;
        _caption.AutoTranslateMode = AutoTranslateModeEnum.Disabled; // holds players' names and card names
        _caption.HorizontalAlignment = HorizontalAlignment.Center;
        _captionPanel.AddChild(_caption);
        // A wrapped label settles its height a frame after its width; lay the plate out again then, or it keeps the
        // height of the first, narrower measure (a plate three times too tall that covers the dice).
        _captionPanel.MinimumSizeChanged += () => Callable.From(UpdateCaption).CallDeferred();
        _font = GetThemeDefaultFont();
        SetProcess(false);
    }

    /// <summary>Puts a throw on the table, now or after the ones before it.</summary>
    public void Enqueue(RandomOutcomeView outcome, MatchHistoryText caption)
    {
        if (!RandomOutcomePresentation.IsDrawable(outcome)) return;
        var view = outcome.Kind == RandomOutcomeKind.Coin ? CoinViewProvider?.Invoke() : null;
        if (view is not null && !view.Handles(outcome)) view = null;
        _waiting.Enqueue(new Throw(outcome, view?.Layout(outcome) ?? RandomOutcomePresentation.Layout(outcome), caption, view));
        while (_waiting.Count > QueueLimit) _waiting.Dequeue();
        if (_current is null) Next();
        SetProcess(true);
    }

    /// <summary>Takes every throw off the table at once (a new screen state, a reset).</summary>
    public void Clear()
    {
        _waiting.Clear(); _current?.View?.End(); _current = null;
        if (_captionPanel is not null) _captionPanel.Visible = false;
        SetProcess(false); QueueRedraw();
    }

    /// <summary>Moves the animation on by <paramref name="seconds"/>, as a frame does.</summary>
    internal void Advance(double seconds)
    {
        if (_current is null) return;
        var wasLanded = Landed;
        _current.Time += seconds;
        if (!wasLanded && Landed) ThrowLanded?.Invoke();
        if (_current.Time >= Duration(_current)) Next();
        else ShowView();
        UpdateCaption(); QueueRedraw();
        if (_current is null) SetProcess(false);
    }

    /// <summary>Holds the animation where it is (checks step it with <see cref="Advance"/> for exact pictures).</summary>
    internal bool Paused { get; set; }

    // A paused stage (checks step it with Advance) still re-places its caption every frame: what it keeps free (the pile
    // captions the match screen places each frame) can settle after the throw landed, and so can the camera of a new table.
    public override void _Process(double delta) { if (!Paused) Advance(delta); else if (_current is not null) UpdateCaption(); }

    /// <summary>A click or key during a throw of a table's own view jumps to its end: the result is shown at once.</summary>
    public void Skip()
    {
        if (!Skippable || _current is null) return;
        Advance(Math.Max(0, _current.Layout.Landed - _current.Time) + .001);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true } or InputEventKey { Pressed: true, Echo: false } && Skippable) Skip();
    }

    private void ShowView()
    {
        if (_current is { View: { } view } item) view.Update(item.Layout, item.Time, RandomOutcomePresentation.Opacity(item.Layout, item.Time, ReducedMotion, _waiting.Count > 0), ReducedMotion);
    }

    private void Next()
    {
        _current?.View?.End();
        _current = _waiting.Count > 0 ? _waiting.Dequeue() : null;
        if (_current is null) { _captionPanel.Visible = false; return; }
        if (_current.View is { } view) { _current.Layout = view.Begin(_current.Outcome, _current.Layout); ShowView(); }
        _shown.Add(_current.Outcome.Sequence);
        if (_shown.Count > 64) _shown.RemoveAt(0);
        _caption.Text = _current.Caption.Format(UiLocalization.Text);
        UpdateCaption();
    }

    private double Duration(Throw item) => RandomOutcomePresentation.Duration(item.Layout, ReducedMotion, _waiting.Count > 0);

    /// <summary>The play area as the pure layout sees it.</summary>
    internal OutcomeRect Area()
    {
        var rect = AreaProvider?.Invoke() ?? GetRect();
        return new OutcomeRect(rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y);
    }

    /// <summary>The landing rectangles of the current throw (empty without one).</summary>
    internal IReadOnlyList<Rect2> LandingRects() => _current is null ? Array.Empty<Rect2>()
        : _current.View is { } view ? view.Landing(_current.Layout)
        : RandomOutcomePresentation.Landing(_current.Layout, Area()).Select(r => new Rect2(r.X, r.Y, r.W, r.H)).ToArray();

    /// <summary>The words a table view puts under the resting coins (empty for the flat drawing and before the coins land).</summary>
    internal IReadOnlyList<Rect2> WordRects() => _current is { View: { } view } item && Landed ? view.Words(this, item.Layout) : Array.Empty<Rect2>();

    /// <summary>Seconds into the throw at which every piece rests (what <see cref="Landed"/> waits for); 0 without a throw.</summary>
    internal double LandedAt => _current?.Layout.Landed ?? 0;

    /// <summary>Whether every piece of the current throw lies at rest.</summary>
    internal bool Landed => _current is not null && (ReducedMotion || _current.Time >= _current.Layout.Landed);

    private void UpdateCaption()
    {
        if (_current is null || !IsInstanceValid(_captionPanel)) { if (IsInstanceValid(_captionPanel)) _captionPanel.Visible = false; return; }
        var area = Area();
        var size = CaptionSize(area);
        size.Y = Math.Max(size.Y, _captionPanel.GetCombinedMinimumSize().Y);
        var obstacles = ObstacleProvider?.Invoke().Select(r => new OutcomeRect(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y)).ToArray()
            ?? Array.Empty<OutcomeRect>();
        var landing = _current.View is null ? null : LandingRects().Select(r => new OutcomeRect(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y)).ToArray();
        var rect = RandomOutcomePresentation.CaptionRect(_current.Layout, area, size.X, size.Y, obstacles, landing);
        _captionPanel.Position = new Vector2(rect.X, rect.Y);
        // Set explicitly every time: a container never shrinks on its own.
        _captionPanel.Size = new Vector2(rect.W, size.Y);
        // The caption arrives with the landing: before that it would tell the result the dice are still hiding.
        var opacity = RandomOutcomePresentation.Opacity(_current.Layout, _current.Time, ReducedMotion, _waiting.Count > 0);
        var shown = Landed ? opacity : 0;
        _captionPanel.Visible = shown > 0;
        _captionPanel.Modulate = new Color(1, 1, 1, shown);
    }

    /// <summary>
    /// The caption plate's size: one line as wide as its text when that fits, otherwise wrapped at the widest the area
    /// allows: one line measured from the font, several lines by the label itself.
    /// </summary>
    private Vector2 CaptionSize(OutcomeRect area)
    {
        var font = _caption.GetThemeFont("font");
        var fontSize = _caption.GetThemeFontSize("font_size");
        var chrome = _captionPanel.GetThemeStylebox("panel").GetMinimumSize();
        var widest = Math.Min(760f, area.W - 16);
        var line = font.GetStringSize(_caption.Text, HorizontalAlignment.Left, -1, fontSize).X + 4;
        if (line + chrome.X <= widest)
        {
            if (_caption.AutowrapMode != TextServer.AutowrapMode.Off) _caption.AutowrapMode = TextServer.AutowrapMode.Off;
            return new Vector2(line + chrome.X, font.GetHeight(fontSize) + chrome.Y);
        }
        if (_caption.AutowrapMode != TextServer.AutowrapMode.WordSmart) _caption.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        // The label's own measure, so the plate holds exactly the lines it draws. Right after a new text the label
        // still measures at its old width; the plate's MinimumSizeChanged re-layout (see _Ready) settles it before
        // the caption is shown at the landing.
        return new Vector2(widest, _caption.GetCombinedMinimumSize().Y + chrome.Y);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _current is not null && _caption is not null)
            _caption.Text = _current.Caption.Format(UiLocalization.Text);
    }

    // ------------------------------------------------------------------ drawing

    private static readonly Color Ivory = new("efe8d6"), Ink = new("13222b"), DieEdge = new("b8963e");
    private static readonly Color CoinFace = new("d9b45a"), CoinRim = new("8a6a24"), CoinInk = new("3a2a08");
    private static readonly Color PlanarBody = new("1d2c3a"), PlanarInk = new("e8e2cf");

    public override void _Draw()
    {
        if (_current is not { } item) return;
        var area = Area();
        var opacity = RandomOutcomePresentation.Opacity(item.Layout, item.Time, ReducedMotion, _waiting.Count > 0);
        if (item.View is { } view) { view.Draw(this, item.Layout, item.Time, opacity, ReducedMotion); return; }
        var landing = RandomOutcomePresentation.Landing(item.Layout, area);
        var coin = item.Outcome.Kind == RandomOutcomeKind.Coin;
        var planar = RandomOutcomePresentation.IsPlanarDie(item.Outcome);
        foreach (var piece in item.Layout.Pieces)
        {
            var rest = landing[piece.Index];
            var pose = ReducedMotion
                ? (X: rest.X + rest.W / 2, Y: rest.Y + rest.H / 2, Angle: piece.LandAngle, Face: piece.Value, CoinWidth: 1f, Height: 0f, Resting: true)
                : RandomOutcomePresentation.Pose(piece, rest, item.Time, coin);
            if (!ReducedMotion && item.Time < piece.Delay) continue;
            var size = rest.W;
            var lift = pose.Height * size * .45f;
            var scale = 1 + pose.Height * .18f;
            // The shadow stays on the table while the piece hops above it.
            DrawSetTransform(new Vector2(pose.X, pose.Y + size * .08f), 0, new Vector2(1, .45f));
            DrawCircle(Vector2.Zero, size * .46f * (1 - pose.Height * .25f), new Color(0, 0, 0, .35f * opacity));
            DrawSetTransform(new Vector2(pose.X, pose.Y - lift), pose.Angle, new Vector2(scale * (coin ? Math.Max(.06f, pose.CoinWidth) : 1), scale));
            if (coin) DrawCoin(size, pose.Face, opacity, pose.CoinWidth > .35f);
            else if (planar) DrawPlanarDie(size, pose.Face, opacity, pose.Resting);
            else DrawDie(size, item.Outcome.Sides, pose.Face, opacity, pose.Resting);
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    private void DrawCoin(float size, int face, float opacity, bool showWord)
    {
        var radius = size * .46f;
        DrawCircle(Vector2.Zero, radius, Fade(CoinRim, opacity));
        DrawCircle(Vector2.Zero, radius * .88f, Fade(face == 1 ? CoinFace : CoinFace.Darkened(.18f), opacity));
        DrawArc(Vector2.Zero, radius * .74f, 0, Mathf.Tau, 40, Fade(CoinRim, opacity * .8f), 2, true);
        if (!showWord) return;
        var word = UiLocalization.Text(RandomOutcomePresentation.CoinFaceKey(face));
        var fontSize = (int)(size * (word.Length <= 2 ? .4f : word.Length <= 4 ? .22f : .18f));
        Text(word, fontSize, Fade(CoinInk, opacity), radius * 1.5f);
    }

    private void DrawDie(float size, int sides, int face, float opacity, bool resting)
    {
        var r = size * .5f;
        var outline = Shape(sides, r);
        DrawColoredPolygon(outline, Fade(Ivory, opacity));
        var closed = outline.Append(outline[0]).ToArray();
        DrawPolyline(closed, Fade(DieEdge, opacity), Math.Max(2, size * .045f), true);
        // A few facet lines so the shape reads as a solid, not a badge.
        foreach (var (a, b) in Facets(sides, r)) DrawLine(a, b, Fade(DieEdge, opacity * .55f), 1.5f, true);
        var number = face.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var fontSize = (int)(size * (sides == 4 ? .34f : number.Length >= 3 ? .3f : .44f));
        Text(number, fontSize, Fade(resting ? Ink : Ink.Lightened(.25f), opacity), size, sides == 4 ? r * .18f : 0);
        // 6 and 9 read the same upside down; the usual bar marks which is which.
        if (resting && (face == 6 || face == 9) && sides >= 8)
            DrawLine(new Vector2(-size * .12f, size * .24f), new Vector2(size * .12f, size * .24f), Fade(Ink, opacity), 2.5f);
    }

    private void DrawPlanarDie(float size, int face, float opacity, bool resting)
    {
        return;
    }

    private void Text(string text, int fontSize, Color color, float width, float offsetY = 0)
    {
        var font = _font ?? ThemeDB.FallbackFont;
        fontSize = Math.Max(8, fontSize);
        var baseline = (font.GetAscent(fontSize) - font.GetDescent(fontSize)) / 2 + offsetY;
        DrawString(font, new Vector2(-width / 2, baseline), text, HorizontalAlignment.Center, width, fontSize, color);
    }

    private static Color Fade(Color color, float opacity) => new(color.R, color.G, color.B, color.A * opacity);

    /// <summary>The die's silhouette as it rests face up: d4 triangle, d6 square, d8 diamond, d10 kite, d12 pentagon, d20 hexagon.</summary>
    private static Vector2[] Shape(int sides, float r) => sides switch
    {
        4 => Regular(3, r * 1.05f, -Mathf.Pi / 2, r * .12f),
        6 => Rounded(r * .86f),
        8 => Regular(4, r, -Mathf.Pi / 2),
        10 or 100 => new[] { new Vector2(0, -r), new Vector2(r * .9f, -r * .12f), new Vector2(0, r * .95f), new Vector2(-r * .9f, -r * .12f) },
        12 => Regular(5, r, -Mathf.Pi / 2),
        20 => Regular(6, r, -Mathf.Pi / 2),
        _ => Regular(16, r * .9f, 0),
    };

    private static IEnumerable<(Vector2, Vector2)> Facets(int sides, float r)
    {
        switch (sides)
        {
            case 8:
                yield return (new Vector2(-r, 0), new Vector2(r, 0));
                break;
            case 10 or 100:
                yield return (new Vector2(-r * .9f, -r * .12f), new Vector2(0, r * .35f));
                yield return (new Vector2(r * .9f, -r * .12f), new Vector2(0, r * .35f));
                yield return (new Vector2(0, r * .35f), new Vector2(0, r * .95f));
                break;
            case 12:
                var inner = Regular(5, r * .55f, Mathf.Pi / 2);
                var outer = Regular(5, r, -Mathf.Pi / 2);
                for (var i = 0; i < 5; i++) yield return (inner[i], inner[(i + 1) % 5]);
                for (var i = 0; i < 5; i++) yield return (outer[i], inner[(i + 3) % 5]);
                break;
            case 20:
                var triangle = Regular(3, r * .62f, -Mathf.Pi / 2);
                var rim = Regular(6, r, -Mathf.Pi / 2);
                for (var i = 0; i < 3; i++) yield return (triangle[i], triangle[(i + 1) % 3]);
                for (var i = 0; i < 6; i++) yield return (rim[i], triangle[(i + 1) / 2 % 3]);
                break;
        }
    }

    private static Vector2[] Regular(int corners, float radius, float start, float shiftY = 0) =>
        Enumerable.Range(0, corners).Select(i => Vector2.FromAngle(start + i * Mathf.Tau / corners) * radius + new Vector2(0, shiftY)).ToArray();

    private static Vector2[] Rounded(float half)
    {
        var corner = half * .22f;
        var points = new List<Vector2>();
        foreach (var (cx, cy, from) in new[] { (half - corner, half - corner, 0f), (-half + corner, half - corner, Mathf.Pi / 2),
                     (-half + corner, -half + corner, Mathf.Pi), (half - corner, -half + corner, Mathf.Pi * 1.5f) })
            for (var i = 0; i <= 4; i++) points.Add(new Vector2(cx, cy) + Vector2.FromAngle(from + i * Mathf.Pi / 8) * corner);
        return points.ToArray();
    }
}
