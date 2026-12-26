// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Bots;

public sealed partial class ChoicePolicy
{
    /// <summary>The printed card type whose body (power plus toughness) this ranking reads.</summary>
    private const string RankedBodyType = "Creature";

    /// <summary>Rank only complete private look/hand/bottom questions using the authorized printed bodies.</summary>
    private static Dictionary<CardInstanceId, long>? LibraryPickRanks(PlayerView view, DecisionView question)
    {
        if (question.Kind != DecisionKind.ChooseOne || question.MinSelections != 1 || question.MaxSelections != 1
            || question.RequiresOrdering) return null;
        var printed = Enumerable.Range(2, 3).FirstOrDefault(count => question.Prompt.StartsWith($"Look {count}: ", StringComparison.Ordinal));
        var count = question.Options.Count switch { 2 => 2, 6 => 3, 24 => 4, _ => 0 };
        if (printed == 0 || count == 0 || count > printed || question.Prompt.Length <= "Look 2: ".Length) return null;
        var positions = new Dictionary<int, CardInstanceId>();
        var index = 0;
        foreach (var order in LibraryOrders(Enumerable.Range(1, count).ToArray()))
        {
            var option = question.Options[index++];
            if (!option.Enabled || option.Card is not { IsValid: true } card
                || option.Id != $"hand-{order[0]}-bottom-{string.Concat(order.Skip(1))}"
                || option.Label != $"Take card {order[0]}; put {string.Join(", ", order.Skip(1))} on bottom (top to bottom)") return null;
            if (positions.TryGetValue(order[0], out var previous) && previous != card) return null;
            positions[order[0]] = card;
        }
        if (positions.Values.Distinct().Count() != count) return null;
        var ranks = new Dictionary<CardInstanceId, long>();
        foreach (var id in positions.Values)
        {
            var inspections = view.InspectableCards.Where(card => card.Id == id).Take(2).ToArray();
            if (inspections.Length != 1 || inspections[0].Zone != ZoneId.Of(ZoneKind.Library, view.Viewer)
                || view.AllKnownCards.Any(card => card.Id == id)) return null;
            var card = inspections[0];
            // This bounded strategy prefers a stronger printed body, nothing else about the card.
            var worth = card.Types.Contains(RankedBodyType, StringComparer.Ordinal)
                ? Math.Max(0, (long)card.PrintedPower + card.PrintedToughness) : 0;
            ranks[id] = -worth;
        }
        return ranks;
    }

    private static IEnumerable<int[]> LibraryOrders(int[] values)
    {
        if (values.Length == 0) { yield return []; yield break; }
        foreach (var first in values)
            foreach (var rest in LibraryOrders(values.Where(value => value != first).ToArray()))
                yield return new[] { first }.Concat(rest).ToArray();
    }
}
