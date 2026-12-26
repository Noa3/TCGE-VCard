// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>What one round table button stands for. A picture and a caption, never an authorization.</summary>
public enum CardActionKind
{
    Play, Activate, Mana, Attack, StopAttack, Block, StopBlock, Damage, Set, Summon, Move, List,
}

/// <summary>
/// One round button beside a card: every received offer that expresses the same intent from that card.
/// </summary>
/// <remarks>
/// Offers that differ only in what they aim at share an entry, because the player answers "what do I
/// do with this card" on the card and "at what" on the table. The entry owns no command: pressing it
/// either selects one of these exact offers or asks for the missing target first.
/// </remarks>
public sealed record CardActionEntry(CardActionKind Kind, IReadOnlyList<LegalAction> Offers)
{
    public LegalAction First => Offers[0];

    /// <summary>The player it is aimed at, for an attack entry on a table with several defenders.</summary>
    public PlayerId Defender => First.Action is DeclareAttackersAction attack ? attack.Defender : PlayerId.None;

    /// <summary>False only when the single offer can be sent without naming anything else.</summary>
    /// <remarks>
    /// An attacker is the source of its own declaration, not something it is aimed at, so an attack
    /// entry needs no target even though the declaration lists a card.
    /// </remarks>
    public bool NeedsTarget => Kind == CardActionKind.Block || Offers.Count > 1 || First.Action switch
    {
        PlayCardAction play => play.Targets.Count + play.StackTargets.Count + play.PlayerTargets.Count > 0,
        ActivateAbilityAction ability => ability.Targets.Count + ability.StackTargets.Count + ability.PlayerTargets.Count > 0,
        _ => false,
    };
}

/// <summary>
/// Maps received offers onto the cards a player can click. Filters only; never builds an offer.
/// </summary>
public static class TableInteraction
{
    /// <summary>More round buttons than this stop being a glance; the card's list takes over.</summary>
    public const int MaximumEntries = 6;

    /// <summary>The cards an offer is declared from. What it is aimed at is a target, not a source.</summary>
    public static IEnumerable<CardInstanceId> Sources(GameAction action) => action switch
    {
        PlayCardAction play => [play.Card],
        ActivateAbilityAction ability => [ability.Card],
        SetCardAction set => [set.Card],
        AktiviereFahigkeitAction ignition => [ignition.Card],
        SonderbeschoerungAction summon => [summon.Ziel],
        DeclareAttackAction attack => [attack.Attacker],
        DeclarePalAttackAction battle => [battle.Attacker],
        RetreatAction retreat => [retreat.From],
        AssignCombatDamageAction damage => [damage.Attacker],
        AssignCombatDamageBatchAction joint => joint.Allocations.Select(allocation => allocation.Attacker),
        DeclareAttackersAction attackers => attackers.Attackers,
        DeclareBlockersAction blockers => blockers.Assignments.Select(assignment => assignment.Blocker),
        _ => [],
    };

    /// <summary>Every current offer declared from this card, in the order the server sent them.</summary>
    public static IReadOnlyList<LegalAction> OffersFor(PlayerView view, CardInstanceId card) =>
        view.LegalActions.Where(offer => Sources(offer.Action).Contains(card)).ToArray();

    /// <summary>Which of these cards the viewer can currently do something with.</summary>
    public static IReadOnlySet<CardInstanceId> Actionable(PlayerView view, IEnumerable<CardInstanceId> cards)
    {
        var requested = cards.ToHashSet();
        var result = new HashSet<CardInstanceId>();
        foreach (var offer in view.LegalActions)
            foreach (var source in Sources(offer.Action))
                if (requested.Contains(source)) result.Add(source);
        return result;
    }

    /// <summary>
    /// The lines of a declaration the player is still assembling: attacker to defender, blocker to attacker.
    /// </summary>
    /// <remarks>
    /// Display only, and marked as planned. A draft is usually not a received offer, so
    /// <see cref="TableConnections.FromView"/> deliberately draws nothing for it; these lines exist so the
    /// player can see the pairing before sending it. An end that is not on the table, or a player the view
    /// does not name, gets no line.
    /// </remarks>
    public static IReadOnlyList<TableLink> DraftLinks(PlayerView view, GameAction draft)
    {
        var board = view.Zones.Where(zone => TableLayout.IsBoard(zone.Zone.Kind)).SelectMany(zone => zone.Cards)
            .Select(reference => reference.Id).ToHashSet();
        var links = new List<TableLink>();
        switch (draft)
        {
            case DeclareAttackersAction { AttackedPlayers: null, AttackedPermanents: null } attack
                when attack.Player == view.Viewer && view.Players.Any(player => player.Id == attack.Defender):
                foreach (var attacker in attack.Attackers.Where(board.Contains))
                    links.Add(new(new(Card: attacker), new(Player: attack.Defender), TableLinkKind.Attack, TableLinkState.Planned));
                break;
            // CR 802.3: a declaration that names each creature's player (or permanent) gets a line per creature to it.
            case DeclareAttackersAction attack when attack.Player == view.Viewer:
                foreach (var attacker in attack.Attackers.Where(board.Contains))
                {
                    if (attack.AttackedPermanents?.FirstOrDefault(entry => entry is not null && entry.Attacker == attacker) is { } walker
                        && board.Contains(walker.Permanent))
                    {
                        links.Add(new(new(Card: attacker), new(Card: walker.Permanent), TableLinkKind.Attack, TableLinkState.Planned));
                        continue;
                    }
                    var player = attack.AttackedPlayers?.FirstOrDefault(entry => entry is not null && entry.Attacker == attacker)?.Player ?? attack.Defender;
                    if (view.Players.Any(entry => entry.Id == player))
                        links.Add(new(new(Card: attacker), new(Player: player), TableLinkKind.Attack, TableLinkState.Planned));
                }
                break;
            case DeclareBlockersAction block when block.Player == view.Viewer:
                foreach (var pair in block.Assignments.Where(pair => board.Contains(pair.Blocker) && board.Contains(pair.Attacker) && pair.Blocker != pair.Attacker))
                    links.Add(new(new(Card: pair.Blocker), new(Card: pair.Attacker), TableLinkKind.Block, TableLinkState.Planned));
                break;
        }
        return links.Distinct().ToArray();
    }

    /// <summary>
    /// True when a payment question offers exactly one way to pay. A chooser for the generic part could then
    /// only repeat that row, so the caller may leave it out; the row itself and the refusal stay.
    /// </summary>
    /// <remarks>Reads the received options only. It selects nothing and answers nothing.</remarks>
    public static bool HasSinglePayment(DecisionView decision) =>
        decision.Kind == DecisionKind.PayMana
        && decision.Options.Count(option => option.Enabled && option.Id != DecisionOptions.Decline) == 1;

    /// <summary>
    /// The single offer the frame's main button may send when nothing is selected: passing priority,
    /// the one empty declaration of a step that has no pass, or a combat damage assignment that is the
    /// only thing left to do. Null when the player has to choose.
    /// </summary>
    public static LegalAction? DefaultOffer(PlayerView view)
    {
        if (view.Outcome is not null || view.PendingDecisions.Count != 0) return null;
        LegalAction? pass = null, empty = null, damage = null;
        var empties = 0; var others = 0;
        foreach (var offer in view.LegalActions)
        {
            if (offer.Action is ConcedeAction) continue;
            if (offer.Action is PassPriorityAction) { pass ??= offer; continue; }
            if (offer.Action.Player == view.Viewer && offer.Action is DeclareAttackersAction { Attackers.Count: 0 }
                or DeclareBlockersAction { Assignments.Count: 0 }) { empty ??= offer; empties++; continue; }
            others++;
            if (offer.Action is AssignCombatDamageAction assign && assign.Player == view.Viewer) damage ??= offer;
        }
        if (pass is not null) return pass;
        // Two empty declarations name two defenders: that is a choice, not a default.
        if (empties == 1) return empty;
        // A forced assignment with exactly one answer is not a choice either; two of them are.
        return empties == 0 && others == 1 ? damage : null;
    }

    /// <summary>
    /// Whether an offer has to stay a row in the side list because no single card can speak for it.
    /// </summary>
    /// <remarks>
    /// Combat damage is always listed: it is a required step with editors of its own, not something a
    /// player goes looking for on a card. Whole declarations are listed as the shortcuts they are.
    /// </remarks>
    public static bool NeedsList(LegalAction offer, IReadOnlySet<CardInstanceId> anchored)
    {
        switch (offer.Action)
        {
            case PassPriorityAction or ConcedeAction:
                return false;
            case AssignCombatDamageAction or AssignCombatDamageBatchAction:
            case DeclareAttackersAction { Attackers.Count: > 1 }:
            case DeclareBlockersAction { Assignments.Count: > 1 }:
                return true;
        }
        var any = false;
        foreach (var source in Sources(offer.Action))
        {
            any = true;
            if (!anchored.Contains(source)) return true;
        }
        return !any;
    }

    /// <summary>The round buttons for one card, or a single list entry when a glance would not do.</summary>
    /// <param name="view">The received view.</param>
    /// <param name="card">The card that was clicked.</param>
    /// <param name="clickable">
    /// The cards that have a body the player can click as a target right now: the table and the viewer's own
    /// hand. A choice between targets that lie anywhere else - in a graveyard, in exile - cannot be made on
    /// the table, so such an entry goes to the card's list, where each target is a row.
    /// </param>
    /// <param name="handled">
    /// Offers a game's own presentation already gives an entry of its own (a stage's choice of
    /// place); they are left out here, so they neither get a second button nor push the
    /// card into its list.
    /// </param>
    public static IReadOnlyList<CardActionEntry> Entries(PlayerView view, CardInstanceId card, IReadOnlySet<CardInstanceId> clickable,
        IReadOnlyCollection<LegalAction>? handled = null)
    {
        var offers = handled is null || handled.Count == 0 ? OffersFor(view, card)
            : OffersFor(view, card).Where(offer => !handled.Any(known => ReferenceEquals(known, offer))).ToArray();
        var entries = new List<CardActionEntry>();
        var listed = false;
        foreach (var offer in offers)
        {
            if (entries.Any(entry => entry.Offers.Any(known => ReferenceEquals(known, offer)))) continue;
            switch (offer.Action)
            {
                case PlayCardAction play:
                    entries.Add(new(CardActionKind.Play, offers.Where(other => other.Action is PlayCardAction candidate
                        && SameCast(play, candidate)).ToArray()));
                    break;
                case ActivateAbilityAction ability:
                    entries.Add(new(offer.DisplaySymbol is null ? CardActionKind.Activate : CardActionKind.Mana,
                        offers.Where(other => other.Action is ActivateAbilityAction candidate
                            && SameActivation(ability, candidate)
                            && (other.DisplaySymbol is null) == (offer.DisplaySymbol is null)).ToArray()));
                    break;
                case DeclareAttackersAction { Attackers.Count: 1 } attack:
                    // One entry per defender: who is attacked is part of the declaration, not a target.
                    var sameDefender = offers.Where(other => other.Action is DeclareAttackersAction { Attackers.Count: 1 } candidate
                        && candidate.Defender == attack.Defender).ToArray();
                    if (sameDefender.Length == 1) entries.Add(new(CardActionKind.Attack, sameDefender));
                    else listed = true;
                    break;
                case DeclareBlockersAction { Assignments.Count: 1 }:
                    entries.Add(new(CardActionKind.Block, offers.Where(other =>
                        other.Action is DeclareBlockersAction { Assignments.Count: 1 }).ToArray()));
                    break;
                // Whole declarations that merely contain this card are not something the card does alone.
                case DeclareAttackersAction or DeclareBlockersAction:
                    break;
                case AssignCombatDamageAction:
                    // A joint assignment also names this card; then the list has to show both.
                    Single(CardActionKind.Damage, other => other.Action is AssignCombatDamageAction or AssignCombatDamageBatchAction);
                    break;
                case SetCardAction:
                    Single(CardActionKind.Set, other => other.Action is SetCardAction);
                    break;
                case SonderbeschoerungAction:
                    Single(CardActionKind.Summon, other => other.Action is SonderbeschoerungAction);
                    break;
                case AktiviereFahigkeitAction:
                    Single(CardActionKind.Activate, other => other.Action is AktiviereFahigkeitAction);
                    break;
                case RetreatAction:
                    // Each retreat names a different card to bring up; a round button cannot say which.
                    Single(CardActionKind.Move, other => other.Action is RetreatAction);
                    break;
                default:
                    listed = true;
                    break;
            }
        }
        // An entry the table cannot finish with one click would strand the player half-way.
        if (entries.RemoveAll(entry => entry.NeedsTarget && !CanAimOnTable(entry, clickable)) > 0) listed = true;
        if (entries.Count >= MaximumEntries) return [new(CardActionKind.List, offers)];
        if (listed) entries.Add(new(CardActionKind.List, offers));
        return entries;

        // An action this client cannot tell apart by target only gets a button when there is nothing to tell apart.
        void Single(CardActionKind kind, Func<LegalAction, bool> same)
        {
            if (offers.Count(same) == 1) entries.Add(new(kind, [offers.First(same)]));
            else listed = true;
        }
    }

    /// <summary>
    /// The offer of an entry that aims at this card, when exactly one does. Ambiguity is not a guess.
    /// </summary>
    public static LegalAction? ForCardTarget(CardActionEntry entry, CardInstanceId target)
    {
        LegalAction? result = null;
        foreach (var offer in entry.Offers)
        {
            if (CardTarget(offer.Action) != target) continue;
            if (result is not null) return null;
            result = offer;
        }
        return result;
    }

    /// <summary>The offer of an entry that aims at this player and at nothing else.</summary>
    public static LegalAction? ForPlayerTarget(CardActionEntry entry, PlayerId target)
    {
        LegalAction? result = null;
        foreach (var offer in entry.Offers)
        {
            if (PlayerTarget(offer.Action) != target) continue;
            if (result is not null) return null;
            result = offer;
        }
        return result;
    }

    /// <summary>Every card an entry could be aimed at with one click.</summary>
    public static IReadOnlySet<CardInstanceId> CardTargets(CardActionEntry entry) =>
        entry.Offers.Select(offer => CardTarget(offer.Action)).OfType<CardInstanceId>().ToHashSet();

    /// <summary>Every player an entry could be aimed at with one click.</summary>
    public static IReadOnlySet<PlayerId> PlayerTargets(CardActionEntry entry) =>
        entry.Offers.Select(offer => PlayerTarget(offer.Action)).OfType<PlayerId>().ToHashSet();

    /// <summary>
    /// Whether one click on the table can finish every offer of this entry. Shapes it cannot - a stack
    /// item, two targets, a target and a player together - go to the card's list instead.
    /// </summary>
    /// <remarks>
    /// Three things have to hold. Each offer is told apart by exactly one card or one player. No two offers
    /// name the same one, because a click could not say which of them is meant. And when there is a choice,
    /// every card among the targets has a body in <paramref name="clickable"/>: an aim at cards in a pile
    /// would light nothing and leave the player without a way on. A single offer needs no click on its
    /// target, so where that target lies does not matter.
    /// </remarks>
    public static bool CanAimOnTable(CardActionEntry entry, IReadOnlySet<CardInstanceId> clickable)
    {
        var cards = new HashSet<CardInstanceId>(); var players = new HashSet<PlayerId>();
        foreach (var offer in entry.Offers)
        {
            if (CardTarget(offer.Action) is { } card) { if (!cards.Add(card)) return false; }
            else if (PlayerTarget(offer.Action) is { } player) { if (!players.Add(player)) return false; }
            else return false;
        }
        return entry.Offers.Count == 1 || cards.All(clickable.Contains);
    }

    private static CardInstanceId? CardTarget(GameAction action) => action switch
    {
        PlayCardAction { Targets.Count: 1, StackTargets.Count: 0, PlayerTargets.Count: 0 } play => play.Targets[0],
        ActivateAbilityAction { Targets.Count: 1, StackTargets.Count: 0, PlayerTargets.Count: 0 } ability => ability.Targets[0],
        DeclareBlockersAction { Assignments.Count: 1 } block => block.Assignments[0].Attacker,
        _ => null,
    };

    private static PlayerId? PlayerTarget(GameAction action) => action switch
    {
        PlayCardAction { Targets.Count: 0, StackTargets.Count: 0, PlayerTargets.Count: 1 } play => play.PlayerTargets[0],
        ActivateAbilityAction { Targets.Count: 0, StackTargets.Count: 0, PlayerTargets.Count: 1 } ability => ability.PlayerTargets[0],
        _ => null,
    };

    private static bool SameCast(PlayCardAction first, PlayCardAction second) =>
        first.Card == second.Card && first.Player == second.Player
        && first.ChosenModes.SequenceEqual(second.ChosenModes, StringComparer.Ordinal)
        && first.ChosenPayment.SequenceEqual(second.ChosenPayment)
        && first.ChosenCostCards.SequenceEqual(second.ChosenCostCards);

    private static bool SameActivation(ActivateAbilityAction first, ActivateAbilityAction second) =>
        first.Card == second.Card && first.Player == second.Player
        && string.Equals(first.AbilityId, second.AbilityId, StringComparison.Ordinal)
        && first.ChosenModes.SequenceEqual(second.ChosenModes, StringComparer.Ordinal)
        && first.ChosenCostCards.SequenceEqual(second.ChosenCostCards);
}
