// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>Compact decision format: creature options once each, with an explicit end marker for every pile.</summary>
public static class BlockerPileChoice
{
    public const string EndPile = "end-pile";
    public const string AdditionalPiles = "additional-piles";

    public static bool TryRead(DecisionRequest request, DecisionAnswer answer,
        out IReadOnlyList<IReadOnlyList<CardInstanceId>> piles)
    {
        piles = [];
        if (request.Kind != DecisionKind.ChooseBlockerPiles || request.Id != answer.Id
            || request.Options.Count == 0 || request.RequiresOrdering
            || request.Options[0] is not { Id: EndPile, Enabled: true, Card: null, Amount: > 0 } end
            || answer.SelectedOptionIds is not { } selected || selected.Count < end.Amount
            || selected.Count > request.MaxSelections || selected[^1] != EndPile) return false;

        var options = new Dictionary<string, DecisionOption>(StringComparer.Ordinal);
        foreach (var option in request.Options.Skip(1))
            if (option is not { Enabled: true, Card: { IsValid: true } card }
                || option.Id != card.ToString() || !options.TryAdd(option.Id, option)) return false;

        var result = new List<IReadOnlyList<CardInstanceId>>();
        var pile = new List<CardInstanceId>();
        var usedInPile = new HashSet<CardInstanceId>();
        var usedOverall = new HashSet<CardInstanceId>();
        foreach (var id in selected)
        {
            if (result.Count == end.Amount) return false;
            if (id == EndPile)
            {
                result.Add(pile.ToArray());
                pile.Clear();
                usedInPile.Clear();
                continue;
            }
            if (id is null || !options.TryGetValue(id, out var option) || option.Card is not { } card
                || !usedInPile.Add(card) || !usedOverall.Add(card) && option.Group != AdditionalPiles) return false;
            pile.Add(card);
        }
        if (result.Count != end.Amount) return false;
        piles = result;
        return true;
    }
}
