// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The words the deck workshop shows for VCard: kinds, Elements, a card's identity line and every open point of a
/// deck, as catalogue keys.
/// </summary>
/// <remarks>
/// <para>
/// <b>Godot-free.</b> Every method takes the catalogue lookup as a function (<c>key, arguments -&gt; text</c>): the
/// screen hands it <c>UiLocalization.Text</c>, a test hands it the JSON catalogue, and both read the same keys.
/// </para>
/// <para>
/// <b>The rules speak, this only words them.</b> An open point is a <see cref="VCardDeckProblem"/> that
/// <see cref="VCardDeckCheck"/> took from the module's validator; the numbers in a sentence are the ones the
/// problem carries. Card names stay as printed; the Element and kind words are the game's vocabulary in the
/// player's language.
/// </para>
/// </remarks>
public static class VCardWorkshopText
{
    /// <summary>The four kinds in the order the deck list shows them, by the type token a definition carries.</summary>
    public static IReadOnlyList<string> Kinds { get; } = new[] { "Vt", "Mascot", "Support", "World" };

    /// <summary>The Power Levels a VTuber can print.</summary>
    public static IReadOnlyList<int> PowerLevels { get; } = new[] { 8, 9, 10 };

    /// <summary>What separates the items of a list in the player's language.</summary>
    private static string Separator(Func<string, object[], string> text) => text("deck_vcard.list_separator", Array.Empty<object>());

    /// <summary>The catalogue key naming a kind, or null for a token that is no VCard kind.</summary>
    public static string? KindKey(string? kind) => kind switch
    {
        "Vt" => "deck_vcard.kind.vt",
        "Mascot" => "deck_vcard.kind.mascot",
        "Support" => "deck_vcard.kind.support",
        "World" => "deck_vcard.kind.world",
        _ => null,
    };

    /// <summary>The catalogue key naming an Element, or null for a word that is no VCard Element.</summary>
    public static string? ElementKey(string? element) => VCardElements.Of(element) is null ? null
        : "deck_vcard.element." + element!.ToLowerInvariant();

    /// <summary>An Element in the player's language; an unknown word stays as the catalogue prints it.</summary>
    public static string Element(string element, Func<string, object[], string> text) =>
        ElementKey(element) is { } key ? text(key, Array.Empty<object>()) : element;

    /// <summary>The kind token of a VCard definition (its first type), or null.</summary>
    public static string? KindOf(CardDefinition card) => card.Types.FirstOrDefault(type => KindKey(type) is not null);

    /// <summary>The Element a VCard definition prints, or null for a card without one.</summary>
    public static string? ElementOf(CardDefinition card) => card.Types.FirstOrDefault(type => VCardElements.Of(type) is not null);

    /// <summary>Set and collector number: what tells two cards of one name apart.</summary>
    public static string Identity(CardDefinition card) => (card.SetCode + " " + card.CollectorNumber).Trim();

    /// <summary>
    /// The second line of a catalogue tile: the card's identity, kind and Element, e.g. "AW 1 · VTuber · Water". The
    /// identity comes first: it is what tells two tiles of one name apart, and a narrow tile cuts the end of the line.
    /// </summary>
    public static string TileLine(CardDefinition card, Func<string, object[], string> text)
    {
        ArgumentNullException.ThrowIfNull(card);
        var parts = new List<string> { Identity(card) };
        if (KindKey(KindOf(card)) is { } kind) parts.Add(text(kind, Array.Empty<object>()));
        if (ElementOf(card) is { } element) parts.Add(Element(element, text));
        return string.Join(" · ", parts.Where(part => part.Length > 0));
    }

    /// <summary>The number a tile shows beside its line: the Power Level of a VTuber, nothing for the others.</summary>
    public static string? Stats(CardDefinition card) =>
        DeckSections.VCardPowerLevel(card) is { } level ? "PL " + level.ToString(CultureInfo.InvariantCulture) : null;

    /// <summary>What a deck row shows after the name, so two rows of one name can be told apart: "PL8 · RS 19".</summary>
    public static string RowTag(CardDefinition card) =>
        DeckSections.VCardPowerLevel(card) is { } level
            ? "PL" + level.ToString(CultureInfo.InvariantCulture) + " · " + Identity(card)
            : Identity(card);

    /// <summary>One open point of a deck as a sentence in the player's language.</summary>
    public static string Problem(VCardDeckProblem problem, Func<string, object[], string> text)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(text);
        return problem.Rule switch
        {
            VCardDeckRule.DeckSize => text("deck_vcard.problem.size", new object[] { problem.Limit, problem.Count }),
            VCardDeckRule.PowerLevel8 => text("deck_vcard.problem.power_level_8", new object[] { problem.Limit }),
            VCardDeckRule.Elements => text("deck_vcard.problem.elements", new object[] { problem.Limit, problem.Count,
                string.Join(Separator(text), (problem.Elements ?? Array.Empty<string>()).Select(element => Element(element, text))) }),
            VCardDeckRule.Copies => text(problem.Kind == VCardCardKind.Mascot ? "deck_vcard.problem.copies_mascot" : "deck_vcard.problem.copies",
                new object[] { problem.CardName, problem.Count, problem.Limit }),
            VCardDeckRule.NoPlayablePrinting => text("deck_vcard.problem.unplayable", new object[] { problem.CardName }),
            VCardDeckRule.UnknownCard => text("deck_vcard.problem.unknown", new object[] { problem.CardId }),
            // A refusal no probe isolates keeps the validator's own sentence.
            _ => text("deck_validation.source", new object[] { problem.Message }),
        };
    }

    /// <summary>What the deck holds that the rules count: Power Level 8 VTubers and Elements, for the deck heading.</summary>
    public static string Summary(IEnumerable<(CardDefinition Card, int Copies)> deck, Func<string, object[], string> text)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var pl8 = 0;
        var elements = new List<string>();
        foreach (var (card, copies) in deck)
        {
            if (copies <= 0) continue;
            if (DeckSections.VCardPowerLevel(card) == 8) pl8 += copies;
            if (ElementOf(card) is { } element && !elements.Contains(element, StringComparer.OrdinalIgnoreCase)) elements.Add(element);
        }
        return text("deck_vcard.summary", new object[] { pl8,
            elements.Count == 0 ? "–" : string.Join(Separator(text), elements.Select(element => Element(element, text))) });
    }

    /// <summary>
    /// Why a deck text names no VCard card on a line, with the lines that would: a name alone stands for several
    /// cards. Null when the name is unknown altogether or names a card exactly.
    /// </summary>
    public static string? AmbiguousName(VCardDeckSource source, string name, Func<string, object[], string> text)
    {
        ArgumentNullException.ThrowIfNull(source);
        var cards = source.CardsNamed(name);
        if (cards.Count == 0) return null;
        // Two lines are example enough; the sentence already says how many cards the name stands for.
        var examples = string.Join(Separator(text), cards.Take(2).Select(VCardDeckSource.LineName));
        return text("deck_vcard.load.name_only", new object[] { name.Trim(), cards.Count, examples });
    }
}
