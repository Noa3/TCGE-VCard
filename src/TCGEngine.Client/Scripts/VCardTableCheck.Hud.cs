// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The VCard seat badge and result badge, checked on the real match this check plays: every view the check shows
/// is also read off the seat panels (<see cref="LookAtHud"/>), and the finished match is put on the real result
/// screen once (<see cref="CheckHudVerdicts"/>).
/// </summary>
/// <remarks>
/// What is asserted, per shown view: no <see cref="LifeCrest"/> anywhere in the VCard match screen; each seat's
/// <c>Crest</c> is a <see cref="VCardSeatBadge"/> in its seat colour (near cyan, far pink, also sampled on screen);
/// the number and the lit lights are the view's points against the format's goal; the LIVE pill is on exactly for
/// the seat whose turn the view names; a point won since the seat's last shown view starts the celebration with
/// "+n"; and the inside shows the stored picture of the Active VTuber exactly when the picture folder holds it.
/// Over the match: both seats were LIVE at some point and a point was celebrated. On the result screen: VCard's
/// badge instead of the shared emblem, one ring per seat with the final points, the viewer's ring first and the
/// WINNER pill on the announced winner.
/// </remarks>
public partial class VCardTableCheck
{
    private readonly Dictionary<PlayerId, int?> _hudScores = new();
    private readonly Dictionary<PlayerId, int> _hudCelebrations = new();
    private readonly HashSet<PlayerId> _hudLiveSeats = new();

    /// <summary>
    /// Takes what the badges show now as the reference for the next shown view, after views were applied to the
    /// screen without <see cref="Show"/> (the stage half applies the steps of its own match directly): a badge
    /// celebrates every point it sees, so a reference that missed those views would expect the wrong celebration.
    /// </summary>
    private void ResyncHud(PlayerView view)
    {
        foreach (var player in view.Players)
        {
            var path = $"{(player.Id == view.Viewer ? "Player" : "Opponent")}/PlayerHud_{player.Id.Value}/Crest";
            if (_screen.GetNodeOrNull<VCardSeatBadge>(path) is not { } badge) continue;
            _hudScores[player.Id] = player.Score; _hudCelebrations[player.Id] = badge.Celebrations;
        }
    }
    private int _hudShows, _hudPointsCelebrated, _hudPictures, _hudEmblems;
    private PlayerView? _hudFinalView;
    private readonly CardArtworkFiles _hudFiles = new();

    /// <summary>Reads the seat panels after a view was shown (called from <c>Show</c>).</summary>
    private async Task LookAtHud(PlayerView view)
    {
        // In a build with other games the stage half also shows the same screen as another game's table, whose crest
        // belongs there, so only views of a VCard table are judged.
        if (((ICardArtworkContext)_screen).ArtworkGameId != VCardOffer.GameId) return;
        _hudShows++;
        if (view.Outcome is not null) _hudFinalView = view;
        var crests = new List<LifeCrest>(); Collect(_screen, crests);
        Check(crests.Count == 0, $"HUD view {_hudShows}: no life crest anywhere in the VCard match ({crests.Count} found)");
        var goal = VCardFormat.Standard.PointsToWin;
        // The rail speaks VCard too: no "priority" line of another game at a VCard table.
        var banner = _screen.GetNode<TurnBanner>("Rail/Content/Turn");
        var priorityLines = view.Players.Select(player => UiLocalization.Text("match.turn.priority_other", player.DisplayName))
            .Append(UiLocalization.Text("match.turn.priority_you")).ToArray();
        Check(!priorityLines.Contains(banner.PriorityCaption),
            $"HUD view {_hudShows}: the rail's status line is VCard's, not a priority line ({banner.PriorityCaption})");
        using var image = GetViewport().GetTexture().GetImage();
        var scale = image.GetWidth() / GetViewport().GetVisibleRect().Size.X;
        foreach (var player in view.Players)
        {
            var path = $"{(player.Id == view.Viewer ? "Player" : "Opponent")}/PlayerHud_{player.Id.Value}/Crest";
            var badge = _screen.GetNodeOrNull<VCardSeatBadge>(path);
            Check(badge is not null && _screen.GetNodeOrNull<Control>(path) is VCardSeatBadge,
                $"HUD view {_hudShows}: seat {player.Id.Value}'s panel shows VCard's seat badge as its Crest");
            if (badge is null) continue;
            var points = player.Score;
            Check(badge.DisplayedScore == points.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    && badge.Segments == new VCardRingSegments(goal, Math.Min(points, goal)),
                $"HUD view {_hudShows}: seat {player.Id.Value} shows {points} point(s) as the number and {Math.Min(points, goal)} of {goal} lit lights ({badge.DisplayedScore}, {badge.Segments})");
            var near = player.Id == view.Viewer;
            Check(badge.Side == (near ? VCardSeatSide.Near : VCardSeatSide.Far)
                    && badge.SeatColor == new Color(near ? VCardSeatBadgePresentation.NearHex : VCardSeatBadgePresentation.FarHex),
                $"HUD view {_hudShows}: seat {player.Id.Value}'s ring is in its seat colour ({(near ? "near, cyan" : "far, pink")})");
            // The seat panel's role row in VCard's words: never another game's "priority".
            var roles = _screen.GetNode<Label>(path[..^"/Crest".Length] + "/Roles");
            Check(!roles.Visible || !roles.Text.Contains(UiLocalization.Text("match.seat.role.priority"), StringComparison.Ordinal),
                $"HUD view {_hudShows}: seat {player.Id.Value}'s role row reads VCard's words ({roles.Text})");
            var live = view.Outcome is null && view.ActivePlayer == player.Id && !player.HasLost;
            var pill = badge.GetNode<Control>("LivePill");
            Check(badge.IsLive == live && pill.IsVisibleInTree() == live
                    && (!live || pill.GetNode<Label>("LiveText").Text.Contains(UiLocalization.Text(VCardSeatBadgePresentation.LiveKey), StringComparison.Ordinal)),
                $"HUD view {_hudShows}: the LIVE pill of seat {player.Id.Value} is {(live ? "on" : "off")} (active seat {view.ActivePlayer.Value})");
            if (live) _hudLiveSeats.Add(player.Id);
            // The celebration lasts 1.5 s and the check waits a frame count, so its start is read off the badge's counter.
            if (_hudScores.TryGetValue(player.Id, out var before) && before is { } was && points > was)
            {
                Check(badge.Celebrations == _hudCelebrations.GetValueOrDefault(player.Id) + 1
                        && badge.LastCelebration == "+" + (points - was).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    $"HUD view {_hudShows}: seat {player.Id.Value} won a point ({was} -> {points}) and its badge celebrated it ({badge.LastCelebration}, celebration {badge.Celebrations} after {_hudCelebrations.GetValueOrDefault(player.Id)})");
                _hudPointsCelebrated++;
            }
            else
                Check(badge.Celebrations == _hudCelebrations.GetValueOrDefault(player.Id),
                    $"HUD view {_hudShows}: seat {player.Id.Value} won no point since its last shown view and its badge celebrated nothing ({badge.Celebrations} celebration(s))");
            _hudScores[player.Id] = points; _hudCelebrations[player.Id] = badge.Celebrations;

            // The inside: the Active VTuber's stored print when the folder holds it, its element emblem otherwise.
            var active = VCardSeatBadgePresentation.ActiveVTuber(view, player.Id);
            var key = VCardSeatBadgePresentation.PictureKey(active);
            var stored = key is { } wanted && _hudFiles.Read(System.IO.Path.Combine(CardImageLoader.CaptureRootPreparation()(), VCardOffer.GameId), wanted) is not null;
            if (stored) await WaitForPicture(badge, key!.Value);
            Check(badge.PortraitSource == (stored ? VCardPortraitSource.Picture : VCardPortraitSource.Emblem)
                    && (!stored || badge.LoadedPicture == key),
                $"HUD view {_hudShows}: seat {player.Id.Value}'s badge shows {(stored ? "the stored picture of " + active!.Name : active is null ? "the emblem (no Active VTuber)" : "the element emblem of " + active.Name + " (no stored picture)")}");
            if (stored) _hudPictures++; else if (active is not null) _hudEmblems++;

            // On screen: the first light is drawn lit in the seat colour, or dark while no point is won.
            var segment = Mathf.Tau / goal;
            var spot = badge.GetGlobalRect().Position + VCardSeatBadge.RingCenter
                + Vector2.FromAngle(-Mathf.Pi / 2 + segment / 2) * (VCardSeatBadge.RingRadius + 3); // beside the light's white core
            var pixel = image.GetPixel((int)(spot.X * scale), (int)(spot.Y * scale));
            var litColour = near ? pixel.B > pixel.R + .15f && pixel.G > .45f : pixel.R > pixel.B + .15f && pixel.R > .6f;
            // While a point just won is celebrated, its light shines in the spark colour instead (light, warm).
            var sparkling = badge.Celebrating && points == 1 && pixel.Luminance > .75f;
            Check(points > 0 ? litColour || sparkling : pixel.Luminance < .45f,
                $"HUD view {_hudShows}: seat {player.Id.Value}'s first light is drawn {(points > 0 ? "lit in the seat colour" : "unlit (dim)")} on screen ({pixel.ToHtml(false)})");
        }
    }

    private async Task WaitForPicture(VCardSeatBadge badge, CardImageKey key)
    {
        for (var i = 0; i < 120 && badge.LoadedPicture != key; i++) await Frames(1);
    }

    private static void Collect(Node node, List<LifeCrest> found)
    {
        if (node is LifeCrest crest) found.Add(crest);
        foreach (var child in node.GetChildren()) Collect(child, found);
    }

    /// <summary>What the whole match showed, and the finished match on the real result screen.</summary>
    private async Task CheckHudVerdicts()
    {
        Check(_hudShows > 0 && _hudLiveSeats.Count == 2,
            $"The LIVE pill followed the turn: both seats were on stage in the shown views ({_hudLiveSeats.Count} of 2 over {_hudShows} views)");
        Check(_hudPointsCelebrated > 0, $"A won point was celebrated on a seat badge ({_hudPointsCelebrated} time(s))");
        GD.Print($"VCARD_TABLE: HUD insides: {_hudPictures} picture(s), {_hudEmblems} emblem(s)");
        Check(_hudFinalView is not null, "The played match reached a result to put on the result screen");
        if (_hudFinalView is not { } final) return;

        var winner = final.Players.OrderByDescending(player => player.Score).First();
        var result = GD.Load<PackedScene>("res://Scenes/Match/MatchResultScreen.tscn").Instantiate<MatchResultScreen>();
        AddChild(result); result.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        try
        {
            var board = result.GetNode<MatchScreen>("Board");
            board.SetGameFormat(VCardFormat.Standard.Name); board.SetArtworkGame(VCardOffer.GameId);
            result.Configure(new TCGEngine.Server.MatchOverMessage { LobbyId = "vcard-check", Winners = [winner.DisplayName],
                Detail = winner.DisplayName + " won" }, final, host: true, participant: true, new ClientPreferences { ReducedMotion = true });
            await Frames(20);
            var badge = result.VCardBadge;
            Check(badge is not null && badge.IsVisibleInTree() && !result.Crest.IsVisibleInTree(),
                "The VCard result screen shows VCard's result badge instead of the shared result emblem");
            if (badge is null) return;
            var rings = badge.Rings;
            Check(rings.Count == final.Players.Count && rings[0].Id == final.Viewer && rings[0].Side == VCardSeatSide.Near
                    && rings.Skip(1).All(ring => ring.Side == VCardSeatSide.Far),
                $"The result badge has one ring per seat, the viewer's near ring first ({string.Join(", ", rings.Select(r => r.Id.Value + ":" + r.Side))})");
            Check(rings.All(ring => ring.Score == final.Players.Single(p => p.Id == ring.Id).Score.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    && ring.Segments.Total == VCardFormat.Standard.PointsToWin)
                    && badge.DisplayedScores.SequenceEqual(rings.Select(ring => ring.Score)),
                $"Each result ring shows its seat's final points against the goal ({string.Join(" : ", badge.DisplayedScores)})");
            var winnerIndex = rings.ToList().FindIndex(ring => ring.Id == winner.Id);
            Check(badge.WinnerPill == winnerIndex && rings.Count(ring => ring.IsWinner) == 1,
                $"The WINNER pill sits on the announced winner's ring (ring {badge.WinnerPill}, winner ring {winnerIndex})");
            Check(badge.GetNode<Label>("ResultFinal").Text == UiLocalization.Text(VCardSeatBadgePresentation.ResultFinalKey)
                    && badge.GetNode<Label>($"WinnerPill{winnerIndex}/Text").Text.Contains(UiLocalization.Text(VCardSeatBadgePresentation.ResultWinnerKey), StringComparison.Ordinal),
                "The result badge's words come from the catalogue in the check's language");
            var help = UiLocalization.Text(VCardSeatBadgePresentation.ResultRingHelpKey, rings[0].Name, rings[0].Score, rings[0].Segments.Total);
            Check(badge.MouseFilter != Control.MouseFilterEnum.Ignore && badge.TooltipText.Contains(help, StringComparison.Ordinal),
                $"Hovering the result badge names each seat's final points against the goal ({badge.TooltipText.Replace("\n", " | ", StringComparison.Ordinal)})");
            Check(badge.Progress >= 1 && !badge.IsProcessing(), "With reduced motion the result badge is drawn settled, nothing runs per frame");
            await Shot("07-result-badge");
        }
        finally
        {
            RemoveChild(result); result.QueueFree(); await Frames(4);
        }
    }
}
