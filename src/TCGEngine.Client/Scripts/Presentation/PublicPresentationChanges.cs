// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public enum BoardCueKind { Arrival, Reveal }
public readonly record struct BoardPresentationCue(CardInstanceId Card, BoardCueKind Kind);
public readonly record struct BoardDepartureCue(CardInstanceId Card, ZoneId Destination);
public sealed record PublicPresentationDelta(bool IsBaseline, IReadOnlyList<BoardPresentationCue> Cards, IReadOnlyList<StackItemId> AddedStack)
{
    public IReadOnlyList<BoardDepartureCue> PublicBoardDepartures { get; init; } = Array.Empty<BoardDepartureCue>();
    public IReadOnlyDictionary<ZoneId, IReadOnlySet<CardInstanceId>> PublicPileMembership { get; init; }
        = new Dictionary<ZoneId, IReadOnlySet<CardInstanceId>>();
    public IReadOnlyList<TableLink> StartedCombat { get; init; } = Array.Empty<TableLink>();
    public IReadOnlyList<TableLink> VisibleCombat { get; init; } = Array.Empty<TableLink>();
    public IReadOnlyList<ZoneId> PublicPileArrivals { get; init; } = Array.Empty<ZoneId>();
    public IReadOnlyList<ZoneId> DisclosedPublicPiles { get; init; } = Array.Empty<ZoneId>();
}

/// <summary>Observed public transitions, never a claim about casting, resolution or legality.</summary>
public static class PublicPresentationChanges
{
    public static PublicPresentationDelta Between(PlayerView? before, PlayerView now)
    {
        var reset = before is null || before.Viewer != now.Viewer || now.TurnNumber < before.TurnNumber ||
            before.Outcome is not null || now.Outcome is not null ||
            !before.Players.Select(p => p.Id).OrderBy(p => p.Value).SequenceEqual(now.Players.Select(p => p.Id).OrderBy(p => p.Value));
        if (reset) return new(true, Array.Empty<BoardPresentationCue>(), Array.Empty<StackItemId>());
        var previous = Board(before!); var current = Board(now);
        var oldDetails = before!.AllKnownCards.Select(c => c.Id).ToHashSet();
        var details = now.AllKnownCards.Select(c => c.Id).ToHashSet();
        var cues = new List<BoardPresentationCue>();
        foreach (var (id, shown) in current)
        {
            if (!shown || !details.Contains(id)) continue;
            if (!previous.TryGetValue(id, out var wasShown)) cues.Add(new(id, BoardCueKind.Arrival));
            else if (!wasShown || !oldDetails.Contains(id)) cues.Add(new(id, BoardCueKind.Reveal));
        }
        // A reveal is not evidence that combat just began. Require both snapshots to disclose
        // every card endpoint; the ordinary arrival/reveal cue owns newly visible cards.
        bool ContinuouslyPublic(TableEndpoint endpoint) => endpoint.Card is not { } id ||
            previous.GetValueOrDefault(id) && current.GetValueOrDefault(id) && oldDetails.Contains(id) && details.Contains(id);
        var oldCombat = TableConnections.FromView(before).ToHashSet();
        bool PublicNow(TableEndpoint endpoint) => endpoint.Card is not { } id || current.GetValueOrDefault(id) && details.Contains(id);
        // An attacked face-down card is a public place, not a public card: it counts when it lay there face-down before as well.
        static bool FaceDown(Dictionary<CardInstanceId, bool> board, TableLink link) =>
            link.Kind == TableLinkKind.Attack && link.To.Card is { } id && board.TryGetValue(id, out var revealed) && !revealed;
        var combat = TableConnections.FromView(now).Where(l => l.Kind is TableLinkKind.Attack or TableLinkKind.Block &&
            PublicNow(l.From) && (PublicNow(l.To) || FaceDown(current, l))).ToArray();
        var stack = before.Stack.Select(s => s.Id).ToHashSet();
        var oldPiles = PublicPileMembers(before);
        var piles = PublicPileMembers(now);
        // Departure positions must not legitimize ambiguous physical membership. Keep
        // this stricter policy separate from existing arrival and pile-rim semantics.
        var uniqueBefore = UniquePhysicalCards(before);
        var uniqueNow = UniquePhysicalCards(now);
        var departureSources = before.Zones.Where(zone => TableLayout.IsBoard(zone.Zone.Kind))
            .SelectMany(zone => zone.Cards.Take(zone.Count)).Select(card => card.Id)
            .Where(id => previous.GetValueOrDefault(id) && uniqueBefore.Contains(id)).ToHashSet();
        var publicMembership = piles.ToDictionary(pair => pair.Key,
            pair => (IReadOnlySet<CardInstanceId>)pair.Value.Where(uniqueNow.Contains).ToHashSet());
        return new(false, cues, now.Stack.Select(s => s.Id).Distinct().Where(id => !stack.Contains(id)).ToArray()) {
            PublicPileMembership = publicMembership,
            PublicBoardDepartures = publicMembership.SelectMany(pair => pair.Value
                .Where(id => departureSources.Contains(id) && !current.ContainsKey(id))
                .Select(id => new BoardDepartureCue(id, pair.Key))).ToArray(),
            VisibleCombat = combat,
            DisclosedPublicPiles = piles.Where(pair => pair.Value.Count > 0).Select(pair => pair.Key).ToArray(),
            PublicPileArrivals = piles.Where(pair => pair.Value.Any(id => !oldPiles.TryGetValue(pair.Key, out var old) || !old.Contains(id)))
                .Select(pair => pair.Key).ToArray(),
            StartedCombat = combat.Where(l => !oldCombat.Contains(l) && ContinuouslyPublic(l.From)
                && (ContinuouslyPublic(l.To) || FaceDown(previous, l) && FaceDown(current, l))).ToArray()
        };
    }

    private static HashSet<CardInstanceId> UniquePhysicalCards(PlayerView view)
    {
        var known = view.AllKnownCards.GroupBy(card => card.Id)
            .Where(group => group.Count() == 1 && !string.IsNullOrWhiteSpace(group.First().Name))
            .Select(group => group.Key).ToHashSet();
        return view.Zones.SelectMany(zone => zone.Cards).GroupBy(card => card.Id)
            .Where(group => group.Count() == 1 && known.Contains(group.Key)).Select(group => group.Key).ToHashSet();
    }

    private static Dictionary<ZoneId, HashSet<CardInstanceId>> PublicPileMembers(PlayerView view)
    {
        var disclosed = CardDamageTracker.DisclosedCards(view);
        var ambiguous = view.Zones.SelectMany(zone => zone.Cards.Select(card => (Zone: zone.Zone, Card: card.Id)))
            .GroupBy(reference => reference.Card)
            .Where(group => group.Select(reference => reference.Zone).Distinct().Skip(1).Any())
            .Select(group => group.Key).ToHashSet();
        var known = view.AllKnownCards.GroupBy(card => card.Id)
            .Where(group => group.Count() == 1 && !string.IsNullOrWhiteSpace(group.First().Name))
            .Select(group => group.Key).ToHashSet();
        return view.Zones.GroupBy(zone => zone.Zone).Where(group => group.Count() == 1)
            .Select(group => group.First()).Where(zone => zone.Count > 0
                && zone.Zone.Owner is { } owner && view.Players.Any(player => player.Id == owner)
                && zone.Zone.Kind is ZoneKind.Graveyard or ZoneKind.Exile or ZoneKind.CommandZone or ZoneKind.Banished)
            .ToDictionary(zone => zone.Zone, zone => zone.Cards.Take(zone.Count)
                .Where(card => card.Id.IsValid && card.Revealed && disclosed.Contains(card.Id) && known.Contains(card.Id) && !ambiguous.Contains(card.Id))
                .Select(card => card.Id).ToHashSet());
    }

    private static Dictionary<CardInstanceId, bool> Board(PlayerView view)
    {
        // Board membership alone cannot override a concealed reference elsewhere
        // in the same snapshot. Reuse the damage path's all-zone disclosure rule.
        var disclosed = CardDamageTracker.DisclosedCards(view);
        return view.Zones.Where(z => TableLayout.IsBoard(z.Zone.Kind)).SelectMany(z => z.Cards)
            .Select(card => card.Id).Distinct().ToDictionary(id => id, disclosed.Contains);
    }
}
