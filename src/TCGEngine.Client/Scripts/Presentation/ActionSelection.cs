// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Filters the offered menu, never synthesizes legal actions or targets.</summary>
public static class ActionSelection
{

    /// <summary>Snapshot-local card affordances; no menu arrays or retained authorization cache.</summary>
    public static IReadOnlySet<CardInstanceId> ForCards(PlayerView view, IEnumerable<CardInstanceId> cards)
    {
        var requested = cards.ToHashSet();
        var result = new HashSet<CardInstanceId>();
        foreach (var offered in view.LegalActions)
        {
            switch (offered.Action)
            {
                case PlayCardAction play: Add(play.Card); break;
                case ActivateAbilityAction activate: Add(activate.Card); break;
                case AssignCombatDamageAction damage: Add(damage.Attacker); break;
                case AssignCombatDamageBatchAction joint:
                    foreach (var allocation in joint.Allocations) Add(allocation.Attacker);
                    break;
                case DeclareAttackersAction attackers:
                    foreach (var id in attackers.Attackers) Add(id);
                    break;
                case DeclareBlockersAction blockers:
                    foreach (var assignment in blockers.Assignments) Add(assignment.Blocker);
                    break;
            }
        }
        return result;

        void Add(CardInstanceId id) { if (requested.Contains(id)) result.Add(id); }
    }

    public static IReadOnlyList<LegalAction> ForCard(PlayerView view, CardInstanceId card) =>
        view.LegalActions.Where(offered => offered.Action switch
        {
            PlayCardAction p => p.Card == card,
            ActivateAbilityAction a => a.Card == card,
            AssignCombatDamageAction damage => damage.Attacker == card,
            AssignCombatDamageBatchAction joint => joint.Allocations.Any(allocation => allocation.Attacker == card),
            DeclareAttackersAction a => a.Attackers.Contains(card),
            DeclareBlockersAction b => b.Assignments.Any(a => a.Blocker == card),
            _ => false,
        }).ToArray();

    /// <summary>Select only an unambiguous received single-blocker assignment for the same source.</summary>
    public static LegalAction? ForBlockTarget(PlayerView view, LegalAction pending, CardInstanceId target)
    {
        if (view.Outcome is not null || view.PendingDecisions.Count != 0 || !target.IsValid
            || pending.Action is not DeclareBlockersAction { Assignments.Count: 1 } current
            || current.Player != view.Viewer || !view.LegalActions.Any(offer => ReferenceEquals(offer, pending))) return null;
        var source = current.Assignments[0].Blocker;
        if (!source.IsValid || source == target) return null;
        LegalAction? result = null;
        foreach (var offer in view.LegalActions)
        {
            if (offer.Action is not DeclareBlockersAction { Assignments.Count: 1 } candidate
                || candidate.Player != current.Player || candidate.Assignments[0].Blocker != source
                || candidate.Assignments[0].Attacker != target) continue;
            if (result is not null) return null;
            result = offer;
        }
        return result;
    }

    /// <summary>Change one activation's card target without changing its source, ability or modes.</summary>
    public static LegalAction? ForActivationTarget(PlayerView view, LegalAction pending, CardInstanceId target)
    {
        if (view.PendingDecisions.Count != 0
            || pending.Action is not ActivateAbilityAction current
            || current.Player != view.Viewer || current.Targets.Count != 1 || current.StackTargets.Count != 0
            || target == current.Card || !view.LegalActions.Any(offered => ReferenceEquals(offered, pending)))
            return null;
        LegalAction? result = null;
        foreach (var offered in view.LegalActions)
        {
            if (offered.Action is not ActivateAbilityAction candidate
                || candidate.Player != current.Player || candidate.Card != current.Card
                || candidate.AbilityId != current.AbilityId || candidate.Targets.Count != 1
                || candidate.Targets[0] != target || candidate.StackTargets.Count != 0
                || !candidate.ChosenModes.SequenceEqual(current.ChosenModes, StringComparer.Ordinal)
                || candidate.ChosenCostCards is null || current.ChosenCostCards is null
                || !candidate.ChosenCostCards.SequenceEqual(current.ChosenCostCards))
                continue;
            // Ambiguous offers cannot authorize a first-match guess.
            if (result is not null) return null;
            result = offered;
        }
        return result;
    }

    /// <summary>Switch one stack target within the same cast/activation, retaining every other choice.</summary>
    public static LegalAction? ForStackTarget(PlayerView view, LegalAction pending, StackItemId target)
    {
        if (view.Outcome is not null || view.PendingDecisions.Count != 0 || !target.IsValid
            || pending.Action.Player != view.Viewer || !view.LegalActions.Any(offer => ReferenceEquals(offer, pending))) return null;
        var rows = view.Stack.Where(row => row.Id == target).Take(2).ToArray();
        if (rows.Length != 1 || string.IsNullOrWhiteSpace(rows[0].Description)) return null;
        LegalAction? result = null;
        foreach (var offer in view.LegalActions)
        {
            var matches = (pending.Action, offer.Action) switch
            {
                (PlayCardAction { Targets.Count: 0, StackTargets.Count: 1 } current,
                    PlayCardAction { Targets.Count: 0, StackTargets.Count: 1 } candidate) =>
                    candidate.Player == current.Player && candidate.Card == current.Card && candidate.StackTargets[0] == target
                    && SameCastingChoices(current, candidate),
                (ActivateAbilityAction { Targets.Count: 0, StackTargets.Count: 1 } current,
                    ActivateAbilityAction { Targets.Count: 0, StackTargets.Count: 1 } candidate) =>
                    candidate.Player == current.Player && candidate.Card == current.Card && candidate.AbilityId == current.AbilityId
                    && candidate.StackTargets[0] == target && candidate.ChosenModes.SequenceEqual(current.ChosenModes, StringComparer.Ordinal)
                    && candidate.ChosenCostCards is not null && current.ChosenCostCards is not null
                    && candidate.ChosenCostCards.SequenceEqual(current.ChosenCostCards),
                _ => false,
            };
            if (!matches) continue;
            if (result is not null) return null;
            result = offer;
        }
        return result;
    }

    /// <summary>Return an exact current cast offer for one disclosed graveyard target, preserving all other choices.</summary>
    public static LegalAction? ForGraveyardSpellTarget(PlayerView view, LegalAction pending, CardInstanceId target)
        => IsDisclosedGraveyardCard(view, target) ? ForSingleCardSpellTarget(view, pending, target) : null;

    /// <summary>Select an exact current cast or activation against a disclosed graveyard card.</summary>
    public static LegalAction? ForGraveyardTarget(PlayerView view, LegalAction pending, CardInstanceId target) =>
        pending.Action is ActivateAbilityAction { PlayerTargets.Count: 0 }
            ? IsDisclosedGraveyardCard(view, target) ? ForActivationTarget(view, pending, target) : null
            : ForGraveyardSpellTarget(view, pending, target);

    private static bool IsDisclosedGraveyardCard(PlayerView view, CardInstanceId target)
    {
        var references = view.Zones.SelectMany(zone => zone.Cards.Select(card => (Zone: zone.Zone, Card: card)))
            .Where(entry => entry.Card.Id == target).Take(2).ToArray();
        var metadata = view.AllKnownCards.Where(card => card.Id == target).Take(2).ToArray();
        return references.Length == 1 && references[0].Zone.Kind == ZoneKind.Graveyard && references[0].Card.Revealed
            && metadata.Length == 1 && !string.IsNullOrWhiteSpace(metadata[0].Name);
    }

    /// <summary>Select an offered public battlefield object without requiring disclosure of its face-down identity.</summary>
    public static LegalAction? ForBattlefieldSpellTarget(PlayerView view, LegalAction pending, CardInstanceId target)
    {
        var references = view.Zones.SelectMany(zone => zone.Cards.Select(card => (Zone: zone.Zone, Card: card)))
            .Where(entry => entry.Card.Id == target).Take(2).ToArray();
        if (references.Length != 1 || references[0].Zone.Kind != ZoneKind.Battlefield) return null;
        if (pending.Action is PlayCardAction { Targets.Count: 2 })
            return ForPairedBattlefieldSpellTarget(view, pending, target);
        return ForSingleCardSpellTarget(view, pending, target);
    }

    /// <summary>Select one explicit ordered slot using only received pairs, including overlapping target domains.</summary>
    public static LegalAction? ForBattlefieldSpellTarget(PlayerView view, LegalAction pending, CardInstanceId target, int targetSlot)
    {
        if (targetSlot is < 0 or > 1 || pending.Action is not PlayCardAction { Targets.Count: 2 }) return null;
        var references = view.Zones.SelectMany(zone => zone.Cards.Select(card => (Zone: zone.Zone, Card: card)))
            .Where(entry => entry.Card.Id == target).Take(2).ToArray();
        if (references.Length != 1 || references[0].Zone.Kind != ZoneKind.Battlefield) return null;
        return ForPairedBattlefieldSpellTarget(view, pending, target, targetSlot);
    }

    /// <summary>Reverse only an exact received pair, without changing source, modes or payment.</summary>
    public static LegalAction? ForSwappedBattlefieldSpellTargets(PlayerView view, LegalAction pending)
    {
        if (pending.Action is not PlayCardAction { Targets.Count: 2 } play) return null;
        foreach (var target in play.Targets)
        {
            if (!target.IsValid) return null;
            var references = view.Zones.SelectMany(zone => zone.Cards.Select(card => (Zone: zone.Zone, Card: card)))
                .Where(entry => entry.Card.Id == target).Take(2).ToArray();
            if (references.Length != 1 || references[0].Zone.Kind != ZoneKind.Battlefield) return null;
        }
        return ForPairedBattlefieldSpellTarget(view, pending, play.Targets[1], 0, swapTargets: true);
    }

    private static LegalAction? ForPairedBattlefieldSpellTarget(PlayerView view, LegalAction pending, CardInstanceId target,
        int? targetSlot = null, bool swapTargets = false)
    {
        if (view.Outcome is not null || view.PendingDecisions.Count != 0 || target.Value <= 0
            || pending.Action is not PlayCardAction { Targets.Count: 2, StackTargets.Count: 0, PlayerTargets.Count: 0 } current
            || current.Targets[0] == current.Targets[1] || current.Player != view.Viewer
            || current.ChosenModes is null || current.ChosenPayment is null || current.ChosenCostCards is null
            || !view.LegalActions.Any(offer => ReferenceEquals(offer, pending))) return null;

        LegalAction? result = null;
        foreach (var offer in view.LegalActions)
        {
            if (offer.Action is not PlayCardAction { Targets.Count: 2, StackTargets.Count: 0, PlayerTargets.Count: 0 } candidate
                || candidate.Targets[0] == candidate.Targets[1] || candidate.Player != current.Player || candidate.Card != current.Card
                || candidate.ChosenModes is null || !candidate.ChosenModes.SequenceEqual(current.ChosenModes, StringComparer.Ordinal)
                || candidate.ChosenPayment is null || !candidate.ChosenPayment.SequenceEqual(current.ChosenPayment)
                || candidate.ChosenCostCards is null || !candidate.ChosenCostCards.SequenceEqual(current.ChosenCostCards)) continue;

            // Infer the replaceable slot from exact received pairs, never from local creature/control rules.
            // Ordinary choices keep the other object. Reversal explicitly requests both exact old objects.
            // Both paths preserve every payment, mode and cost choice.
            var first = (targetSlot is null or 0) && candidate.Targets[0] == target
                && candidate.Targets[1] == current.Targets[swapTargets ? 0 : 1];
            var second = !swapTargets && (targetSlot is null or 1) && candidate.Targets[1] == target && candidate.Targets[0] == current.Targets[0];
            if (first == second) continue;
            if (result is not null) return null;
            result = offer;
        }
        return result;
    }

    private static LegalAction? ForSingleCardSpellTarget(PlayerView view, LegalAction pending, CardInstanceId target)
    {
        if (view.Outcome is not null || view.PendingDecisions.Count != 0 || target.Value <= 0
            || pending.Action is not PlayCardAction { StackTargets.Count: 0 } current
            || current.Targets.Count + current.PlayerTargets.Count != 1
            || current.Player != view.Viewer || !view.LegalActions.Any(offer => ReferenceEquals(offer, pending))) return null;
        LegalAction? result = null;
        foreach (var offer in view.LegalActions)
        {
            if (offer.Action is not PlayCardAction { Targets.Count: 1, StackTargets.Count: 0, PlayerTargets.Count: 0 } candidate
                || candidate.Player != current.Player || candidate.Card != current.Card || candidate.Targets[0] != target
                || !SameCastingChoices(current, candidate)) continue;
            if (result is not null) return null;
            result = offer;
        }
        return result;
    }

    /// <summary>Switch a single player target without synthesizing or changing other choices.</summary>
    public static LegalAction? ForPlayerTarget(PlayerView view, LegalAction pending, PlayerId target)
    {
        if (view.Outcome is not null || view.PendingDecisions.Count != 0 || !target.IsValid
            || pending.Action.Player != view.Viewer || !view.LegalActions.Any(offer => ReferenceEquals(offer, pending))) return null;
        var players = view.Players.Where(player => player.Id == target).Take(2).ToArray();
        if (players.Length != 1 || players[0].HasLost || string.IsNullOrWhiteSpace(players[0].DisplayName)) return null;
        LegalAction? result = null;
        foreach (var offer in view.LegalActions)
        {
            var matches = (pending.Action, offer.Action) switch
            {
                (PlayCardAction { StackTargets.Count: 0 } current,
                    PlayCardAction { Targets.Count: 0, StackTargets.Count: 0, PlayerTargets.Count: 1 } candidate) =>
                    current.Targets.Count + current.PlayerTargets.Count == 1
                    && candidate.Player == current.Player && candidate.Card == current.Card && candidate.PlayerTargets[0] == target
                    && SameCastingChoices(current, candidate),
                (ActivateAbilityAction { Targets.Count: 0, StackTargets.Count: 0, PlayerTargets.Count: 1 } current,
                    ActivateAbilityAction { Targets.Count: 0, StackTargets.Count: 0, PlayerTargets.Count: 1 } candidate) =>
                    candidate.Player == current.Player && candidate.Card == current.Card && candidate.AbilityId == current.AbilityId
                    && candidate.PlayerTargets[0] == target && candidate.ChosenModes is not null && current.ChosenModes is not null
                    && candidate.ChosenModes.SequenceEqual(current.ChosenModes, StringComparer.Ordinal)
                    && candidate.ChosenCostCards is not null && current.ChosenCostCards is not null
                    && candidate.ChosenCostCards.SequenceEqual(current.ChosenCostCards),
                _ => false,
            };
            if (!matches) continue;
            if (result is not null) return null;
            result = offer;
        }
        return result;
    }

    private static bool SameCastingChoices(PlayCardAction current, PlayCardAction candidate) =>
        current.ChosenModes is not null && candidate.ChosenModes is not null
        && candidate.ChosenModes.SequenceEqual(current.ChosenModes, StringComparer.Ordinal)
        && current.ChosenPayment is not null && candidate.ChosenPayment is not null
        && candidate.ChosenPayment.SequenceEqual(current.ChosenPayment)
        && current.ChosenCostCards is not null && candidate.ChosenCostCards is not null
        && candidate.ChosenCostCards.SequenceEqual(current.ChosenCostCards);

    /// <summary>Expose only current server offers inside an authorized payment window.</summary>
    public static IReadOnlyList<LegalAction> PaymentAbilities(PlayerView view) =>
        view.PendingDecisions.Count == 1 && view.PendingDecisions[0].Kind == DecisionKind.PayMana
            ? view.LegalActions.Where(offered => offered.Action is ActivateAbilityAction ability
                && ability.Player == view.Viewer && ability.Targets.Count == 0 && ability.StackTargets.Count == 0).ToArray()
            : Array.Empty<LegalAction>();

    internal static IEnumerable<LegalAction> PaymentSpecialActions(PlayerView view) =>
        view.Outcome is null && view.PendingDecisions is [{ Kind: DecisionKind.PayMana }]
            ? view.LegalActions.Where(offered => offered.Action is TakeSpecialAction action && action.Player == view.Viewer)
            : Array.Empty<LegalAction>();

    /// <summary>
    /// A plain yes-or-no question: one of exactly two options, so the click that chooses is the whole answer and a second
    /// one on the main button would only repeat it.
    /// </summary>
    public static bool AnswersAtOnce(DecisionView decision) => decision.Kind == DecisionKind.YesNo
        && decision is { MinSelections: 1, MaxSelections: 1, RequiresOrdering: false } && decision.Options.Count == 2;

    public static bool CanConfirm(DecisionView decision, IReadOnlyList<string> selected) =>
        decision.MinSelections >= 0 && decision.MaxSelections >= decision.MinSelections &&
        selected.Count >= decision.MinSelections && selected.Count <= decision.MaxSelections &&
        selected.Distinct(StringComparer.Ordinal).Count() == selected.Count &&
        selected.All(id => decision.Options.Where(option => option.Id == id).Take(2).ToArray() is [{ Enabled: true }]) &&
        (!decision.RequiresOrdering || selected.Count == decision.Options.Count);

    /// <summary>
    /// What a question starts with: the intent carried over from the same question or, for a new payment that can be
    /// left to the server, that answer. Confirming is then all it takes; a source or the refusal is still one click away.
    /// </summary>
    /// <remarks>Only a new question starts this way, so an answer the player took back stays taken back.</remarks>
    public static IReadOnlyList<string> OpeningDecisionOptions(PlayerView? previous, PlayerView latest, IReadOnlyList<string> selected)
    {
        var asked = latest.PendingDecisions.FirstOrDefault();
        var isNew = previous is null || previous.Viewer != latest.Viewer
            || previous.PendingDecisions.FirstOrDefault()?.Id != asked?.Id;
        return isNew && asked is { Kind: DecisionKind.PayMana, MinSelections: 1, MaxSelections: 1 }
            && asked.Options.Where(option => option.Id == DecisionOptions.AutoPay).Take(2).ToArray() is [{ Enabled: true }]
                ? new[] { DecisionOptions.AutoPay }
                : RetainedDecisionOptions(previous, latest, selected);
    }

    /// <summary>Carry intent only across the same authorized question and unchanged option meaning.</summary>
    public static IReadOnlyList<string> RetainedDecisionOptions(PlayerView? previous, PlayerView latest, IReadOnlyList<string> selected)
    {
        var before = previous?.PendingDecisions.FirstOrDefault();
        var after = latest.PendingDecisions.FirstOrDefault();
        if (previous is null || previous.Viewer != latest.Viewer || before is null || after is null
            || before.Id != after.Id || before.Kind != after.Kind
            || before.RequiresOrdering != after.RequiresOrdering
            || before.MinSelections != after.MinSelections || before.MaxSelections != after.MaxSelections)
            return Array.Empty<string>();
        return selected.Distinct(StringComparer.Ordinal).Where(id =>
        {
            var oldOptions = before.Options.Where(o => o.Id == id).Take(2).ToArray();
            var newOptions = after.Options.Where(o => o.Id == id).Take(2).ToArray();
            if (oldOptions.Length != 1 || newOptions.Length != 1) return false;
            var old = oldOptions[0]; var current = newOptions[0];
            return old.Enabled && current.Enabled && old.Card == current.Card
                && old.Amount == current.Amount && old.Group == current.Group;
        }).Take(Math.Max(0, after.MaxSelections)).ToArray();
    }

    /// <summary>Presentation only: retain the server label and never infer commands from it.</summary>
    public static string Symbol(GameAction action) => action switch
    {
        PlayCardAction => "▣",
        ActivateAbilityAction => "◇",
        DeclareAttackersAction => "⚔",
        DeclareBlockersAction => "◆",
        PassPriorityAction => "↻",
        _ => "•",
    };

    public static string ButtonLabel(LegalAction offered) => Symbol(offered.Action) + "  " + offered.Label;

    /// <summary>
    /// The received label in the reader's language through the server-text catalogue (<c>Cast {0}</c> with the card
    /// name untouched). A label without a template or translation stays exactly as received.
    /// </summary>
    public static string LocalizedButtonLabel(LegalAction offered) =>
        Symbol(offered.Action) + "  " + TCGEngine.Client.Localization.ServerTextLocalization.Localize(offered.Label);

    /// <summary>Decorate only an exact current disclosed offer of a game with mana symbols; never infer production from cost, color or prose.</summary>
    public static string? ManaIconSymbol(LegalAction offered, PlayerView view, string? gameId)
        => offered.DisplaySymbol is "{W}" or "{U}" or "{B}" or "{R}" or "{G}" or "{C}"
            && FixedManaSymbols(offered, view, gameId) is not null ? offered.DisplaySymbol : null;

    /// <summary>Bounded decorative production from an exact current offer, never a rule inferred from printed prose.</summary>
    public static string? FixedManaSymbols(LegalAction offered, PlayerView view, string? gameId)
    {
        return null;
    }

    /// <summary>Every target domain requires deliberate confirmation.</summary>
    public static bool HasTargets(GameAction action) => Targets(action).Any() || (action switch
    {
        PlayCardAction play => play.StackTargets.Count != 0 || play.PlayerTargets.Count != 0,
        ActivateAbilityAction activation => activation.StackTargets.Count != 0 || activation.PlayerTargets.Count != 0,
        _ => false,
    });

    /// <summary>Names only unambiguous current card/stack targets; inspection-only identities stay private.</summary>
    public static string ButtonLabel(LegalAction offered, PlayerView view, Func<string, object[], string> text)
        => ButtonLabel(offered, view, text, null);

    public static string ButtonLabel(LegalAction offered, PlayerView view, Func<string, object[], string> text, string? gameId)
    {
        if (FixedManaSymbols(offered, view, gameId) is { } symbols)
        {
            var id = ((ActivateAbilityAction)offered.Action).Card;
            return text("match.action.fixed_mana", new object[] { view.AllKnownCards.Single(card => card.Id == id).Name, id.Value, symbols });
        }
        var label = StandardActionLabel(offered, view, text, gameId)
            ?? VCardActionLabel(offered, view, text, gameId)
            ?? NoAttackLabel(offered, view, text, gameId) ?? NamedLandLabel(offered, view, text, gameId)
            ?? OptionalLandLabel(offered, view, text, gameId) ?? LocalizedButtonLabel(offered);
        var costCards = offered.Action switch
        {
            ActivateAbilityAction activation => activation.ChosenCostCards,
            PlayCardAction spell => spell.ChosenCostCards,
            _ => null,
        };
        var sacrificeCast = offered is { Action: PlayCardAction, PresentationHint: ActionPresentationHint.SacrificeCastingCost };
        if (costCards is { Count: 1 or 2 }
            && offered.Action.Player == view.Viewer && view.Outcome is null
            && (sacrificeCast
                ? view.PendingDecisions.Count == 0 && view.LegalActions.Count(current => ReferenceEquals(current, offered)) == 1
                : view.LegalActions.Any(current => ReferenceEquals(current, offered))))
        {
            var sacrifice = sacrificeCast || offered is { Action: ActivateAbilityAction, PresentationHint: ActionPresentationHint.SacrificeActivationCost };
            // A cast with battlefield cost cards but no sacrifice hint is not a hand discard.
            if (!sacrifice && offered.Action is PlayCardAction && view.Zones.Any(zone => zone.Zone.Kind == ZoneKind.Battlefield
                && zone.Cards.Any(card => costCards.Contains(card.Id))))
                return TargetButtonLabel(offered, view, text, label);

            // A targeted sacrifice activation must distinguish both choices in the source menu.
            if (sacrifice && offered.Action is ActivateAbilityAction && view.PendingDecisions.Count == 0)
                label = TargetButtonLabel(offered, view, text, label);
            var targetedSacrificeCast = sacrificeCast && HasTargets(offered.Action);
            string WithCastTarget(string costLabel) => targetedSacrificeCast ? TargetButtonLabel(offered, view, text, costLabel) : costLabel;
            var key = targetedSacrificeCast && costCards.Count == 1 ? "match.action.sacrifice_casting"
                : sacrifice ? "match.action.sacrifice" : "match.action.discard";
            var unknownKey = key + (costCards.Count == 2 ? "_pair_unknown" : "_unknown");
            if (costCards.Distinct().Count() != costCards.Count) return WithCastTarget(text(unknownKey, new object[] { label }));
            var costs = new List<(string Name, long Id)>();
            foreach (var id in costCards)
            {
                var costRows = view.AllKnownCards.Where(card => card.Id == id).Take(2).ToArray();
                var ownHand = view.Zones.Any(zone => zone.Zone == ZoneId.Of(ZoneKind.Hand, view.Viewer)
                    && zone.Cards.Any(card => card.Id == id && card.Revealed));
                var locations = sacrifice ? view.Zones.SelectMany(zone => zone.Cards.Select(card => (zone.Zone, Card: card)))
                    .Where(entry => entry.Card.Id == id).Take(2).ToArray() : [];
                var allowedZone = sacrifice ? locations.Length == 1 && locations[0].Zone.Kind == ZoneKind.Battlefield
                    && costRows.Length == 1 && costRows[0].Controller == view.Viewer : ownHand;
                if (!id.IsValid || !allowedZone || !CardDamageTracker.IsDisclosed(view, id)
                    || costRows.Length != 1 || string.IsNullOrWhiteSpace(costRows[0].Name))
                    return WithCastTarget(text(unknownKey, new object[] { label }));
                costs.Add((costRows[0].Name, id.Value));
            }
            return WithCastTarget(costs.Count == 2
                ? text(key + "_pair_cost", new object[] { label, costs[0].Name, costs[0].Id, costs[1].Name, costs[1].Id })
                : text(key + "_cost", new object[] { label, costs[0].Name, costs[0].Id }));
        }
        if (offered.Action is DeclareBlockersAction { Assignments.Count: > 1 } blocks
            && blocks.Player == view.Viewer && view.Outcome is null && view.PendingDecisions.Count == 0
            && view.LegalActions.Any(current => ReferenceEquals(current, offered))
            && blocks.Assignments.All(pair => pair is not null && pair.Blocker.IsValid && pair.Attacker.IsValid)
            && blocks.Assignments.Select(pair => pair.Blocker).Distinct().Count() == blocks.Assignments.Count
            && blocks.Assignments.All(pair => pair.Attacker == blocks.Assignments[0].Attacker))
        {
            var attacker = blocks.Assignments[0].Attacker;
            var metadata = view.AllKnownCards.Where(card => card.Id == attacker).Take(2).ToArray();
            var attackerLabel = CardDamageTracker.IsDisclosed(view, attacker)
                && view.Zones.Any(zone => zone.Zone.Kind == ZoneKind.Battlefield && zone.Cards.Any(card => card.Id == attacker))
                && metadata.Length == 1 && !string.IsNullOrWhiteSpace(metadata[0].Name)
                ? text("match.action.combat_entity", new object[] { metadata[0].Name, attacker.Value })
                : text("match.action.combat_unknown_attacker", Array.Empty<object>());
            return Symbol(blocks) + "  " + text("match.action.block_group", new object[] { attackerLabel, blocks.Assignments.Count });
        }
        if (offered.Action is AssignCombatDamageBatchAction joint && BandingDamageSelection.IsAuthorized(view, offered))
            return Symbol(joint) + "  " + text("match.combat_damage_batch.offer", [joint.Allocations.Count]);
        if (BandingDamageSelection.OfferLabel(offered, view, text) is { } bandingDamage)
            return Symbol(offered.Action) + "  " + bandingDamage;
        if (offered.Action is AssignCombatDamageAction { DamageToPlayer: >= 0, DamageToBlockers: not null } damage
            && damage.Player == view.Viewer && view.Outcome is null && view.PendingDecisions.Count == 0
            && view.LegalActions.Any(current => ReferenceEquals(current, offered)) && damage.DamageToBlockers.All(amount => amount >= 0))
        {
            // Display received assignment amounts, never infer actual damage or identities from rules/inspection.
            var sources = view.AllKnownCards.Where(card => card.Id == damage.Attacker).Take(2).ToArray();
            var source = damage.Attacker.IsValid && CardDamageTracker.IsDisclosed(view, damage.Attacker)
                && view.Zones.Any(zone => zone.Zone.Kind == ZoneKind.Battlefield && zone.Cards.Any(card => card.Id == damage.Attacker))
                && sources.Length == 1 && !string.IsNullOrWhiteSpace(sources[0].Name)
                ? text("match.action.combat_entity", new object[] { sources[0].Name, damage.Attacker.Value })
                : text("match.action.combat_unknown_attacker", Array.Empty<object>());
            var defenders = view.Players.Where(player => player.Id == damage.Defender).Take(2).ToArray();
            var defender = damage.Defender.IsValid && defenders.Length == 1 && !string.IsNullOrWhiteSpace(defenders[0].DisplayName)
                ? text("match.action.combat_entity", new object[] { defenders[0].DisplayName, damage.Defender.Value })
                : text("match.action.combat_unknown_defender", Array.Empty<object>());
            var amounts = string.Join(" / ", damage.DamageToBlockers);
            var description = damage.DamageToPlayer == 0 && damage.DamageToBlockers.All(amount => amount == 0)
                ? text("match.action.combat_zero", new object[] { source })
                : damage.DamageToPlayer == 0 ? text("match.action.combat_blockers", new object[] { source, amounts })
                : damage.DamageToBlockers.Count == 0 ? text("match.action.combat_player", new object[] { source, damage.DamageToPlayer, defender })
                : text("match.action.combat_split", new object[] { source, amounts, damage.DamageToPlayer, defender });
            return Symbol(damage) + "  " + description;
        }
        return TargetButtonLabel(offered, view, text, label);
    }

    private static string TargetButtonLabel(LegalAction offered, PlayerView view, Func<string, object[], string> text, string label)
    {
        var playerTargets = offered.Action switch
        {
            PlayCardAction { Targets.Count: 0, StackTargets.Count: 0, PlayerTargets.Count: 1 } play => play.PlayerTargets,
            ActivateAbilityAction { Targets.Count: 0, StackTargets.Count: 0, PlayerTargets.Count: 1 } ability => ability.PlayerTargets,
            _ => null,
        };
        if (playerTargets is not null && view.LegalActions.Any(current => ReferenceEquals(current, offered)))
        {
            var id = playerTargets[0];
            var players = view.Players.Where(player => player.Id == id).Take(2).ToArray();
            if (!id.IsValid || players.Length != 1 || players[0].HasLost || string.IsNullOrWhiteSpace(players[0].DisplayName))
                return text("match.action.unavailable_player_target", new object[] { label });
            // The existing generic target template uses only public names and explicit entity ids.
            return text("match.action.card_target", new object[] { label, players[0].DisplayName, id.Value });
        }
        var stackTargets = offered.Action switch
        {
            PlayCardAction { Targets.Count: 0, StackTargets.Count: 1 } play => play.StackTargets,
            ActivateAbilityAction { Targets.Count: 0, StackTargets.Count: 1 } ability => ability.StackTargets,
            _ => null,
        };
        if (stackTargets is not null && view.LegalActions.Any(current => ReferenceEquals(current, offered)))
        {
            var id = stackTargets[0];
            var entries = view.Stack.Where(entry => entry.Id == id).Take(2).ToArray();
            if (!id.IsValid || entries.Length != 1 || string.IsNullOrWhiteSpace(entries[0].Description))
                return text("match.action.unavailable_stack_target", new object[] { label });
            // Only the current server-filtered stack description is displayable; never inspect a source card.
            return text("match.action.stack_target", new object[] { label, entries[0].Description, id.Value });
        }
        var cardTargets = offered.Action switch
        {
            ActivateAbilityAction { Targets.Count: 1, StackTargets.Count: 0 } activation => activation.Targets,
            PlayCardAction { Targets.Count: 1, StackTargets.Count: 0, PlayerTargets.Count: 0 } cast
                when cast.Player == view.Viewer && view.Outcome is null && view.PendingDecisions.Count == 0 => cast.Targets,
            _ => null,
        };
        if (cardTargets is null || !view.LegalActions.Any(current => ReferenceEquals(current, offered)))
            return label;
        var target = cardTargets[0];
        var cards = view.AllKnownCards.Where(card => card.Id == target).Take(2).ToArray();
        if (!CardDamageTracker.IsDisclosed(view, target) || cards.Length != 1
            || string.IsNullOrWhiteSpace(cards[0].Name))
            return text("match.action.hidden_target", new object[] { label });
        return text("match.action.card_target", new object[] { label, cards[0].Name, target.Value });
    }

    private static string? StandardActionLabel(LegalAction offered, PlayerView view, Func<string, object[], string> text, string? gameId)
    {
        return null;
    }

    /// <summary>
    /// VCard's offers in the reader's language: end the Main Phase, continue a phase, play a named card, Lock a card.
    /// </summary>
    /// <remarks>
    /// <b>Only the exact shapes the VCard rules send</b> (<c>VCardRules.GetLegalActions</c>: "End the Main Phase",
    /// "Continue", "Play {name}" with the card's name as <see cref="LegalAction.CardName"/>). Anything else - a
    /// future offer with other prose - stays literal rather than being renamed by a guess. The action, its actor
    /// and the command identity are untouched; only the caption changes.
    /// </remarks>
    internal static string? VCardActionLabel(LegalAction offered, PlayerView view, Func<string, object[], string> text, string? gameId)
    {
        if (gameId != "vcard" || view.Outcome is not null || offered.Action.Player != view.Viewer
            || offered.DisplaySymbol is not null || offered.PresentationHint is not null
            || view.LegalActions.Count(current => ReferenceEquals(current, offered)) != 1) return null;
        var caption = offered.Action switch
        {
            PassPriorityAction when offered.Label == "End the Main Phase" => text("match.vcard.end_main", Array.Empty<object>()),
            PassPriorityAction when offered.Label == "Continue" => text("match.vcard.continue", Array.Empty<object>()),
            PlayCardAction when offered.CardName is { Length: > 0 } name && offered.Label == "Play " + name
                => text("match.vcard.play", new object[] { name }),
            // The Lock turn action (6.2.2.2g, VCardRules.LockOffers): "Lock {name}", or with the note that the card's
            // effect does not run yet - the note is kept, because locking such a card only turns it sideways.
            ActivateAbilityAction { AbilityId: TCGEngine.Games.VCard.VCardRules.LockAbilityId } when offered.CardName is { Length: > 0 } locked
                && offered.Label == "Lock " + locked => text("match.vcard.lock", new object[] { locked }),
            ActivateAbilityAction { AbilityId: TCGEngine.Games.VCard.VCardRules.LockAbilityId } when offered.CardName is { Length: > 0 } locked
                && offered.Label == "Lock " + locked + " (its effect is not supported yet)" => text("match.vcard.lock_unsupported", new object[] { locked }),
            // A World's own ability ("Players may use this ability once on their turn"): the received label repeats the whole
            // printed text, which the card's large view shows beside the button.
            ActivateAbilityAction { AbilityId: TCGEngine.Games.VCard.VCardRules.WorldAbilityId } when offered.CardName is { Length: > 0 } world
                && offered.Label.StartsWith("Use " + world + ": \"", StringComparison.Ordinal) => text("match.vcard.world_ability", new object[] { world }),
            _ => null,
        };
        return caption is null ? null : Symbol(offered.Action) + "  " + caption;
    }

    internal static string? NoAttackLabel(LegalAction offered, PlayerView view, Func<string, object[], string> text, string? gameId)
    {
        return null;
    }

    private static string? OptionalLandLabel(LegalAction offered, PlayerView view, Func<string, object[], string> text, string? gameId)
    {
        return null;
    }

    private static string? NamedLandLabel(LegalAction offered, PlayerView view, Func<string, object[], string> text, string? gameId)
    {
        return null;
    }

    public static IEnumerable<CardInstanceId> Targets(GameAction action) => action switch
    {
        PlayCardAction p => p.Targets,
        ActivateAbilityAction a => a.Targets,
        DeclareAttackersAction a => a.Attackers,
        DeclareBlockersAction b => b.Assignments.SelectMany(a => new[] { a.Blocker, a.Attacker }),
        AssignCombatDamageBatchAction joint => joint.Allocations.SelectMany(allocation => allocation.Blockers.Prepend(allocation.Attacker)).Distinct(),
        _ => Array.Empty<CardInstanceId>(),
    };
}
