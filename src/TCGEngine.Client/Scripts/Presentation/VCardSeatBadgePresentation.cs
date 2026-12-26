// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Which half of the VCard stage a seat sits on, seen from the viewer.</summary>
public enum VCardSeatSide { Near, Far }

/// <summary>What the inside of a VCard seat badge shows behind its number.</summary>
public enum VCardPortraitSource { Picture, Emblem }

/// <summary>The lights of a VCard live ring: one per point of the format's goal, the won ones lit.</summary>
public readonly record struct VCardRingSegments(int Total, int Lit)
{
    /// <summary>Every light is lit: the seat has reached the goal.</summary>
    public bool Complete => Total > 0 && Lit >= Total;
}

/// <summary>
/// The pure half of VCard's seat badge, its result badge and its seat panel: colours as hex strings, the ring's
/// lights, the LIVE state, which picture the badge shows and the catalogue keys of its words.
/// </summary>
/// <remarks>
/// <para>
/// <b>Display only.</b> Every value here is read from a received <see cref="PlayerView"/> and the format record
/// compiled into the client. A lit light says how many points the view reports, never whether a point is due; the
/// LIVE pill says whose turn the view names, never who may act (that is in the offers).
/// </para>
/// <para>
/// <b>The goal comes from the format, not the view.</b> <see cref="ScoreView"/> carries no target; the seat panel
/// already reads "goal 3" from <c>VCardFormat.PointsToWin</c> (<c>MatchScreen.Hud</c>), and the ring follows the
/// same record. Without a known format the ring has no lights rather than guessed ones.
/// </para>
/// <para>
/// <b>Godot-free.</b> This file is linked into <c>TCGEngine.Client.Tests</c>; colours stay hex strings here and
/// become <c>Color</c> in the Godot-side badge (<c>VCardSeatBadge</c>, <c>VCardResultBadge</c>).
/// </para>
/// </remarks>
public static class VCardSeatBadgePresentation
{
    /// <summary>The near seat (the viewer's half of the stage): cyan, as the stage's near outline.</summary>
    public const string NearHex = "5fd6ff";
    /// <summary>The far seat: pink, as the stage's far outline.</summary>
    public const string FarHex = "ff5f93";
    /// <summary>The ON AIR red of the LIVE pill: the same for both seats, the seat colour stays on the ring.</summary>
    public const string LiveHex = "ff2f6d";
    /// <summary>The badge's inner disc and the seat panel's plate: the brand navy, a shade darker.</summary>
    public const string InkHex = "06131f";
    /// <summary>A light that is not lit yet.</summary>
    public const string DimHex = "24384c";
    /// <summary>The highlight of a point just won.</summary>
    public const string SparkHex = "fff4c2";

    /// <summary>More lights than this would no longer read as lights; no VCard format comes near it.</summary>
    public const int MaximumSegments = 12;

    /// <summary>The catalogue keys this file's surfaces print (all five catalogues carry each).</summary>
    public const string LiveKey = "match.vcard.live";
    public const string LiveHelpKey = "match.vcard.live_help";
    /// <summary>The pill of the seat that answers in the other seat's turn (<see cref="VCardResponseWindow.Answering"/>).</summary>
    public const string AnsweringKey = "match.vcard.answering";
    public const string AnsweringHelpKey = "match.vcard.answering_help";
    public const string ActingRoleKey = "match.seat.role.vcard_acting";
    public const string TurnYouKey = "match.turn.vcard_you";
    public const string TurnOtherKey = "match.turn.vcard_other";
    public const string ResultFinalKey = "result.vcard.final";
    /// <summary>The winner pill reuses the standings' word for the winner, so both say the same.</summary>
    public const string ResultWinnerKey = "result.standing.winner";
    public const string ResultRingHelpKey = "result.vcard.ring_help";

    /// <summary>Every key above, for the catalogue tests.</summary>
    public static IReadOnlyList<string> TextKeys { get; } =
        [LiveKey, LiveHelpKey, AnsweringKey, AnsweringHelpKey, ActingRoleKey, TurnYouKey, TurnOtherKey, ResultFinalKey, ResultWinnerKey, ResultRingHelpKey];

    /// <summary>The viewer's seat is the near half; every other seat the far half (as <c>MatchScreen</c> places the panels).</summary>
    public static VCardSeatSide SideOf(PlayerView view, PlayerId player) => player == view.Viewer ? VCardSeatSide.Near : VCardSeatSide.Far;

    public static string SeatHex(VCardSeatSide side) => side == VCardSeatSide.Near ? NearHex : FarHex;

    /// <summary>The ring's lights for the points a view shows and the format's goal; hidden points light nothing.</summary>
    public static VCardRingSegments Segments(int? points, int? goal)
    {
        var total = goal is > 0 ? Math.Min(goal.Value, MaximumSegments) : 0;
        var lit = points is > 0 ? Math.Min(points.Value, total) : 0;
        return new VCardRingSegments(total, lit);
    }

    /// <summary>The number in the middle of the ring: the points as received, "?" when the view hides them.</summary>
    public static string ScoreText(int? points) =>
        points?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "?";

    /// <summary>
    /// The LIVE pill: on while the view names this seat's turn and the match is still running. A seat that lost
    /// is never live, and a finished match has nobody on stage.
    /// </summary>
    public static bool IsLive(PlayerView view, PlayerViewEntry player) =>
        view.Outcome is null && !player.HasLost && player.Id.IsValid && view.ActivePlayer == player.Id;

    /// <summary>A point was won between two shown values (the celebration); a reveal or a loss is not one.</summary>
    public static bool PointWon(int? before, int? after) => before.HasValue && after.HasValue && after.Value > before.Value;

    /// <summary>The seat's Active VTuber as far as the view discloses it: the revealed card on its Active Spot, or null.</summary>
    public static CardView? ActiveVTuber(PlayerView view, PlayerId player)
    {
        var spot = view.Zones.FirstOrDefault(zone => zone.Zone.Kind == ZoneKind.ActiveSpot && zone.Zone.Owner == player);
        var shown = spot?.Cards.LastOrDefault(card => card.Revealed);
        return shown is null ? null : view.AllKnownCards.FirstOrDefault(card => card.Id == shown.Id);
    }

    /// <summary>The picture-store key of a disclosed card (its printing when the view carries one).</summary>
    public static CardImageKey? PictureKey(CardView? card) =>
        card is null || string.IsNullOrWhiteSpace(card.Name) ? null
            : new CardImageKey(card.Name, card.SetCode ?? string.Empty, card.CollectorNumber ?? string.Empty);

    /// <summary>
    /// The picture is shown only when the stored picture that is loaded belongs to the VTuber on stage now; a
    /// picture of the previous VTuber, or none at all, gives the element emblem.
    /// </summary>
    public static VCardPortraitSource Source(CardImageKey? wanted, CardImageKey? loaded) =>
        wanted is { } key && loaded is { } have && key == have ? VCardPortraitSource.Picture : VCardPortraitSource.Emblem;

    /// <summary>The emblem's colour: the Active VTuber's element glow, or the seat colour without one.</summary>
    public static string EmblemHex(CardView? card, VCardSeatSide side) =>
        card is not null && VCardElements.Of(VCardElements.ElementOf(card)) is { } colours ? colours.Glow : SeatHex(side);

    /// <summary>
    /// The seat role in VCard's words: VCard has turns, not a priority pass. The seat whose turn it is reads
    /// "turn" (its LIVE pill says the same), another seat that may act reads "acting". Every other role
    /// (decision, lost) is kept as it is.
    /// </summary>
    public static string? RoleKey(string? sharedKey) => sharedKey switch
    {
        "match.seat.role.active_priority" => "match.seat.role.active",
        "match.seat.role.priority" => ActingRoleKey,
        _ => sharedKey,
    };

    /// <summary>
    /// The rail's status line at a VCard table (<see cref="PlayerHudPresentation.TurnStatus"/>): a priority table's "you have
    /// priority" becomes "your move", "priority · name" becomes "on stage · name". Decisions, a lost seat and the
    /// finished match keep their words. The result is the suffix of a <c>match.turn.*</c> key.
    /// </summary>
    public static string TurnRole(string role) => role switch
    {
        "priority_you" => "vcard_you",
        "priority_other" => "vcard_other",
        _ => role,
    };

    /// <summary>One seat of the VCard result badge, with the VTuber the final view shows on its Active Spot.</summary>
    public sealed record ResultRing(PlayerId Id, string Name, string Score, VCardSeatSide Side, VCardRingSegments Segments, bool IsWinner,
        CardImageKey? Picture = null, string VTuber = "");

    /// <summary>
    /// The result badge's rings, the viewer's (near, cyan) first: the final points of each seat as its ring,
    /// lit up to the goal, and the winner as the server announced it (<see cref="ResultStanding.IsWinner"/>).
    /// </summary>
    public static IReadOnlyList<ResultRing> ResultRings(PlayerView view, ResultPresentation result, int? goal) =>
        result.Standings
            .OrderBy(row => row.IsViewer ? 0 : 1)
            .Select(row =>
            {
                int? points = int.TryParse(row.Score, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : null;
                var side = row.IsViewer || (!result.Standings.Any(other => other.IsViewer) && row.Id == view.Players.FirstOrDefault()?.Id)
                    ? VCardSeatSide.Near : VCardSeatSide.Far;
                var live = ActiveVTuber(view, row.Id);
                return new ResultRing(row.Id, row.Name, row.Score, side, Segments(points, goal), row.IsWinner, PictureKey(live), live?.Name ?? "");
            })
            .ToArray();
}
