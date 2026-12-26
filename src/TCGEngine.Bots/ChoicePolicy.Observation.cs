// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Bots;

public sealed partial class ChoicePolicy
{
    /// <summary>First-offer decisions with count, order and compound answer handling.</summary>
    public static DecisionAnswer? ChooseFirstObservedAnswer(PlayerView view, DecisionId id)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (!view.Viewer.IsValid || !id.IsValid || view.Outcome is not null) return null;
        var matches = view.PendingDecisions.Where(question => question.Id == id).Take(2).ToArray();
        if (matches.Length != 1) return null;
        var question = matches[0];
        if (question.Kind == DecisionKind.ChooseBlockerPiles) return ChooseObservedBlockerPiles(view, question);
        return SelectAnswer(question.Id, question.Options, question.MinSelections, question.MaxSelections,
            question.RequiresOrdering, skipDisabled: true,
            option => question.Kind == DecisionKind.PayMana && option.Id == DecisionOptions.Decline ? long.MaxValue : 0);
    }

    /// <summary>Default decision strategy using only the chooser's authorized projection.</summary>
    /// <remarks>Legacy custom full-state scores are intentionally not invoked by this entry point.</remarks>
    public static DecisionAnswer? ChooseObservedAnswer(PlayerView view, DecisionId id)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (!view.Viewer.IsValid || !id.IsValid || view.Outcome is not null) return null;
        var matches = view.PendingDecisions.Where(question => question.Id == id).Take(2).ToArray();
        if (matches.Length != 1) return null;
        var question = matches[0];
        if (question.Kind == DecisionKind.ChooseBlockerPiles) return ChooseObservedBlockerPiles(view, question);
        var libraryRanks = LibraryPickRanks(view, question);
        var cards = view.AllKnownCards.GroupBy(card => card.Id).Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single());
        long Rank(DecisionOption option)
        {
            if (question.Kind == DecisionKind.PayMana)
                return option.Id == DecisionOptions.Decline ? long.MaxValue : 0;
            if (libraryRanks is not null && option.Card is { } lookedCard && libraryRanks.TryGetValue(lookedCard, out var libraryRank))
                return libraryRank;
            if (question.Kind == DecisionKind.ChooseCard && option.Card is { } cardId && cards.TryGetValue(cardId, out var card))
                return (long)card.Power + card.Toughness;
            // No printed-identity or private-inspection fallback for unknown/opaque candidates.
            return 0;
        }
        var minimum = question.MinSelections;
        // These received land-search programs benefit from taking the offered number of lands. Do not force
        // maximum selection for unrelated optional sacrifices, discards, or other card choices.
        var landSearchLimit = question.Prompt switch
        {
            "Choose up to ten land cards from your library to put onto the battlefield tapped for this spell." => 10,
            "Choose up to two basic land cards from your library to put onto the battlefield tapped for this spell."
                or "Choose up to two Forest cards from your library to put onto the battlefield for this spell."
                or "Choose up to two Forest cards from your library to put onto the battlefield tapped for this spell."
                or "Choose up to two basic land cards or Gate cards from your library to put onto the battlefield tapped for this spell."
                or "Choose up to two basic land cards from your library to reveal, put one onto the battlefield tapped and the other into your hand for this spell."
                or "Choose up to two basic land cards from your library to put onto the battlefield tapped for this activated ability."
                or "Choose up to two basic land cards from your library for this activated ability." => 2,
            _ => 0,
        };
        if (landSearchLimit > 0 && question.Kind == DecisionKind.ChooseCard && minimum == 0 && !question.RequiresOrdering
            && question.MaxSelections == Math.Min(landSearchLimit, question.Options.Count(option => option.Enabled)))
            minimum = question.MaxSelections;
        // A search the bot cast to fill its own graveyard, or a return of its own creatures:
        // taking as many as offered is what the spell is for.
        if (TakeAllPrompt().IsMatch(question.Prompt) && question.Kind == DecisionKind.ChooseCard && minimum == 0 && !question.RequiresOrdering)
            minimum = question.MaxSelections;
        return SelectAnswer(question.Id, question.Options, minimum, question.MaxSelections,
            question.RequiresOrdering, skipDisabled: true, Rank);
    }

    private static DecisionAnswer? ChooseObservedBlockerPiles(PlayerView view, DecisionView question)
    {
        if (question.MinSelections <= 0 || question.MaxSelections < question.MinSelections) return null;
        var battlefield = view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Battlefield)
            .SelectMany(zone => zone.Cards).ToArray();
        // Bound the explicit pile separators by public combat objects, not just the advertised count.
        if (question.MinSelections > battlefield.Where(card => card.IsAttacking).Select(card => card.Id).Distinct().Count()) return null;
        var untapped = battlefield.Where(card => !card.IsTapped).Select(card => card.Id).ToHashSet();
        var request = new DecisionRequest(question.Id, view.Viewer, question.Kind, question.Prompt,
            question.Options, question.MinSelections, question.MaxSelections) { RequiresOrdering = question.RequiresOrdering };
        return ChooseBlockerPiles(request, untapped.Contains);
    }

    private static DecisionAnswer? ChooseBlockerPiles(DecisionRequest request, Func<CardInstanceId, bool> isUntapped)
    {
        if (!request.Id.IsValid || !request.Player.IsValid || request.RequiresOrdering || request.Options.Count == 0
            || request.Options[0] is not { Id: BlockerPileChoice.EndPile, Enabled: true, Card: null, Amount: > 0 } end
            || end.Amount != request.MinSelections) return null;

        // The assignment is random. Singletons avoid the unresolved over-cap case without guessing
        // a destination or a rules outcome. Extra creatures and cross-pile reuse are optional.
        var cards = request.Options.Skip(1).Where(option => option is { Enabled: true, Card: { } card } && isUntapped(card))
            .Take(Math.Min(end.Amount, request.MaxSelections - end.Amount)).ToArray();
        var selected = new List<string>();
        for (var pile = 0; pile < end.Amount; pile++)
        {
            if (pile < cards.Length) selected.Add(cards[pile].Id);
            selected.Add(BlockerPileChoice.EndPile);
        }
        var answer = new DecisionAnswer(request.Id, selected.ToArray());
        return BlockerPileChoice.TryRead(request, answer, out _) ? answer : null;
    }

    private static DecisionAnswer? SelectAnswer(DecisionId id, IReadOnlyList<DecisionOption> options,
        int minimum, int maximum, bool ordering, bool skipDisabled, Func<DecisionOption, long>? rank)
    {
        if (minimum < 0 || maximum < minimum) return null;
        // The validator resolves an ID to its first original occurrence, even if disabled.
        var distinct = options.DistinctBy(option => option.Id, StringComparer.Ordinal);
        var candidates = (skipDisabled ? distinct.Where(option => option.Enabled) : distinct).ToArray();
        if (candidates.Length < minimum) return null;
        if (ordering && (candidates.Length != options.Count || candidates.Length > maximum)) return null;
        var count = ordering ? candidates.Length : Math.Min(maximum, Math.Max(minimum, Math.Min(1, candidates.Length)));
        if (count == 0) return new DecisionAnswer(id, Array.Empty<string>());
        IEnumerable<DecisionOption> ranked = rank is null ? candidates : candidates.OrderBy(rank);
        return new DecisionAnswer(id, ranked.Take(count).Select(option => option.Id).ToArray());
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"\AChoose up to (?:two|three|four|five) [a-z ]+ cards from your library to put into your graveyard\.\z|\AChoose up to two creature cards of the chosen type in your graveyard to return to the battlefield\.\z")]
    private static partial System.Text.RegularExpressions.Regex TakeAllPrompt();
}
