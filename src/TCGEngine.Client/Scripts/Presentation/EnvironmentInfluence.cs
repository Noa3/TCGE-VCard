// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public readonly record struct EnvironmentWeights(float White, float Blue, float Black, float Red, float Green)
{
    public static EnvironmentWeights Neutral => default;
    public float Total => White + Blue + Black + Red + Green;
}

/// <summary>Presentation affinity, never card legality or current rules colour identity.</summary>
public static class EnvironmentInfluence
{
    public static EnvironmentWeights FromView(PlayerView view, PlayerId? controller)
        => FromCards(PublicBattlefieldCards(view).Where(card => !controller.HasValue || card.Controller == controller));

    public static IReadOnlyDictionary<PlayerId, EnvironmentWeights> ForControllers(PlayerView view, IEnumerable<PlayerId> controllers)
        => ForControllers(view, controllers, out _);

    internal static IReadOnlyDictionary<PlayerId, EnvironmentWeights> ForControllers(PlayerView view, IEnumerable<PlayerId> controllers, out CardView[] cards)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(controllers);
        var requested = controllers.Distinct().ToArray();
        if (requested.Length == 0) { cards = []; return new Dictionary<PlayerId, EnvironmentWeights>(); }
        // Snapshot-local only: a later disclosure change must never reuse an older public-card set.
        var visible = cards = PublicBattlefieldCards(view).ToArray();
        return requested.ToDictionary(controller => controller,
            controller => FromCards(visible.Where(card => card.Controller == controller)));
    }

    private static IEnumerable<CardView> PublicBattlefieldCards(PlayerView view)
    {
        var known = new Dictionary<CardInstanceId, CardView>(view.AllKnownCards.Count);
        foreach (var card in view.AllKnownCards) known.TryAdd(card.Id, card);
        var conflicts = TableLayout.ConflictingBoardIdentities(view);
        foreach (var reference in view.Zones.Where(z => z.Zone.Kind == ZoneKind.Battlefield)
                     .SelectMany(z => z.Cards).Where(r => r.Revealed && !conflicts.Contains(r.Id)).DistinctBy(r => r.Id))
            if (known.TryGetValue(reference.Id, out var card)) yield return card;
    }

    private static EnvironmentWeights FromCards(IEnumerable<CardView> cards)
    {
        var groups = new Dictionary<(string Name, int Affinity), int>();
        foreach (var card in cards)
        {
            var key = (card.Name, Affinity(card));
            groups.TryGetValue(key, out var count);
            groups[key] = count + 1;
        }
        var sums = new float[5];
        foreach (var (key, count) in groups)
        {
            // First copy counts fully; further copies diminish, saturating at four.
            var strength = 1f + .25f * Math.Min(3, count - 1);
            var colours = 0;
            for (var i = 0; i < 5; i++) if ((key.Affinity & (1 << i)) != 0) colours++;
            var weight = 1f / Math.Max(1, colours);
            for (var i = 0; i < 5; i++)
                if ((key.Affinity & (1 << i)) != 0) sums[i] += weight * strength;
        }
        var divisor = Math.Max(4f, sums.Sum());
        return new(sums[0] / divisor, sums[1] / divisor, sums[2] / divisor, sums[3] / divisor, sums[4] / divisor);
    }

    private static int Affinity(CardView card)
    {
        var mask = 0;
        // Farben is the null-safe projection of optional wire ManaColors.
        foreach (var term in card.Farben) mask |= AffinityBit(term);
        bool land = card.Types.Contains("Land", StringComparer.OrdinalIgnoreCase);
        foreach (var term in card.Types)
        {
            // The view already carries effective types (cards that change other cards' types).
            // Imported multi-subtype fields can be grouped. Never expand a menu of mana choices.
            if (land && term.Any(char.IsWhiteSpace))
                foreach (var subtype in term.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)) mask |= AffinityBit(subtype);
            else mask |= AffinityBit(term);
        }
        // Starter data has no land subtypes. Match only the exact public basic land name,
        // and only on a land, never arbitrary rules text or hidden definitions.
        if (land) mask |= AffinityBit(card.Name);
        return mask;
    }

    private static int AffinityBit(string term)
    {
        if (Matches(term, "white", "w", "plains")) return 1;
        if (Matches(term, "blue", "u", "island")) return 2;
        if (Matches(term, "black", "b", "swamp")) return 4;
        if (Matches(term, "red", "r", "mountain")) return 8;
        return Matches(term, "green", "g", "forest") ? 16 : 0;
    }

    private static bool Matches(string term, string colour, string symbol, string land) =>
        string.Equals(term, colour, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(term, symbol, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(term, land, StringComparison.OrdinalIgnoreCase);
}
