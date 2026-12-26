// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>The kinds of place a card can be seen leaving or reaching.</summary>
public enum TravelPlace { Library, Hand, Board, Stack, Pile }

/// <summary>One end of a journey. <see cref="Card"/> is set only where the view itself discloses the card there.</summary>
public readonly record struct TravelStop(TravelPlace Place, ZoneId Zone, CardInstanceId? Card);

/// <summary>A card that is somewhere else than it was one view ago.</summary>
/// <param name="FaceUpAtEnd">False keeps the back turned to the viewer for the whole way.</param>
public sealed record CardTravel(TravelStop From, TravelStop To, bool FaceUpAtStart, bool FaceUpAtEnd)
{
    /// <summary>The card to paint, or null for one the viewer may not know.</summary>
    public CardInstanceId? Card => (FaceUpAtEnd ? To.Card : null) ?? (FaceUpAtStart ? From.Card : null);
}

/// <summary>
/// Reads out of two received views which cards moved between two places. Presentation only: it claims no cause (a draw,
/// a discard and a "put into your hand" look the same), and it never delays or changes a view.
/// </summary>
/// <remarks>
/// <para>
/// A card named by both views is followed by its id. Where a view hides a card - an opponent's hand, every library -
/// only the public counts speak: a hand that shrank by one while a card appeared on the table is where that card came
/// from; a library that shrank by one while its owner's hand grew is a draw, shown as a back. No id, order or name of a
/// hidden card is derived, because none is in the view.
/// </para>
/// <para>
/// A spell is the third case: the rules engine's view lists it as a stack entry with a controller, not as a card in a
/// zone (a bridged table names the card, and then it is followed like any other). An entry that appears while its
/// controller's hand gets smaller was cast from there; a card that appears while one of their entries is gone is what
/// that spell became.
/// </para>
/// <para>What the counts cannot explain (a token, a copy, a card from outside the game) simply appears, as before.</para>
/// </remarks>
public static class CardTravels
{
    /// <summary>More than this many moves at once read as noise; the rest take their places without a flight.</summary>
    public const int Limit = 8;

    public static IReadOnlyList<CardTravel> Between(PlayerView? before, PlayerView now)
    {
        if (before is null || before.Viewer != now.Viewer || now.TurnNumber < before.TurnNumber
            || before.Outcome is not null || now.Outcome is not null
            || !before.Players.Select(player => player.Id).OrderBy(id => id.Value)
                .SequenceEqual(now.Players.Select(player => player.Id).OrderBy(id => id.Value)))
            return Array.Empty<CardTravel>();

        var old = Places(before); var current = Places(now);
        var hands = Balance(before, now, ZoneKind.Hand); var libraries = Balance(before, now, ZoneKind.Library);
        var found = new List<(int Order, CardTravel Travel)>();
        // A card in a zone without a place on the table (an attachment, a planar deck) is not gone; it is only not followed.
        var namedBefore = Named(before); var namedNow = Named(now);
        var stackNamesCards = before.Zones.Concat(now.Zones).Any(zone => zone.Zone.Kind == ZoneKind.Stack && zone.Cards.Count > 0);
        var cast = stackNamesCards ? new() : EntriesOnlyIn(now, before); var resolved = stackNamesCards ? new() : EntriesOnlyIn(before, now);

        // Followed by id: played from the own hand, resolved, put into a pile, returned to the own hand.
        foreach (var (id, to) in current)
        {
            if (!old.TryGetValue(id, out var from)) continue;
            Settle(from.Zone, -1); Settle(to.Zone, +1);
            if (from.Zone == to.Zone || from.Place == to.Place) continue;
            found.Add((Rank(from.Place, to.Place), new CardTravel(Stop(id, from), Stop(id, to), from.Revealed, to.Revealed)));
        }

        // Newly named: it was hidden before, so the counts say which hidden place is one card short.
        foreach (var (id, to) in current)
        {
            if (old.ContainsKey(id)) continue;
            Settle(to.Zone, +1);
            if (namedBefore.Contains(id)) continue;
            var owner = to.Side ?? OnlyLoser(hands);
            if (owner is not { } player) continue;
            // Cards the library is short of beyond what was drawn: a search or a mill, not the spell itself.
            var taken = -libraries.GetValueOrDefault(player) - Math.Max(0, hands.GetValueOrDefault(player));
            if (to.Place is TravelPlace.Board or TravelPlace.Pile && taken <= 0 && resolved.GetValueOrDefault(player) > 0)
            {
                resolved[player]--;
                found.Add((1, new CardTravel(new TravelStop(TravelPlace.Stack, ZoneId.Stack, null), Stop(id, to), to.Revealed, to.Revealed)));
                continue;
            }

            var own = player == now.Viewer;
            // The viewer's own hand was never hidden from them: a card that was not in it did not come from there.
            var fromHand = !own && to.Place != TravelPlace.Hand && hands.GetValueOrDefault(player) < 0;
            if (!fromHand && libraries.GetValueOrDefault(player) >= 0) continue;
            var source = ZoneId.Of(fromHand ? ZoneKind.Hand : ZoneKind.Library, player);
            Settle(source, -1);
            found.Add((Rank(fromHand ? TravelPlace.Hand : TravelPlace.Library, to.Place),
                new CardTravel(new TravelStop(fromHand ? TravelPlace.Hand : TravelPlace.Library, source, null), Stop(id, to), false, to.Revealed)));
        }

        // No longer named: into a hidden place that is one card up, face down.
        foreach (var (id, from) in old)
        {
            if (current.ContainsKey(id)) continue;
            Settle(from.Zone, -1);
            if (namedNow.Contains(id)) continue;
            if (from.Side is not { } player) continue;
            if (from.Place is TravelPlace.Hand or TravelPlace.Pile && cast.GetValueOrDefault(player) > 0)
            {
                cast[player]--;
                found.Add((0, new CardTravel(Stop(id, from), new TravelStop(TravelPlace.Stack, ZoneId.Stack, null), from.Revealed, from.Revealed)));
                continue;
            }

            var toHand = player != now.Viewer && hands.GetValueOrDefault(player) > 0;
            if (!toHand && libraries.GetValueOrDefault(player) <= 0) continue;
            var target = ZoneId.Of(toHand ? ZoneKind.Hand : ZoneKind.Library, player);
            Settle(target, +1);
            found.Add((2, new CardTravel(Stop(id, from), new TravelStop(toHand ? TravelPlace.Hand : TravelPlace.Library, target, null), from.Revealed, false)));
        }

        // What is left over: a hidden hand that is short while its owner put something on the stack, and between a library
        // and its owner's hidden hand a draw.
        foreach (var player in now.Players.Select(player => player.Id).Where(player => player != now.Viewer))
        {
            for (var played = Math.Min(-hands.GetValueOrDefault(player), cast.GetValueOrDefault(player)); played > 0; played--)
                found.Add((0, new CardTravel(new TravelStop(TravelPlace.Hand, ZoneId.Of(ZoneKind.Hand, player), null),
                    new TravelStop(TravelPlace.Stack, ZoneId.Stack, null), false, false)));
            for (var drawn = Math.Min(hands.GetValueOrDefault(player), -libraries.GetValueOrDefault(player)); drawn > 0; drawn--)
                found.Add((3, new CardTravel(new TravelStop(TravelPlace.Library, ZoneId.Of(ZoneKind.Library, player), null),
                    new TravelStop(TravelPlace.Hand, ZoneId.Of(ZoneKind.Hand, player), null), false, false)));
        }

        return found.OrderBy(entry => entry.Order).Select(entry => entry.Travel).Take(Limit).ToArray();

        // Takes an explained move out of the count of its place, so that no card is explained twice.
        void Settle(ZoneId zone, int change)
        {
            var balance = zone.Kind == ZoneKind.Hand ? hands : zone.Kind == ZoneKind.Library ? libraries : null;
            if (balance is not null && zone.Owner is { } owner) balance[owner] = balance.GetValueOrDefault(owner) - change;
        }
    }

    /// <summary>
    /// The first hand of a match, dealt from the library. Empty once anything has been played, so a player who comes
    /// back to a running match sees the table as it is.
    /// </summary>
    public static IReadOnlyList<CardTravel> OpeningDeal(PlayerView view)
    {
        if (view.TurnNumber > 1 || view.Outcome is not null || view.Stack.Count > 0) return Array.Empty<CardTravel>();
        var places = Places(view);
        // A stage's cards are placed before the first turn (a Board Setup): they do not say that the match has been going on.
        if (places.Values.Any(place => place.Place is TravelPlace.Board && place.Zone.Kind is not (ZoneKind.ActiveSpot or ZoneKind.Backstage) || place.Place is TravelPlace.Stack
            || place.Zone.Kind is ZoneKind.Graveyard or ZoneKind.DropZone)) return Array.Empty<CardTravel>();
        return view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Hand && zone.Zone.Owner == view.Viewer)
            .SelectMany(zone => zone.Cards).Where(card => places.ContainsKey(card.Id)).Take(Limit)
            .Select(card => new CardTravel(new TravelStop(TravelPlace.Library, ZoneId.Of(ZoneKind.Library, view.Viewer), null),
                Stop(card.Id, places[card.Id]), false, places[card.Id].Revealed)).ToArray();
    }

    private static Dictionary<PlayerId, int> EntriesOnlyIn(PlayerView view, PlayerView other)
    {
        var known = other.Stack.Select(entry => entry.Id).ToHashSet();
        return view.Stack.Where(entry => !known.Contains(entry.Id) && entry.Controller.IsValid)
            .GroupBy(entry => entry.Controller).ToDictionary(group => group.Key, group => group.Count());
    }

    private static HashSet<CardInstanceId> Named(PlayerView view) => view.Zones.SelectMany(zone => zone.Cards).Select(card => card.Id).ToHashSet();

    /// <param name="Side">Whose card it is there. A shared battlefield is one zone; the card names its controller.</param>
    private readonly record struct Whereabouts(TravelPlace Place, ZoneId Zone, bool Revealed, PlayerId? Side);

    private static TravelStop Stop(CardInstanceId id, Whereabouts at) => new(at.Place, at.Zone, id);

    // A player's own play first, then what left the table, then the draws: that is what is dropped last at the limit.
    private static int Rank(TravelPlace from, TravelPlace to) => from switch
    {
        TravelPlace.Hand => 0,
        TravelPlace.Stack => 1,
        TravelPlace.Board => 2,
        _ => 3,
    };

    /// <summary>Every card a view names, once. A card named in two zones at a time is left out rather than guessed.</summary>
    private static Dictionary<CardInstanceId, Whereabouts> Places(PlayerView view)
    {
        var known = view.AllKnownCards.DistinctBy(card => card.Id).ToDictionary(card => card.Id);
        var places = new Dictionary<CardInstanceId, Whereabouts>(); var twice = new HashSet<CardInstanceId>();
        foreach (var zone in view.Zones)
        {
            if (PlaceOf(zone.Zone.Kind) is not { } place) continue;
            foreach (var card in zone.Cards)
                if (!places.TryAdd(card.Id, new Whereabouts(place, zone.Zone, card.Revealed && known.ContainsKey(card.Id),
                    zone.Zone.Owner ?? TableLayout.VisibleController(zone, card, known)))) twice.Add(card.Id);
        }

        foreach (var id in twice) places.Remove(id);
        return places;
    }

    private static TravelPlace? PlaceOf(ZoneKind kind) => kind switch
    {
        ZoneKind.Library => TravelPlace.Library,
        ZoneKind.Hand => TravelPlace.Hand,
        ZoneKind.Stack => TravelPlace.Stack,
        ZoneKind.Graveyard or ZoneKind.Exile or ZoneKind.Banished or ZoneKind.CommandZone or ZoneKind.ExtraDeck or ZoneKind.DropZone => TravelPlace.Pile,
        _ => TableLayout.IsBoard(kind) ? TravelPlace.Board : null,
    };

    private static Dictionary<PlayerId, int> Balance(PlayerView before, PlayerView now, ZoneKind kind)
    {
        var change = new Dictionary<PlayerId, int>();
        foreach (var zone in now.Zones.Where(zone => zone.Zone.Kind == kind))
            if (zone.Zone.Owner is { } owner) change[owner] = change.GetValueOrDefault(owner) + zone.Count;
        foreach (var zone in before.Zones.Where(zone => zone.Zone.Kind == kind))
            if (zone.Zone.Owner is { } owner) change[owner] = change.GetValueOrDefault(owner) - zone.Count;
        return change;
    }

    /// <summary>Whose hand is short when exactly one is: the stack is shared and names no owner.</summary>
    private static PlayerId? OnlyLoser(Dictionary<PlayerId, int> hands)
    {
        var losers = hands.Where(entry => entry.Value < 0).Select(entry => entry.Key).ToArray();
        return losers.Length == 1 ? losers[0] : null;
    }
}
