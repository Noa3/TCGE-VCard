// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;

namespace TCGEngine.Games.VCard;

/// <summary>
/// What bot matches showed each card to be worth in a deck, as the deck completer uses it.
/// </summary>
/// <remarks>
/// <b>Measured, not guessed.</b> The numbers come from decks built by chance inside the rules (every card that fits
/// the deck's Element equally likely), each played against the four starter decks in both seats by the bot, and from a
/// ridge-regularised logistic fit of win against which cards a deck held (<c>tools/VCardBotStrength/fit_deck_weights.py</c>).
/// A card's number is its share of the win odds in logit units: positive helped the deck that held it, negative hurt.
/// The file is data like the catalogue: it is regenerated, not edited, and a card it does not list is worth nothing extra.
/// </remarks>
public static class VCardDeckWeights
{
    private const string ResourceName = "TCGEngine.Games.VCard.Data.vcard-deck-weights.json";

    private static readonly Lazy<IReadOnlyDictionary<string, double>> Shipped = new(Load);

    /// <summary>The weights that ship with the module, by card id.</summary>
    public static IReadOnlyDictionary<string, double> Default => Shipped.Value;

    /// <summary>Reads the shipped file.</summary>
    public static IReadOnlyDictionary<string, double> Load()
    {
        using var stream = typeof(VCardDeckWeights).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException($"The deck weights resource '{ResourceName}' is missing from the assembly.");
        return Parse(new StreamReader(stream).ReadToEnd());
    }

    /// <summary>Reads a weights file: <c>{ "cards": { "vcard:aw-001": 0.12, ... } }</c>.</summary>
    public static IReadOnlyDictionary<string, double> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var cards = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var entry in document.RootElement.GetProperty("cards").EnumerateObject())
            cards[entry.Name] = entry.Value.GetDouble();
        return cards;
    }
}
