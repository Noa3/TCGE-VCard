// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>A card that has just come to lie on the VCard stage.</summary>
/// <param name="Element">The element it prints when the table shows its face; null for a face-down card and one without an element.</param>
/// <param name="Hidden">It lies face down, for its owner as well: nothing about it may show, not even to the player who knows it.</param>
public readonly record struct StageLanding(CardInstanceId Card, ZoneId Zone, StageWaveSize Size, string? Element, bool Hidden);

/// <summary>
/// Reads out of two received views which cards landed on the VCard stage, which turned face up there, and who gained a
/// point: what the floor answers with its waves.
/// </summary>
/// <remarks>
/// The landings are the card flights' own reading (<see cref="CardTravels.Between"/>), so floor and flights never disagree,
/// plus a VTuber that steps from the Backstage onto the live stage. The first view, a rejoin (<c>baseline</c>) and the same
/// view shown again give nothing. A face-down card has one size and no element whatever it is.
/// </remarks>
public static class VCardStageLandings
{
    /// <summary>The ring of a face-down card.</summary>
    public const string NeutralTone = "d6dfe9";

    public static IReadOnlyList<StageLanding> Between(PlayerView? before, PlayerView now, bool baseline)
    {
        if (before is null || baseline || ReferenceEquals(before, now)) return Array.Empty<StageLanding>();
        var landed = CardTravels.Between(before, now).Where(travel => travel.To is { Place: TravelPlace.Board, Card: not null } && VCardStageLayout.IsStageZone(travel.To.Zone.Kind))
            .Select(travel => (Card: travel.To.Card!.Value, travel.To.Zone)).ToList();
        var were = Live(before);
        foreach (var (card, zone) in Live(now))
            if (!were.Contains((card, zone)) && landed.All(entry => entry.Card != card) && Backstage(before).Contains((card, zone.Owner))) landed.Add((card, zone));
        return landed.Select(entry => Describe(now, entry.Card, entry.Zone)).ToArray();

        static HashSet<(CardInstanceId Card, ZoneId Zone)> Live(PlayerView view) =>
            view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.ActiveSpot).SelectMany(zone => zone.Cards.Select(card => (card.Id, zone.Zone))).ToHashSet();
        static HashSet<(CardInstanceId Card, PlayerId? Owner)> Backstage(PlayerView view) =>
            view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Backstage).SelectMany(zone => zone.Cards.Select(card => (card.Id, zone.Zone.Owner))).ToHashSet();
    }

    /// <summary>A card of the stage as its ring shows it.</summary>
    public static StageLanding Describe(PlayerView view, CardInstanceId id, ZoneId zone)
    {
        var shown = view.Zones.FirstOrDefault(entry => entry.Zone == zone)?.Cards.FirstOrDefault(card => card.Id == id) is { Revealed: true };
        var card = shown ? view.AllKnownCards.FirstOrDefault(known => known.Id == id) : null;
        var hidden = card is null || VCardStageCues.IsFaceDown(card);
        var size = zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage or ZoneKind.WorldZone ? StageWaveSize.Large : StageWaveSize.Small;
        return new(id, zone, size, hidden ? null : VCardElements.ElementOf(card!), hidden);
    }

    /// <summary>The ring's colour: neutral for a face-down card, else the card's element, else its seat's colour.</summary>
    public static string Tone(StageLanding landing, string seat) =>
        landing.Hidden ? NeutralTone : VCardElements.Of(landing.Element)?.Glow ?? seat;

    /// <summary>The seat whose score rose between two views of the same match, or null when none or more than one did.</summary>
    public static PlayerId? Point(PlayerView? before, PlayerView now, bool baseline)
    {
        if (before is null || baseline || before.Viewer != now.Viewer || before.Outcome is not null) return null;
        PlayerId? scored = null;
        foreach (var player in now.Players)
        {
            if (before.Players.FirstOrDefault(old => old.Id == player.Id) is not { } old || player.Score <= old.Score) continue;
            if (scored is not null) return null;
            scored = player.Id;
        }
        return scored;
    }
}
