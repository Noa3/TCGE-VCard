// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The seat badge's part in the VCard show: a point that the stage still has to fight out is held back until it lands
/// in the ring with a strike, and a seat that needs one more point says so in words and with its next light in gold.
/// </summary>
/// <remarks>
/// The view brings the new score before the combat that gave it is shown; a badge that counted it at once would tell the
/// result a second early. The show asks the badge to hold the point (<see cref="HoldPoint"/>) in the frame the view is
/// applied, and gives it back with <see cref="Strike"/>; a show that is skipped strikes at once. Nothing else waits.
/// </remarks>
public partial class VCardSeatBadge
{
    private const float StrikeSeconds = .55f;
    private int? _goal, _wonFrom;
    private (string Text, VCardRingSegments Segments, string Delta)? _held;
    private float _strikeAge = StrikeSeconds;
    private bool _atMatchPoint;
    private PanelContainer _matchPoint = null!;
    private Label _matchPointText = null!;
    private StyleBoxFlat _matchPointPlate = null!;
    private static readonly Color MatchPointGold = new("ffd36b");

    /// <summary>The point just won waits for the show to bring it.</summary>
    public bool HoldingPoint => _held is not null;

    /// <summary>How many points have landed in this badge with a strike, for checks.</summary>
    public int Strikes { get; private set; }

    /// <summary>The seat needs one more point: the MATCH POINT pill is shown (not while the point that brings it is on its way).</summary>
    public bool AtMatchPoint => _atMatchPoint && _held is null;

    /// <summary>The pill's words as shown, for checks.</summary>
    public string MatchPointText => _matchPoint.Visible ? _matchPointText.Text : string.Empty;

    /// <summary>Where the ring's middle is, in the canvas the match screen draws in.</summary>
    public Vector2 RingOnCanvas => GetGlobalTransform() * RingCenter;

    private void BuildMatchPoint()
    {
        _matchPoint = new PanelContainer { Name = "MatchPointPill", MouseFilter = MouseFilterEnum.Pass, Visible = false };
        _matchPointPlate = new StyleBoxFlat { BgColor = new Color(VCardSeatBadgePresentation.InkHex), BorderColor = MatchPointGold,
            ContentMarginLeft = 9, ContentMarginRight = 9, ContentMarginTop = 0, ContentMarginBottom = 1,
            ShadowColor = MatchPointGold with { A = .35f }, ShadowSize = 5 };
        _matchPointPlate.SetBorderWidthAll(2); _matchPointPlate.SetCornerRadiusAll(9);
        _matchPoint.AddThemeStyleboxOverride("panel", _matchPointPlate);
        _matchPointText = new Label { Name = "MatchPointText", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        _matchPointText.AddThemeFontSizeOverride("font_size", 12); _matchPointText.AddThemeColorOverride("font_color", MatchPointGold);
        _matchPoint.AddChild(_matchPointText); AddChild(_matchPoint);
        _matchPoint.Resized += PlaceMatchPoint;
    }

    private void ApplyMatchPoint(PlayerView view, bool viewer)
    {
        var (near, far) = VCardMoments.MatchPoint(view, _goal);
        _atMatchPoint = viewer ? near : far;
        ShowMatchPoint();
    }

    private void ShowMatchPoint() => _matchPoint.Visible = AtMatchPoint;

    private void RefreshMatchPointLanguage()
    {
        _matchPointText.Text = Localization.UiLocalization.Text("match.vcard.match_point");
        _matchPoint.TooltipText = Localization.UiLocalization.Text("match.vcard.match_point_help");
        PlaceMatchPoint();
    }

    /// <summary>On top of the ring, where nothing else sits: the LIVE pill takes the bottom.</summary>
    private void PlaceMatchPoint()
    {
        var size = _matchPoint.GetCombinedMinimumSize();
        _matchPoint.Size = size;
        _matchPoint.Position = new Vector2(RingCenter.X - size.X / 2, RingCenter.Y - RingRadius - size.Y / 2 - 3);
    }

    /// <summary>
    /// Shows the score from before the point just won, until <see cref="Strike"/>. False when no point was just won here.
    /// </summary>
    public bool HoldPoint()
    {
        if (_held is not null) return true;
        if (_wonFrom is not { } from || !Celebrating) return false;
        _held = (_score.Text, _segments, _delta.Text);
        _score.Text = VCardSeatBadgePresentation.ScoreText(from);
        _segments = VCardSeatBadgePresentation.Segments(from, _goal);
        _age = CelebrationSeconds; _celebratedSegment = -1; _delta.Visible = false; _score.Scale = Vector2.One;
        Celebrations--;
        ShowMatchPoint(); UpdateProcessing(); QueueRedraw();
        return true;
    }

    /// <summary>The held point lands: the number, its light and the "+1" come with a strike through the ring.</summary>
    public void Strike()
    {
        if (_held is not { } held) return;
        _held = null;
        _score.Text = held.Text; _segments = held.Segments;
        _age = 0; _celebratedSegment = Math.Min(_segments.Lit, Math.Max(1, _segments.Total)) - 1;
        _delta.Text = held.Delta; _delta.Visible = held.Delta.Length > 0; _delta.Modulate = Colors.White; _delta.Position = DeltaOrigin;
        Celebrations++; Strikes++;
        _strikeAge = _reduced ? StrikeSeconds : 0;
        ShowMatchPoint(); UpdateProcessing(); QueueRedraw();
    }

    private void StepStrike(float delta)
    {
        if (_strikeAge >= StrikeSeconds) return;
        _strikeAge += delta; QueueRedraw();
    }

    /// <summary>The light still to win that would win the match: gold and steady. False when this light is not it.</summary>
    private bool MatchPointLight(float from, float to)
    {
        if (!AtMatchPoint) return false;
        DrawArc(RingCenter, RingRadius, from, to, 24, MatchPointGold with { A = .30f }, 13, true);
        DrawArc(RingCenter, RingRadius, from, to, 24, MatchPointGold with { A = .55f }, 8, true);
        DrawArc(RingCenter, RingRadius + 4, from, to, 24, MatchPointGold, 1.5f, true);
        DrawArc(RingCenter, RingRadius - 4, from, to, 24, MatchPointGold, 1.5f, true);
        return true;
    }

    /// <summary>The landing point's strike: a white flash in the ring and a wave running out of it.</summary>
    private void DrawStrike()
    {
        if (_strikeAge >= StrikeSeconds) return;
        var t = Mathf.Clamp(_strikeAge / StrikeSeconds, 0, 1); var fade = 1 - t;
        DrawCircle(RingCenter, DiscRadius, Colors.White with { A = .55f * fade * fade });
        DrawArc(RingCenter, RingRadius + 4 + 34 * t, 0, Mathf.Tau, 72, Colors.White with { A = .9f * fade }, 6 * fade + 1, true);
        DrawArc(RingCenter, RingRadius + 2 + 18 * t, 0, Mathf.Tau, 72, _seat with { A = .8f * fade }, 9 * fade + 1, true);
    }
}
