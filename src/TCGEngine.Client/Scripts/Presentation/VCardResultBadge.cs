// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// VCard's own badge on the result screen, in place of the shared result emblem: every seat's final points as its
/// live ring (the viewer's cyan ring first, the opponent's pink one beside it), lit up to the format's goal, and the
/// winner the server announced marked with a star and a WINNER pill.
/// </summary>
/// <remarks>
/// <para>
/// <b>Shows, never decides.</b> The rings and the winner come from <see cref="ResultPresentation"/> (the received
/// conclusion and the last view); the goal from the format record, as the seat badge reads it. The heading, the
/// standings and the server's line below stay as the result screen draws them for every game.
/// </para>
/// <para>
/// <b>Motion.</b> The lights come on one after another once, in the profile's intro time; with reduced motion or
/// the lowest quality the settled badge is drawn at once and nothing runs per frame.
/// </para>
/// </remarks>
public partial class VCardResultBadge : Control
{
    private const float IntroSeconds = .9f;
    private IReadOnlyList<VCardSeatBadgePresentation.ResultRing> _rings = [];
    private readonly List<Label> _scores = new();
    private readonly List<PanelContainer> _pills = new();
    private Label _final = null!;
    private StyleBoxFlat _pillPlate = null!;
    private float _progress = 1;
    private static readonly Vector2[] Quad = new Vector2[4];

    private VCardResultPoster _poster = null!;

    public float Progress => _progress;
    /// <summary>The two VTubers behind the rings.</summary>
    public VCardResultPoster Poster => _poster;
    /// <summary>The game whose picture folder the poster reads; null shows its lights alone.</summary>
    public string? PictureGame { get; set; }
    public int EntranceCount { get; private set; }
    public IReadOnlyList<VCardSeatBadgePresentation.ResultRing> Rings => _rings;
    /// <summary>The numbers the rings show, in ring order.</summary>
    public IReadOnlyList<string> DisplayedScores => _scores.Take(_rings.Count).Select(label => label.Text).ToArray();
    /// <summary>The ring index that carries the WINNER pill, or -1.</summary>
    public int WinnerPill => _pills.FindIndex(pill => pill.Visible);

    public override void _Ready()
    {
        // Hovering the rings names each seat's final points against the goal (its tooltip); nothing else to press here.
        MouseFilter = MouseFilterEnum.Pass; Resized += Layout; SetProcess(false);
        _poster = new VCardResultPoster { Name = "Poster" }; AddChild(_poster); _poster.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _final = new Label { Name = "ResultFinal", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        _final.AddThemeFontSizeOverride("font_size", 12); _final.AddThemeColorOverride("font_color", new Color("e6eef6"));
        _final.AddThemeColorOverride("font_outline_color", new Color(VCardSeatBadgePresentation.InkHex)); _final.AddThemeConstantOverride("outline_size", 10);
        AddChild(_final);
        _pillPlate = new StyleBoxFlat { BgColor = new Color(VCardSeatBadgePresentation.LiveHex), BorderColor = new Color(1, 1, 1, .85f),
            ContentMarginLeft = 9, ContentMarginRight = 9, ContentMarginTop = 0, ContentMarginBottom = 1,
            ShadowColor = new Color(VCardSeatBadgePresentation.LiveHex) with { A = .4f }, ShadowSize = 6 };
        _pillPlate.SetBorderWidthAll(1); _pillPlate.SetCornerRadiusAll(9);
    }

    public void Present(IReadOnlyList<VCardSeatBadgePresentation.ResultRing> rings, bool reduced, int quality, bool entrance)
    {
        _rings = rings;
        while (_scores.Count < rings.Count)
        {
            var score = new Label { Name = "RingScore" + _scores.Count, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
            score.AddThemeColorOverride("font_color", Colors.White);
            score.AddThemeColorOverride("font_outline_color", new Color(VCardSeatBadgePresentation.InkHex)); score.AddThemeConstantOverride("outline_size", 6);
            AddChild(score); _scores.Add(score);
            var pill = new PanelContainer { Name = "WinnerPill" + _pills.Count, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            pill.AddThemeStyleboxOverride("panel", _pillPlate);
            var text = new Label { Name = "Text", HorizontalAlignment = HorizontalAlignment.Center, AutoTranslateMode = AutoTranslateModeEnum.Disabled,
                MouseFilter = MouseFilterEnum.Ignore };
            text.AddThemeFontSizeOverride("font_size", 11); text.AddThemeColorOverride("font_color", Colors.White);
            pill.AddChild(text); AddChild(pill); _pills.Add(pill);
        }
        for (var i = 0; i < _scores.Count; i++)
        {
            var shown = i < rings.Count;
            _scores[i].Visible = shown; _pills[i].Visible = shown && rings[i].IsWinner;
            if (shown) _scores[i].Text = rings[i].Score;
        }
        if (entrance) EntranceCount++;
        if (entrance && !reduced && quality > 0) _progress = 0;
        else if (reduced || quality == 0) _progress = 1;
        _poster.Present(rings, PictureGame); _poster.Progress = _progress;
        SetProcess(_progress < 1);
        RefreshLanguage(); Layout(); QueueRedraw();
    }

    public void RefreshLanguage()
    {
        if (_final is null) return;
        _final.Text = UiLocalization.Text(VCardSeatBadgePresentation.ResultFinalKey);
        for (var i = 0; i < _pills.Count; i++)
            _pills[i].GetNode<Label>("Text").Text = "★ " + UiLocalization.Text(VCardSeatBadgePresentation.ResultWinnerKey);
        TooltipText = string.Join("\n", _rings.Select(ring => UiLocalization.Text(VCardSeatBadgePresentation.ResultRingHelpKey,
            ring.Name, ring.Score, ring.Segments.Total)));
        Layout();
    }

    public override void _Process(double delta)
    {
        _progress = Math.Min(1, _progress + (float)delta / IntroSeconds);
        _poster.Progress = _progress;
        QueueRedraw(); if (_progress >= 1) SetProcess(false);
    }

    private float Radius => Math.Max(16, Math.Min(Size.Y * .22f, 52));

    private Vector2 Centre(int index)
    {
        // Two rings take the outer lower corners, where they leave both faces free; more of them share the width evenly.
        var x = _rings.Count == 2 ? (index == 0 ? Radius + 34 : Size.X - Radius - 34) : Size.X * (index + .5f) / Math.Max(1, _rings.Count);
        return new Vector2(x, Size.Y - Radius - 24);
    }

    private void Layout()
    {
        if (_final is null) return;
        var radius = Radius;
        for (var i = 0; i < _rings.Count && i < _scores.Count; i++)
        {
            var centre = Centre(i);
            _scores[i].AddThemeFontSizeOverride("font_size", (int)(radius * (_rings[i].Score.Length > 3 ? .5f : .78f)));
            _scores[i].Size = new Vector2(radius * 2, radius * 1.2f); _scores[i].Position = centre - _scores[i].Size / 2;
            var pill = _pills[i]; var size = pill.GetCombinedMinimumSize(); pill.Size = size;
            pill.Position = new Vector2(centre.X - size.X / 2, centre.Y + radius - size.Y / 2 + 4);
        }
        var finalSize = _final.GetCombinedMinimumSize();
        _final.Size = new Vector2(Math.Max(finalSize.X, 60), finalSize.Y);
        var top = Size.Y - _final.Size.Y - 6;
        // The poster's dividing light runs from (centre + slant, 0) to (centre - slant, bottom); the label stands just right
        // of where that line crosses its top edge, so the line never cuts through the word.
        var slant = Size.Y * .12f; var line = Size.X / 2 + slant - 2 * slant * (top / Math.Max(1, Size.Y));
        _final.Position = new Vector2(_rings.Count == 2 ? line + 10 : Size.X / 2 - _final.Size.X / 2, top);
        _final.Visible = _rings.Count == 2;
    }

    public override void _Draw()
    {
        var radius = Radius; var ease = Mathf.SmoothStep(0, 1, _progress);
        var ink = new Color(VCardSeatBadgePresentation.InkHex); var dim = new Color(VCardSeatBadgePresentation.DimHex);
        var spark = new Color(VCardSeatBadgePresentation.SparkHex);
        for (var r = 0; r < _rings.Count; r++)
        {
            var ring = _rings[r]; var centre = Centre(r);
            var seat = new Color(VCardSeatBadgePresentation.SeatHex(ring.Side));
            var strength = ring.IsWinner ? 1f : .55f;
            DrawCircle(centre, radius + 12, seat with { A = .06f * strength + .04f });
            DrawCircle(centre, radius + 6, seat with { A = .10f * strength });
            DrawCircle(centre, radius * .8f, ink);
            DrawCircle(centre, radius * .8f, seat with { A = .14f * strength });
            Sparkle(centre + new Vector2(0, -radius * .12f), radius * .45f, seat.Lightened(.3f) with { A = .30f * strength });
            DrawArc(centre, radius, 0, Mathf.Tau, 72, ink, radius * .22f, true);
            var total = ring.Segments.Total;
            // The lights come on one after another during the entrance; settled, they show the final points.
            var shownLit = Mathf.Min(ring.Segments.Lit, (int)Mathf.Floor(ring.Segments.Lit * ease + .0001f));
            if (total == 0) DrawArc(centre, radius, 0, Mathf.Tau, 72, seat with { A = .8f * strength }, 3, true);
            var span = total == 0 ? 0 : Mathf.Tau / total; var gap = total <= 1 ? 0 : total <= 3 ? .2f : .16f;
            for (var i = 0; i < total; i++)
            {
                var from = -Mathf.Pi / 2 + i * span + gap / 2; var to = from + span - gap;
                if (total == 1) { from = -Mathf.Pi / 2; to = from + Mathf.Tau; }
                if (i >= shownLit)
                {
                    DrawArc(centre, radius, from, to, 24, dim, radius * .13f, true);
                    continue;
                }
                DrawArc(centre, radius, from, to, 24, seat with { A = .35f * strength }, radius * .24f, true);
                DrawArc(centre, radius, from, to, 24, ring.IsWinner ? seat : seat.Darkened(.25f), radius * .13f, true);
                DrawArc(centre, radius, from, to, 24, Colors.White with { A = .7f * strength }, 1.5f, true);
            }
            DrawArc(centre, radius * .8f + 1, 0, Mathf.Tau, 64, seat with { A = .85f * strength }, 1.5f, true);
            if (ring.IsWinner)
            {
                // The winner's star above the ring, and a ring of small stars once the entrance has settled.
                Sparkle(centre + new Vector2(0, -radius - 11), 9 * (.6f + .4f * ease), spark);
                for (var i = 0; i < 10; i++)
                {
                    var angle = -Mathf.Pi / 2 + Mathf.Tau * (i + .5f) / 10;
                    Sparkle(centre + Vector2.FromAngle(angle) * (radius + 9), 2.6f * ease, Colors.White with { A = .75f * ease });
                }
            }
        }
    }

    private void Sparkle(Vector2 centre, float radius, Color color)
    {
        // The first eased frames make a star too small to triangulate; nobody could see it either.
        if (radius < .5f) return;
        var thin = radius * .22f;
        Quad[0] = centre + new Vector2(0, -radius); Quad[1] = centre + new Vector2(thin, 0); Quad[2] = centre + new Vector2(0, radius); Quad[3] = centre + new Vector2(-thin, 0);
        DrawColoredPolygon(Quad, color);
        Quad[0] = centre + new Vector2(-radius, 0); Quad[1] = centre + new Vector2(0, -thin); Quad[2] = centre + new Vector2(radius, 0); Quad[3] = centre + new Vector2(0, thin);
        DrawColoredPolygon(Quad, color);
    }

    public override void _ExitTree() => _pillPlate?.Dispose();
}
