// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Web;

/// <summary>
/// The events of one move, found by comparing the viewer's view before it with the view after it - never the engine's inside.
/// How each kind is found:
/// <list type="bullet">
/// <item><b>turn / phase</b>: the turn number or the active seat changed / the phase name changed.</item>
/// <item><b>coin</b>: a random outcome with a sequence number the earlier view did not have.</item>
/// <item><b>combat</b>: combat is resolved inside the Turn End and offers no action, so it is read from its result: every seat's
/// turn count (<c>vcard:turns-taken</c>) went back to zero, or a point arrived together with the end of the match. Both Active
/// VTubers and their Power Levels are those of the view <i>before</i> the move, because that is what was compared; when a level
/// changed inside the move (an effect after the last view) the pair is still named, with the levels of the last view, and
/// <c>won</c> comes from the point alone.</item>
/// <item><b>point</b>: a seat's score went up (amount = the rise).</item>
/// <item><b>play / evolve / reveal / move</b>: a card the earlier view did not show on the table is there now (play: from the
/// hand or, for the other seat, from its hand count that dropped; evolve: the spot already held a card of that seat that is now
/// under it); a face-down card that is face up now is a reveal; a card on the table at another place is a move.</item>
/// <item><b>leave</b>: a card that was on the table or in a hand is in a discard pile now (or back in a deck/hand).</item>
/// <item><b>draw</b>: a card appears in the viewer's hand that was not shown before (card named), or the other seat's hand count
/// rose with no card going out to the table (amount).</item>
/// <item><b>token</b>: a counter on a card that is shown in both views changed (amount = the change, text = its name).</item>
/// <item><b>status</b>: a spot status (Burn, Fracture) of a seat changed (to = the spot).</item>
/// <item><b>ability</b>: a card turned Locked.</item>
/// <item><b>end</b>: the outcome appeared.</item>
/// </list>
/// </summary>
public static class EventReader
{
    private const string TurnsTaken = "vcard:turns-taken";

    public static List<Event> Read(Presenter? before, Presenter after, Texts t)
    {
        var events = new List<Event>();
        if (before is null || before.View.Viewer != after.View.Viewer) return events;
        var (b, a) = (before.View, after.View);
        var me = a.Viewer;
        bool Mine(PlayerId id) => id == me;

        if (a.TurnNumber != b.TurnNumber || a.ActivePlayer != b.ActivePlayer)
            events.Add(new Event { Kind = "turn", Yours = Mine(a.ActivePlayer), Amount = a.TurnNumber });
        if (a.Phase != b.Phase)
            events.Add(new Event { Kind = "phase", Yours = Mine(a.ActivePlayer), Text = t.PhaseName(a.Phase) });

        var seen = b.RandomOutcomes?.Recent.Select(r => r.Sequence).DefaultIfEmpty(-1).Max() ?? -1;
        foreach (var roll in a.RandomOutcomes?.Recent.Where(r => r.Sequence > seen) ?? [])
        {
            var heads = roll.Results.Count > 0 && roll.Results[0] == 0;
            var text = roll.Crit is { } crit ? t.Text(crit ? "random.vcard.crit" : "random.vcard.miss") : t.Text(heads ? "random.vcard.heads" : "random.vcard.tails");
            events.Add(new Event { Kind = "coin", Yours = Mine(roll.Who), Amount = roll.Results.Count > 0 ? roll.Results[0] : null, Text = text });
        }

        // ---- combat and points
        int Taken(PlayerView v, PlayerId id) => v.Players.First(p => p.Id == id).Resources.TryGetValue(TurnsTaken, out var n) ? n : 0;
        var risen = a.Players.Where(p => b.Players.FirstOrDefault(o => o.Id == p.Id) is { } o && p.Score > o.Score).ToList();
        var reset = b.Players.Sum(p => Taken(b, p.Id)) > 0 && a.Players.All(p => Taken(a, p.Id) == 0);
        var ended = a.Outcome is not null && b.Outcome is null;
        if (reset || ended && risen.Count == 1)
        {
            var mine = ActiveOf(before, me); var theirs = ActiveOf(before, before.Foe);
            if (mine is not null && theirs is not null)
            {
                bool? won = risen.Count == 1 ? Mine(risen[0].Id) : risen.Count == 0 ? null : null;
                events.Add(new Event { Kind = "combat", Yours = true, Combat = new Combat { You = mine, Foe = theirs, YouPl = mine.Pl, FoePl = theirs.Pl, Won = won } });
            }
        }
        foreach (var p in risen)
            events.Add(new Event { Kind = "point", Yours = Mine(p.Id), Amount = p.Score - b.Players.First(o => o.Id == p.Id).Score });

        // ---- cards
        var seenBefore = new HashSet<CardInstanceId>(b.Zones.SelectMany(z => z.Cards).Select(c => c.Id));
        var handDrop = a.Players.Where(p => p.Id != me).Sum(p => b.Players.First(o => o.Id == p.Id).HandSize - p.HandSize);
        var foeArrivals = 0;
        var arrivalsOfFoe = new List<Event>();
        foreach (var zone in a.Zones)
        {
            var place = after.Place(zone.Zone);
            if (place is null) continue;
            var side = place.StartsWith("you", StringComparison.Ordinal);
            foreach (var reference in zone.Cards)
            {
                var was = before.ZoneOf(reference.Id);
                var wasPlace = was is { } w ? before.Place(w) : null;
                if (wasPlace == place)
                {
                    if (!before.Revealed(reference.Id) && reference.Revealed && IsSpot(place))
                        events.Add(new Event { Kind = "reveal", Yours = side, Card = after.CardById(reference.Id), To = place });
                    else if (reference.Revealed && before.Revealed(reference.Id)) Changes(before, after, reference.Id, side, events, t);
                    continue;
                }
                var card = reference.Revealed ? after.CardById(reference.Id) : Presenter.Hidden(reference.Id.Value);
                if (place.EndsWith(":deck", StringComparison.Ordinal)) continue;
                if (place.EndsWith(":hand", StringComparison.Ordinal))
                {
                    if (wasPlace is null) { if (side) events.Add(new Event { Kind = "draw", Yours = true, Card = card, From = "you:deck", To = place }); }
                    else events.Add(new Event { Kind = "move", Yours = side, Card = card, From = wasPlace, To = place });
                    continue;
                }
                if (place.EndsWith(":trash", StringComparison.Ordinal))
                {
                    events.Add(new Event { Kind = "leave", Yours = side, Card = card, From = wasPlace ?? (side ? "you:hand" : "foe:hand"), To = place });
                    continue;
                }
                if (place.Contains(":under:", StringComparison.Ordinal)) continue; // reported with the evolution above it
                if (wasPlace is null || wasPlace.EndsWith(":hand", StringComparison.Ordinal) || wasPlace.EndsWith(":deck", StringComparison.Ordinal))
                {
                    var from = wasPlace ?? (side ? "you:hand" : "foe:hand");
                    var evolves = IsSpot(place) && before.CardsAt(place) > 0;
                    var e = new Event { Kind = evolves ? "evolve" : "play", Yours = side, Card = card, From = from, To = place };
                    if (!side && wasPlace is null) foeArrivals++;
                    events.Add(e);
                }
                else events.Add(new Event { Kind = "move", Yours = side, Card = card, From = wasPlace, To = place });
            }
        }
        // cards the viewer saw before that are gone from the table or the hand
        foreach (var zone in b.Zones)
        {
            var place = before.Place(zone.Zone);
            if (place is null || place.EndsWith(":deck", StringComparison.Ordinal) || place.EndsWith(":trash", StringComparison.Ordinal)) continue;
            foreach (var reference in zone.Cards)
            {
                if (after.KnownOnTable(reference.Id)) continue;
                events.Add(new Event { Kind = "leave", Yours = place.StartsWith("you", StringComparison.Ordinal), Card = reference.Revealed ? before.CardById(reference.Id) : Presenter.Hidden(reference.Id.Value), From = place, To = place.EndsWith(":hand", StringComparison.Ordinal) ? "you:deck" : "you:deck" });
            }
        }
        // the other seat's draws: its hand grew by more than the cards it was seen to receive from elsewhere
        foreach (var p in a.Players.Where(p => p.Id != me))
        {
            var was = b.Players.First(o => o.Id == p.Id).HandSize;
            var played = events.Count(e => !e.Yours && e.From == "foe:hand" && e.Kind is "play" or "evolve" or "leave");
            var grown = p.HandSize - was + played;
            if (grown > 0) events.Add(new Event { Kind = "draw", Yours = false, Amount = grown, From = "foe:deck", To = "foe:hand" });
        }

        // ---- statuses of spots and the seats' own counters
        foreach (var p in a.Players)
        {
            var old = b.Players.First(o => o.Id == p.Id);
            var now = VCardEffectPresentation.SpotStatuses(p.Id, p.Resources).ToDictionary(s => (s.Spot, s.Token), s => s.Amount);
            var was = VCardEffectPresentation.SpotStatuses(p.Id, old.Resources).ToDictionary(s => (s.Spot, s.Token), s => s.Amount);
            foreach (var key in now.Keys.Union(was.Keys))
            {
                var delta = now.GetValueOrDefault(key) - was.GetValueOrDefault(key);
                if (delta != 0) events.Add(new Event { Kind = "status", Yours = Mine(p.Id), To = after.Place(key.Spot), Amount = delta, Text = VCardEffectPresentation.TokenName(key.Token) });
            }
        }
        if (ended) events.Add(new Event { Kind = "end", Yours = a.Players.Any(p => p.Id == me && !p.HasLost), Text = t.Text(a.Players.Any(p => p.Id == me && !p.HasLost) ? "lesson.vcard.over_won_title" : "lesson.vcard.over_lost_title") });
        return events;
    }

    private static bool IsSpot(string place) => place.EndsWith(":active", StringComparison.Ordinal) || place.Contains(":backstage:", StringComparison.Ordinal);

    private static Card? ActiveOf(Presenter p, PlayerId seat)
    {
        var zone = p.View.Zones.FirstOrDefault(z => z.Zone.Kind == ZoneKind.ActiveSpot && z.Zone.Owner == seat);
        var reference = zone?.Cards.FirstOrDefault();
        if (reference is not { Revealed: true }) return null;
        var card = p.CardById(reference.Id, false);
        return card.Kind == "hidden" || card.Note is not null && p.View.AllKnownCards.Any(c => c.Id == reference.Id && c.Keywords.Contains(VCardRules.FaceDownTag)) ? null : card;
    }

    private static void Changes(Presenter before, Presenter after, CardInstanceId id, bool mine, List<Event> events, Texts t)
    {
        var (x, y) = (before.CardById(id, false), after.CardById(id, false));
        foreach (var token in x.Tokens.Select(k => k.Id).Union(y.Tokens.Select(k => k.Id)))
        {
            var delta = y.Tokens.Where(k => k.Id == token).Sum(k => k.Amount) - x.Tokens.Where(k => k.Id == token).Sum(k => k.Amount);
            if (delta != 0) events.Add(new Event { Kind = "token", Yours = mine, Card = y, Amount = delta, Text = (y.Tokens.Concat(x.Tokens).First(k => k.Id == token)).Name, To = after.PlaceOf(id) });
        }
        if (y.Locked && !x.Locked) events.Add(new Event { Kind = "ability", Yours = mine, Card = y, Text = t.Text("match.vcard.locked"), To = after.PlaceOf(id) });
    }
}
