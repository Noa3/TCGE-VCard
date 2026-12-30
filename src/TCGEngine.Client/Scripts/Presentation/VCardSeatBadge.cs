// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// VCard's own seat badge in the seat panel, in place of the shared life crest: a streamer's live ring in the seat's
/// colour with one light per point of the format's goal, the points as the big number, a LIVE pill while it is the
/// seat's turn and, inside the ring, the Active VTuber's picture or its element's emblem.
/// </summary>
/// <remarks>
/// <para>
/// <b>Same place, same names.</b> The badge is the seat panel's <c>Crest</c> node and keeps the children other
/// code finds there (<c>Score</c>, <c>Delta</c>, the panel's <c>PresenceBadge</c> and <c>PlayerTarget</c>), so the
/// presence notice, the target light and the connection anchors work on a VCard seat as on any other.
/// </para>
/// <para>
/// <b>Cheap when idle.</b> The ring is drawn by <c>_Draw</c> and redrawn only when a received view changes what it
/// shows; per-frame work runs only during the point-won celebration (about 1.5 s) or while a picture is being read.
/// Reduced motion and the lowest quality get the same moment as a static highlight.
/// </para>
/// </remarks>
public partial class VCardSeatBadge : Control
{
    /// <summary>The badge's box, the same as the life crest's so the seat panel keeps its proportions.</summary>
    public static readonly Vector2 BadgeSize = new(166, 112);
    internal static readonly Vector2 RingCenter = new(83, 54);
    internal const float RingRadius = 48f, DiscRadius = 38f;
    private const float CelebrationSeconds = 1.5f;
    private const int CirclePoints = 48;
    // The "+1" chip sits outside the ring at its lower right, so it never covers a light or the number.
    private static readonly Vector2 DeltaOrigin = new(131, 76);

    private Label _score = null!, _delta = null!, _liveText = null!, _answeringText = null!;
    private PanelContainer _live = null!, _answering = null!;
    private StyleBoxFlat _livePlate = null!, _deltaPlate = null!, _answeringPlate = null!;
    private bool _isAnswering;
    private VCardSeatSide _side;
    private VCardRingSegments _segments;
    private int? _previous;
    private int _turn;
    private bool _isLive, _reduced, _hidden;
    private float _age = CelebrationSeconds;
    private int _celebratedSegment = -1;
    private Color _seat, _emblem;
    private CardView? _activeVTuber;
    private static readonly Vector2[] CirclePoints2 = new Vector2[CirclePoints];
    private static readonly Vector2[] CircleUvs = new Vector2[CirclePoints];
    private static readonly Color[] White = [Colors.White];
    private static readonly Vector2[] Quad = new Vector2[4];

    /// <summary>The number shown in the ring, as text ("?" for hidden points).</summary>
    public string DisplayedScore => _score.Text;
    /// <summary>The "+1" of a point just won, or empty.</summary>
    public string DisplayedDelta => _delta.Visible ? _delta.Text : string.Empty;
    public VCardRingSegments Segments => _segments;
    public VCardSeatSide Side => _side;
    public bool IsLive => _isLive;
    /// <summary>The seat answers in the other seat's turn (a VCard response window): its ANSWERING pill is shown.</summary>
    public bool IsAnswering => _isAnswering;
    /// <summary>The ANSWERING pill's text as shown, for checks.</summary>
    public string AnsweringText => _answering.Visible ? _answeringText.Text : string.Empty;
    /// <summary>The celebration of a won point is moving on screen right now.</summary>
    public bool Animating => IsProcessing() && _age < CelebrationSeconds && !_reduced;
    /// <summary>A point was just won and is still highlighted (moving or, with reduced motion, static).</summary>
    public bool Celebrating => _age < CelebrationSeconds;
    public VCardPortraitSource PortraitSource => VCardSeatBadgePresentation.Source(_wantedPicture, _loadedPicture);
    /// <summary>The seat colour the ring is drawn in.</summary>
    public Color SeatColor => _seat;
    /// <summary>How many won points this badge has celebrated, and the chip of the last one ("+1").</summary>
    public int Celebrations { get; private set; }
    public string LastCelebration { get; private set; } = "";

    static VCardSeatBadge()
    {
        for (var i = 0; i < CirclePoints; i++)
        {
            var direction = Vector2.FromAngle(Mathf.Tau * i / CirclePoints);
            CirclePoints2[i] = RingCenter + direction * DiscRadius;
            CircleUvs[i] = new Vector2(.5f, .5f) + direction * .5f;
        }
    }

    public override void _Ready()
    {
        CustomMinimumSize = BadgeSize; MouseFilter = MouseFilterEnum.Ignore;
        _seat = new Color(VCardSeatBadgePresentation.NearHex); _emblem = _seat;
        _score = new Label { Name = "Score", Position = RingCenter + new Vector2(-48, -10), Size = new Vector2(96, 44),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        _score.PivotOffset = _score.Size / 2;
        _score.AddThemeFontSizeOverride("font_size", 36); _score.AddThemeColorOverride("font_color", Colors.White);
        _score.AddThemeColorOverride("font_outline_color", new Color(VCardSeatBadgePresentation.InkHex)); _score.AddThemeConstantOverride("outline_size", 7);
        AddChild(_score);

        _live = new PanelContainer { Name = "LivePill", MouseFilter = MouseFilterEnum.Pass, Visible = false };
        _livePlate = new StyleBoxFlat { BgColor = new Color(VCardSeatBadgePresentation.LiveHex), BorderColor = new Color(1, 1, 1, .85f),
            CornerRadiusTopLeft = 9, CornerRadiusTopRight = 9, CornerRadiusBottomLeft = 9, CornerRadiusBottomRight = 9,
            ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 0, ContentMarginBottom = 1,
            ShadowColor = new Color(VCardSeatBadgePresentation.LiveHex) with { A = .45f }, ShadowSize = 6 };
        _livePlate.SetBorderWidthAll(1);
        _live.AddThemeStyleboxOverride("panel", _livePlate);
        _liveText = new Label { Name = "LiveText", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        _liveText.AddThemeFontSizeOverride("font_size", 11); _liveText.AddThemeColorOverride("font_color", Colors.White);
        _liveText.AddThemeConstantOverride("outline_size", 0);
        _live.AddChild(_liveText); AddChild(_live);
        _live.Resized += PlaceLivePill;

        // The seat that answers in the other seat's turn (4.6.5): an ink pill outlined in its own seat colour where the
        // LIVE pill sits on the seat whose turn it is - LIVE stays with the active seat, the two never share a badge.
        _answering = new PanelContainer { Name = "AnsweringPill", MouseFilter = MouseFilterEnum.Pass, Visible = false };
        _answeringPlate = new StyleBoxFlat { BgColor = new Color(VCardSeatBadgePresentation.InkHex), BorderColor = _seat,
            CornerRadiusTopLeft = 9, CornerRadiusTopRight = 9, CornerRadiusBottomLeft = 9, CornerRadiusBottomRight = 9,
            ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 0, ContentMarginBottom = 1 };
        _answeringPlate.SetBorderWidthAll(2);
        _answering.AddThemeStyleboxOverride("panel", _answeringPlate);
        _answeringText = new Label { Name = "AnsweringText", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        _answeringText.AddThemeFontSizeOverride("font_size", 11); _answeringText.AddThemeColorOverride("font_color", Colors.White);
        _answering.AddChild(_answeringText); AddChild(_answering);
        _answering.Resized += PlaceLivePill;

        _delta = new Label { Name = "Delta", Position = DeltaOrigin, Size = new Vector2(34, 22), Visible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        _deltaPlate = new StyleBoxFlat { BgColor = new Color(VCardSeatBadgePresentation.InkHex), CornerRadiusTopLeft = 11, CornerRadiusTopRight = 11,
            CornerRadiusBottomLeft = 11, CornerRadiusBottomRight = 11, ContentMarginTop = 1, ContentMarginBottom = 1 };
        _deltaPlate.SetBorderWidthAll(2);
        _delta.AddThemeStyleboxOverride("normal", _deltaPlate);
        _delta.AddThemeFontSizeOverride("font_size", 15); _delta.AddThemeColorOverride("font_color", new Color(VCardSeatBadgePresentation.SparkHex));
        AddChild(_delta);
        BuildMatchPoint();
        SetProcess(false);
        RefreshBadgeLanguage();
    }

    /// <summary>
    /// Shows one received view's values for this seat. <paramref name="reset"/> starts over (another seat or viewer,
    /// a baseline view): no celebration is derived from values that belonged to something else.
    /// </summary>
    public void Apply(PlayerView view, PlayerViewEntry player, int? goal, bool reduced, bool reset)
    {
        var points = PlayerHudPresentation.Score(view, player);
        // A turn number that goes back is another match on the same seats (a rematch): nothing carries over.
        reset |= view.TurnNumber < _turn; _turn = view.TurnNumber;
        var before = _previous;
        var won = !reset && VCardSeatBadgePresentation.PointWon(before, points);
        _previous = points; _reduced = reduced; _hidden = points is null; _goal = goal; _wonFrom = won ? before : null; _held = null;
        _side = VCardSeatBadgePresentation.SideOf(view, player.Id);
        _seat = new Color(VCardSeatBadgePresentation.SeatHex(_side));
        _segments = VCardSeatBadgePresentation.Segments(points, goal);
        _isLive = VCardSeatBadgePresentation.IsLive(view, player);
        _activeVTuber = VCardSeatBadgePresentation.ActiveVTuber(view, player.Id);
        _emblem = new Color(VCardSeatBadgePresentation.EmblemHex(_activeVTuber, _side));
        _score.Text = VCardSeatBadgePresentation.ScoreText(points);
        _score.AddThemeFontSizeOverride("font_size", _score.Text.Length > 4 ? 18 : _score.Text.Length > 2 ? 26 : 36);
        _live.Visible = _isLive;
        ApplyMatchPoint(view, player.Id == view.Viewer);
        _isAnswering = !_isLive && VCardResponseWindow.Answering(view, player.Id, "vcard");
        _answering.Visible = _isAnswering;
        _answeringPlate.BorderColor = _seat;
        _deltaPlate.BorderColor = _seat;
        RequestPicture(VCardSeatBadgePresentation.PictureKey(_activeVTuber));
        if (reset || points is null) ClearCelebration();
        else if (won)
        {
            _age = 0; _celebratedSegment = Math.Min(_segments.Lit, Math.Max(1, _segments.Total)) - 1;
            _delta.Text = "+" + ((long)points!.Value - before!.Value).ToString(System.Globalization.CultureInfo.InvariantCulture);
            _delta.Visible = true; _delta.Modulate = Colors.White; _delta.Position = DeltaOrigin;
            Celebrations++; LastCelebration = _delta.Text;
            UpdateProcessing();
        }
        SetReducedMotion(reduced);
        RefreshBadgeLanguage();
        QueueRedraw();
    }

    /// <summary>A lesson speaks about the points: the number and its ring turn gold and pulse until it moves on.</summary>
    public bool Pointed
    {
        get => _pointed;
        set
        {
            if (_pointed == value) return;
            _pointed = value; _pointedAge = 0;
            _score.AddThemeColorOverride("font_color", value ? PointedGold : Colors.White);
            if (!value) _score.Scale = Vector2.One;
            UpdateProcessing(); QueueRedraw();
        }
    }
    private bool _pointed;
    private float _pointedAge;
    private static readonly Color PointedGold = new("ffd75e");

    public void SetReducedMotion(bool reduced)
    {
        _reduced = reduced;
        if (reduced) { _score.Scale = Vector2.One; _delta.Position = DeltaOrigin; _delta.Modulate = Colors.White; }
        QueueRedraw();
    }

    private void ClearCelebration()
    {
        _age = CelebrationSeconds; _celebratedSegment = -1; _delta.Visible = false; _delta.Text = "";
        _score.Scale = Vector2.One; UpdateProcessing(); QueueRedraw();
    }

    private void UpdateProcessing() => SetProcess(_age < CelebrationSeconds || _read is not null || _pointed && !_reduced || _strikeAge < StrikeSeconds);

    public override void _Process(double delta)
    {
        PollPicture();
        StepStrike((float)delta);
        if (_pointed && !_reduced)
        {
            _pointedAge += (float)delta;
            var swell = 1.12f + .1f * Mathf.Sin(_pointedAge * Mathf.Tau / 1.2f);
            _score.Scale = new Vector2(swell, swell); QueueRedraw();
        }
        if (_age >= CelebrationSeconds) { UpdateProcessing(); return; }
        _age += (float)delta;
        if (_age >= CelebrationSeconds) { ClearCelebration(); return; }
        if (_reduced) return; // The highlight stays still and readable; it only ends on time.
        var pop = _age < .35f ? 1 + .22f * Mathf.Sin(_age / .35f * Mathf.Pi) : 1;
        _score.Scale = new Vector2(pop, pop);
        var fade = 1 - Mathf.SmoothStep(.7f, CelebrationSeconds, _age);
        _delta.Position = DeltaOrigin + new Vector2(0, _age * 6); _delta.Modulate = new Color(1, 1, 1, fade);
        QueueRedraw();
    }

    private void PlaceLivePill()
    {
        var size = _live.GetCombinedMinimumSize();
        _live.Size = size;
        _live.Position = new Vector2(RingCenter.X - size.X / 2, RingCenter.Y + RingRadius - size.Y / 2 + 2);
        if (_answering is null) return;
        var answering = _answering.GetCombinedMinimumSize();
        _answering.Size = answering;
        _answering.Position = new Vector2(RingCenter.X - answering.X / 2, RingCenter.Y + RingRadius - answering.Y / 2 + 2);
    }

    /// <summary>Texts of the badge itself; the seat panel calls this on a language change.</summary>
    public void RefreshBadgeLanguage()
    {
        if (_liveText is null) return;
        _liveText.Text = "● " + Localization.UiLocalization.Text(VCardSeatBadgePresentation.LiveKey);
        _live.TooltipText = Localization.UiLocalization.Text(VCardSeatBadgePresentation.LiveHelpKey);
        _answeringText.Text = "↩ " + Localization.UiLocalization.Text(VCardSeatBadgePresentation.AnsweringKey);
        RefreshMatchPointLanguage();
        _answering.TooltipText = Localization.UiLocalization.Text(VCardSeatBadgePresentation.AnsweringHelpKey);
        PlaceLivePill();
    }

    public override void _Draw()
    {
        var live = _isLive ? 1f : 0f;
        // Soft halo in the seat colour: brighter while the seat is on stage.
        DrawCircle(RingCenter, RingRadius + 10, _seat with { A = .05f + .07f * live });
        DrawCircle(RingCenter, RingRadius + 5, _seat with { A = .07f + .10f * live });

        DrawPortrait();

        // The ring's track, then one light per point of the goal.
        var ink = new Color(VCardSeatBadgePresentation.InkHex);
        DrawArc(RingCenter, RingRadius, 0, Mathf.Tau, 72, ink, 11, true);
        var dim = new Color(VCardSeatBadgePresentation.DimHex);
        if (_segments.Total == 0)
            DrawArc(RingCenter, RingRadius, 0, Mathf.Tau, 72, _seat with { A = .85f }, 4, true);
        var gap = _segments.Total switch { <= 1 => 0f, <= 3 => .20f, _ => .16f };
        var span = _segments.Total == 0 ? 0 : Mathf.Tau / _segments.Total;
        var spark = new Color(VCardSeatBadgePresentation.SparkHex);
        for (var i = 0; i < _segments.Total; i++)
        {
            // Start at the top and run clockwise, as a progress ring reads.
            var from = -Mathf.Pi / 2 + i * span + gap / 2; var to = from + span - gap;
            if (_segments.Total == 1) { from = -Mathf.Pi / 2; to = from + Mathf.Tau; }
            var lit = i < _segments.Lit;
            if (!lit && i == _segments.Lit && MatchPointLight(from, to)) continue;
            var celebrated = i == _celebratedSegment && _age < CelebrationSeconds;
            if (!lit)
            {
                // A light still to win: the seat colour, faint, with its outline, so the goal reads at a glance.
                DrawArc(RingCenter, RingRadius, from, to, 24, dim, 8, true);
                DrawArc(RingCenter, RingRadius, from, to, 24, _seat with { A = .22f }, 8, true);
                DrawArc(RingCenter, RingRadius + 4, from, to, 24, _seat with { A = .45f }, 1, true);
                DrawArc(RingCenter, RingRadius - 4, from, to, 24, _seat with { A = .45f }, 1, true);
                continue;
            }
            var glow = celebrated && !_reduced ? 1 - Mathf.Clamp(_age / CelebrationSeconds, 0, 1) : 0;
            DrawArc(RingCenter, RingRadius, from, to, 24, _seat with { A = .35f }, 11 + 6 * glow, true);
            DrawArc(RingCenter, RingRadius, from, to, 24, celebrated ? spark : _seat, 8, true);
            DrawArc(RingCenter, RingRadius, from, to, 24, Colors.White with { A = .75f }, 1.6f, true);
            // A small star outside the lit light: the light stick's sparkle.
            var middle = (from + to) / 2;
            Sparkle(RingCenter + Vector2.FromAngle(middle) * (RingRadius + 10), celebrated ? 5.5f : 3.5f, celebrated ? spark : Colors.White with { A = .85f });
        }
        if (_age < CelebrationSeconds && _celebratedSegment >= 0)
        {
            var t = Mathf.Clamp(_age / CelebrationSeconds, 0, 1);
            if (_reduced)
                // Static highlight: a light outline around the ring, no movement.
                DrawArc(RingCenter, RingRadius + 7, 0, Mathf.Tau, 72, spark with { A = .8f }, 2, true);
            else
            {
                DrawArc(RingCenter, RingRadius + 6 + 22 * t, 0, Mathf.Tau, 72, spark with { A = .7f * (1 - t) }, 3 * (1 - t) + .5f, true);
                var middle = _segments.Total <= 1 ? -Mathf.Pi / 2 : -Mathf.Pi / 2 + (_celebratedSegment + .5f) * span;
                var origin = RingCenter + Vector2.FromAngle(middle) * RingRadius;
                for (var i = 0; i < 8; i++)
                {
                    var direction = Vector2.FromAngle(middle + (i - 3.5f) * .38f);
                    Sparkle(origin + direction * (6 + 30 * t), 4 * (1 - t) + 1, spark with { A = 1 - t });
                }
            }
        }
        if (_pointed)
        {
            // One gold ring that stays and one that runs outwards; without motion the staying ring alone.
            DrawArc(RingCenter, RingRadius + 2, 0, Mathf.Tau, 72, PointedGold with { A = .3f }, 14, true);
            DrawArc(RingCenter, RingRadius + 7, 0, Mathf.Tau, 72, PointedGold, 3.5f, true);
            if (!_reduced)
            {
                var run = Mathf.PosMod(_pointedAge / 1.2f, 1);
                DrawArc(RingCenter, RingRadius + 7 + 13 * run, 0, Mathf.Tau, 72, PointedGold with { A = .8f * (1 - run) }, 3, true);
            }
        }
        // The inner rim between picture and ring.
        DrawArc(RingCenter, DiscRadius + 1, 0, Mathf.Tau, 64, _seat with { A = .9f }, 1.5f, true);
        // An answering seat: a second, thin outer ring in its colour - static, so a long window costs no frames.
        if (_isAnswering) DrawArc(RingCenter, RingRadius + 8, 0, Mathf.Tau, 72, _seat with { A = .85f }, 2, true);
        DrawStrike();
    }

    /// <summary>The Active VTuber's picture cut into the disc, or its element's emblem; a shade under the number.</summary>
    private void DrawPortrait()
    {
        var ink = new Color(VCardSeatBadgePresentation.InkHex);
        DrawCircle(RingCenter, DiscRadius, ink);
        if (_portrait is not null && PortraitSource == VCardPortraitSource.Picture)
            DrawPolygon(CirclePoints2, White, CircleUvs, _portrait);
        else
        {
            // Emblem: the element's light falling into the navy, a light beam and the brand's four-point star.
            DrawCircle(RingCenter, DiscRadius, _emblem with { A = .22f });
            DrawCircle(RingCenter + new Vector2(0, -8), DiscRadius * .72f, _emblem with { A = .20f });
            DrawColoredPolygon([RingCenter + new Vector2(-14, -DiscRadius + 2), RingCenter + new Vector2(-4, -DiscRadius + 1),
                RingCenter + new Vector2(16, DiscRadius - 4), RingCenter + new Vector2(2, DiscRadius - 2)], Colors.White with { A = .07f });
            Sparkle(RingCenter + new Vector2(0, -10), 20, _emblem.Lightened(.35f) with { A = .55f });
            Sparkle(RingCenter + new Vector2(20, -22), 5, Colors.White with { A = .55f });
            Sparkle(RingCenter + new Vector2(-21, 6), 3.5f, Colors.White with { A = .4f });
        }
        // A shade behind the number so it stays the most readable thing in the ring. The number sits a little low,
        // so the top of the picture - where the print's art window has the face - stays in view.
        DrawCircle(RingCenter + new Vector2(0, 12), 19, ink with { A = .55f });
    }

    private void Sparkle(Vector2 centre, float radius, Color color)
    {
        // One reused buffer: the canvas copies the points at once, so a celebration frame allocates nothing here.
        var thin = radius * .22f;
        Quad[0] = centre + new Vector2(0, -radius); Quad[1] = centre + new Vector2(thin, 0); Quad[2] = centre + new Vector2(0, radius); Quad[3] = centre + new Vector2(-thin, 0);
        DrawColoredPolygon(Quad, color);
        Quad[0] = centre + new Vector2(-radius, 0); Quad[1] = centre + new Vector2(0, -thin); Quad[2] = centre + new Vector2(radius, 0); Quad[3] = centre + new Vector2(0, thin);
        DrawColoredPolygon(Quad, color);
    }

    public override void _ExitTree()
    {
        ReleasePicture();
        _livePlate?.Dispose(); _deltaPlate?.Dispose(); _answeringPlate?.Dispose(); _matchPointPlate?.Dispose();
    }
}
