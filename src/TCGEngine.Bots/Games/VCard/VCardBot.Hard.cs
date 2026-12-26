// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Bots;

/// <summary>
/// The Hard tier of the VCard bot: the Normal bot's scores, with additive judgement where measurement showed Normal
/// throwing games away. Casual and Normal never reach this file (every entry is guarded by
/// Hard or Ultra in <c>VCardBot.cs</c>: VCard has no lookahead level, so Ultra plays this tier), so their action
/// sequences are unchanged.
/// </summary>
/// <remarks>
/// <para>
/// <b>Only the seat's own view.</b> Everything below reads <see cref="PlayerView"/>: the disclosed cards' printed text,
/// kind and projected Power Level (<see cref="CardView.Power"/>), zone counts and the options of the seat's own
/// questions. No hidden card, deck order or face-down identity is read, and nothing is simulated.
/// </para>
/// <para>
/// <b>What measurably wins</b> (measured with tools/VCardBotStrength):
/// <list type="number">
/// <item><b>Which VTubers stand on the board.</b> The Backstage is where the per-round Lock effects live (a VTuber locks
/// once a round and unlocks after combat), so a Backstage refill and the Board Setup take the VTuber whose printed effect
/// helps every round - a pump of the Active VTuber, a self-growing VTuber, a harm to the opponent's - and a discard
/// sheds the ones that do nothing. This was the largest single gain.</item>
/// <item><b>The deck is a clock.</b> Drawing from an empty deck costs every VTuber on the board one Power Level for
/// good (8.2.10.1). Normal discards three to draw two whenever three cards are dead, and plays a pure draw Support, which
/// roughly triples how fast its deck runs out. Hard digs that way only while it still lacks a Mascot (the one permanent
/// +1 the deck can give it) and never plays a Support whose only effect is drawing.</item>
/// <item><b>The Active VTuber.</b> At Board Setup and when a Backstage VTuber moves up after combat (7.4.1.2) it takes
/// the strongest by the view's Power Level, preferring an effect that works from the Active Spot over a Coastline
/// effect, which only works from the Backstage.</item>
/// <item><b>Answers.</b> "Discard any Supports ... +1 PL for each" discards all of them; a penalty or removal aimed at
/// the opponent goes to their Active or strongest VTuber; "+1 to two Backstage VTubers" goes to the two strongest; a VTuber
/// with a discard trigger is discarded first; a "-1 PL to all VTs" Lock is used only when it hurts the opponent's board
/// more than its own.</item>
/// </list>
/// </para>
/// </remarks>
public sealed partial class VCardBot
{
    /// <summary>The public table as the Hard bot reads it from its own view.</summary>
    private sealed class Table
    {
        public required PlayerView View { get; init; }
        public required PlayerId Me { get; init; }
        public required PlayerId? Opponent { get; init; }
        public required Dictionary<CardInstanceId, CardView> Cards { get; init; }

        private IEnumerable<ZoneView> ZonesOf(ZoneKind kind, PlayerId? owner) =>
            View.Zones.Where(zone => zone.Zone.Kind == kind && zone.Zone.Owner == owner);

        public int Count(ZoneKind kind, PlayerId? owner) => ZonesOf(kind, owner).Sum(zone => Math.Max(zone.Count, zone.Cards.Count));

        public bool InHand(CardInstanceId id) => ZonesOf(ZoneKind.Hand, Me).Any(zone => zone.Cards.Any(card => card.Id == id));

        public PlayerId? OwnerOf(CardInstanceId id) => View.Zones.FirstOrDefault(zone => zone.Cards.Any(card => card.Id == id))?.Zone.Owner;

        public string Text(CardInstanceId id) => Cards.GetValueOrDefault(id)?.OracleText ?? "";

        public int Power(CardInstanceId id) => Cards.GetValueOrDefault(id)?.Power ?? 0;

        public int MyVts => Count(ZoneKind.ActiveSpot, Me) + Count(ZoneKind.Backstage, Me);

        public int TheirVts => Opponent is { } opponent ? Count(ZoneKind.ActiveSpot, opponent) + Count(ZoneKind.Backstage, opponent) : 0;
    }

    private static Table Read(PlayerView view) => new()
    {
        View = view,
        Me = view.Viewer,
        Opponent = view.Players.Select(player => player.Id).Where(id => id != view.Viewer).Cast<PlayerId?>().FirstOrDefault(),
        // Only cards the view discloses as exactly one row, as in Observe.
        Cards = view.AllKnownCards.GroupBy(card => card.Id).Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single()),
    };

    private static bool Has(string text, string fragment) => text.Contains(fragment, StringComparison.OrdinalIgnoreCase);

    /// <summary>The Hard bot's choice among the seat's offers: Normal's scores with the adjustments above.</summary>
    private GameAction? ChooseHard(IReadOnlyList<LegalAction> offers, PlayerView view)
    {
        var board = Observe(view);
        var table = Read(view);
        var actions = offers.Select(offer => offer.Action)
            .Where(action => action is not ConcedeAction and not ApplyDecisionAction)
            .ToArray();
        if (actions.Length == 0)
            return null;

        var playable = actions.OfType<PlayCardAction>().Select(play => play.Card).ToHashSet();
        var dead = board.Hand?.Count(card => !playable.Contains(card)) ?? 0;
        var mascot = board.HasMascot
                     || board.Hand is { } hand && hand.Any(id => board.Cards.TryGetValue(id, out var known) && known.Kind == "Mascot");

        int ScoreOf(GameAction action)
        {
            switch (action)
            {
                // 6.2.2.2a and 8.2.10.1: discarding three to draw two burns two extra cards of the deck, and every empty deck
                // costs each VTuber on the board a Power Level for good. Worth it only to dig for a missing Mascot.
                case TakeSpecialAction { PermissionId: VCardRules.DiscardThreeDrawTwoId }:
                    return !mascot && dead >= 2 ? PassScore + 2 : 0;

                case ActivateAbilityAction { AbilityId: VCardRules.WorldAbilityId }: // [v1] VCardBot.WorldAbility.cs
                    return WorldAbilityScore(offers, action);

                // "-1 PL to all VT's": the same for both Active VTubers; it pays only when the opponent has more VTubers.
                case ActivateAbilityAction { AbilityId: VCardRules.LockAbilityId } lockAction
                    when Has(table.Text(lockAction.Card), "-1 PL to all VT"):
                    return table.TheirVts > table.MyVts ? Score(action, board) : 0;

                // A Support that only draws (Press Your Luck) is pure deck burn.
                case PlayCardAction draw when Has(table.Text(draw.Card), "Draw 1 card for each success"):
                    return 0;

                // A PL8 VTuber for the Backstage: the one whose effect helps every round first.
                case PlayCardAction vt when board.Active is not null
                                            && board.Cards.TryGetValue(vt.Card, out var known) && known is { Kind: "Vt", Level: 8 }:
                    return (vt.ChosenModes.Count > 0 ? 49 : 50) + Utility(table.Text(vt.Card));

                default:
                    return Score(action, board);
            }
        }

        var plays = actions.Where(action => action is PlayCardAction or ActivateAbilityAction or TakeSpecialAction && ScoreOf(action) > PassScore)
            .ToArray();
        if (plays.Length == 0)
            return actions.FirstOrDefault(action => action is PassPriorityAction);

        // Ties broken by the seeded random source, as Normal does: a seeded Hard bot replays the same.
        GameAction? best = null;
        var bestScore = int.MinValue;
        var ties = 0;
        foreach (var action in plays)
        {
            var score = ScoreOf(action);
            if (score > bestScore)
            {
                best = action;
                bestScore = score;
                ties = 1;
            }
            else if (score == bestScore && _random is { } random && random.Next(++ties) == 0)
            {
                best = action;
            }
        }

        return best;
    }

    /// <summary>The Hard bot's answer to one of its own questions, or null to answer it the Normal way.</summary>
    /// <remarks>Every answer is a set of the question's enabled option ids, within its minimum and maximum.</remarks>
    private static DecisionAnswer? DecideHard(PlayerView view, DecisionView question)
    {
        var enabled = question.Options.Where(option => option.Enabled).ToList();
        if (enabled.Count == 0)
            return null;

        var table = Read(view);
        var prompt = question.Prompt;
        var single = question.MinSelections <= 1 && question.MaxSelections >= 1;
        DecisionAnswer Pick(IEnumerable<DecisionOption> options) => new(question.Id, options.Select(option => option.Id).ToArray());
        bool Mine(DecisionOption option) => option.Card is { } id && table.OwnerOf(id) == table.Me;
        bool Theirs(DecisionOption option) => option.Card is { } id && table.OwnerOf(id) is { } owner && owner != table.Me;
        bool OnActiveSpot(DecisionOption option) => option.Label.Contains("(Active Spot)", StringComparison.Ordinal);

        // Board Setup (6.1.1.5a): the Active VTuber, then the Backstage ones, most useful first.
        if (view.Phase == VCardRules.PhaseSetup && question.Kind == DecisionKind.ChooseCard && single)
        {
            var cards = enabled.Where(option => option.Card is { } id && table.InHand(id)).ToList();
            if (cards.Count > 0 && Has(prompt, "in your Active Spot"))
                return Pick([cards.OrderByDescending(option => ActiveValue(table, option.Card!.Value)).First()]);
            if (cards.Count > 0 && Has(prompt, "on your Backstage"))
                return Pick([cards.OrderByDescending(option => Utility(table.Text(option.Card!.Value))).First()]);
        }

        // "you may discard any Supports you revealed this way. +1 PL to your Active VT for each" (Elly): all of them.
        if (question.Kind == DecisionKind.ChooseCard && Has(prompt, "discard any Supports") && question.MaxSelections >= 1)
            return Pick(enabled.Take(question.MaxSelections));

        // A penalty or removal aimed at the opponent: their Active VTuber if it may be chosen, else their strongest.
        if (question.Kind == DecisionKind.ChooseTarget && question.MinSelections == 1 && question.MaxSelections == 1
            && (Has(prompt, "-1 PL to an Opp") || Has(prompt, "Undertow") || Has(prompt, "Submerge")))
        {
            var theirs = enabled.Where(Theirs).ToList();
            if (theirs.Count > 0)
                return Pick([theirs.OrderByDescending(option => OnActiveSpot(option) ? 1 : 0)
                    .ThenByDescending(option => table.Power(option.Card!.Value)).First()]);
        }

        // "+1 PL to two Backstage VT's you control" (Camila): the strongest, the next to move up.
        if (question.Kind == DecisionKind.ChooseTarget && Has(prompt, "Backstage VT's you control") && question.MinSelections >= 1)
        {
            var picked = enabled.Where(Mine).OrderByDescending(option => table.Power(option.Card!.Value))
                .Concat(enabled.Where(option => !Mine(option))).Take(question.MinSelections).ToList();
            if (picked.Count == question.MinSelections)
                return Pick(picked);
        }

        // 7.4.1.2: the Backstage VTuber that moves up after combat.
        if (question.Kind == DecisionKind.ChooseTarget && single && Has(prompt, "moves to your Active Spot"))
        {
            var mine = enabled.Where(Mine).ToList();
            if (mine.Count > 0)
                return Pick([mine.OrderByDescending(option => ActiveValue(table, option.Card!.Value)).First()]);
        }

        // Discards from the own hand: a VTuber with a discard trigger first, then what Normal values least, then the
        // VTuber whose effect helps least.
        if (question.Kind == DecisionKind.ChooseCard && question.MinSelections == question.MaxSelections && question.MinSelections >= 1
            && question.MinSelections <= enabled.Count && view.Phase != VCardRules.PhaseSetup
            && enabled.All(option => option.Card is { } id && table.InHand(id)))
        {
            var known = Observe(view).Cards;
            return Pick(enabled
                .OrderBy(option => Has(table.Text(option.Card!.Value), "When this VT is discarded from anywhere") ? 0 : 1)
                .ThenBy(option => KeepValue(known, option.Card!.Value))
                .ThenBy(option => Utility(table.Text(option.Card!.Value)))
                .Take(question.MinSelections));
        }

        return null;
    }

    /// <summary>How good a VTuber is in the Active Spot: its fighting Power Level and how well its effect fits there.</summary>
    private static int ActiveValue(Table table, CardInstanceId card)
    {
        var text = table.Text(card);
        var value = 10 * table.Power(card);
        if (Has(text, "Coastline:")) value -= 5;                               // works only from the Backstage
        if (Has(text, "While your Backstage is full, +1 PL to this VT")) value += 5;
        if (Has(text, "When this VT is discarded from anywhere")) value += 3;  // discarded after combat: +1 to two
        if (Has(text, "+1 PL to this VT for each")) value += 2;
        return value;
    }

    /// <summary>What a VTuber's printed effect does for its side every round, read from the text the view discloses.</summary>
    private static int Utility(string text)
    {
        var value = 0;
        if (Has(text, "+1 PL to your Active VT") && !Has(text, "Coastline:")) value += 3; // a pump each round it locks
        if (Has(text, "Low Tide: +1 PL to this VT for each")) value += 3;
        if (Has(text, "Crit: +1 PL to a VT")) value += 2;
        if (Has(text, "search your deck for an Ally or Mascot")) value += 2;
        if (Has(text, "Undertow") || Has(text, "Submerge")) value += 2;
        if (Has(text, "+1 PL to this VT")) value += 2;
        if (Has(text, "Your Opp. chooses")) value += 1;
        if (Has(text, "When this VT is discarded from anywhere")) value -= 1;   // better discarded than played
        return value;
    }
}
