// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Projects catalogue cards into the engine's card model - once, for both the pool and the rules.
/// </summary>
/// <remarks>
/// <para>
/// <b>Two callers, one mapping.</b> The pool needs definitions for the ids it deals; the rules need
/// definitions for everything a deck may contain. A second copy of this mapping would drift from the
/// first, and the symptom would be a card that reads one way in the lobby and another in the match.
/// </para>
/// <para>
/// <b>What goes where, and why.</b> <see cref="CardDefinition.RulesText"/> stays empty unless the
/// catalogue marked the text as a rule: 419 of the 423 Power Level 9 and 10 texts are prose, and
/// copying prose there would invite a reader to parse flavour as an instruction. The printed text
/// survives in <see cref="CardDefinition.OracleText"/> for display either way.
/// </para>
/// <para>
/// <b>VCard concepts stay in VCard.</b> Power level, element and the evolution link are not
/// <see cref="CardDefinition"/> ideas; the rules read them from <see cref="VCardCard"/> in the
/// catalogue. Only the power level is copied, into
/// <see cref="CardStats.Extra"/> - a view needs it, and a view cannot open the catalogue.
/// </para>
/// </remarks>
public static class VCardDefinitions
{
    /// <summary>Every definition the catalogue can produce, by card id.</summary>
    public static IReadOnlyDictionary<string, CardDefinition> Build(VCardCatalog catalogue)
    {
        ArgumentNullException.ThrowIfNull(catalogue);

        var definitions = new Dictionary<string, CardDefinition>(catalogue.Count, StringComparer.Ordinal);
        foreach (var card in catalogue.Cards)
            definitions[card.Id] = ToDefinition(card, catalogue.DataVersion);

        return definitions;
    }

    /// <summary>Projects one catalogue card into the engine's card model.</summary>
    public static CardDefinition ToDefinition(VCardCard card, string dataVersion)
    {
        ArgumentNullException.ThrowIfNull(card);

        string[] types = card.Element is null
            ? [card.Kind.ToString()]
            : [card.Kind.ToString(), card.Element];

        var stats = new CardStats(0, 0);
        if (card.PowerLevel is { } level)
            stats = new CardStats(0, 0)
            {
                Extra = new Dictionary<string, int>(StringComparer.Ordinal) { [PowerLevelKey] = level },
            };

        return new CardDefinition
        {
            Id = card.Id,
            Name = card.Name,
            OracleText = card.Text ?? string.Empty,
            RulesText = card.TextKind == VCardTextKind.Rule ? card.Text ?? string.Empty : string.Empty,
            Types = types,
            Tags = [card.SetCode],
            Stats = stats,
            SetCode = card.SetCode,
            CollectorNumber = card.CollectorNumber ?? string.Empty,
            Rarity = card.Printings.FirstOrDefault(printing => printing.Playable)?.Rarity ?? string.Empty,
            RulesVersion = dataVersion,
        };
    }

    /// <summary>Key under which the printed power level travels in <see cref="CardStats.Extra"/>.</summary>
    public const string PowerLevelKey = "powerLevel";
}
