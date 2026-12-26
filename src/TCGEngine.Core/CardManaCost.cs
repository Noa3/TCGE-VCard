// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text;

namespace TCGEngine.Core;

/// <summary>
/// The printed mana cost of a card, as the string a client draws next to the card's name.
/// </summary>
/// <remarks>
/// <para>
/// <b>Two sources, in one order.</b> A definition that carries the cost as it was printed
/// (<see cref="CardDefinition.PrintedManaCost"/>) hands it back untouched - the raw string is the
/// truth, including the empty string a land prints and the variable "{X}" a spell prints. Only a
/// definition that predates the field, or was written by hand without it, is derived from
/// <see cref="CardDefinition.ManaValue"/> and <see cref="CardDefinition.ManaColors"/>.
/// </para>
/// <para>
/// <b>Null is not "no cost".</b> Null on the definition means the data never said what the card
/// costs, so this derives what it can. An empty <see cref="CardDefinition.PrintedManaCost"/> means
/// the card genuinely prints nothing, which is a land or an effect that has no mana cost at all.
/// A derived nonland with no generic cost and no colours prints "{0}", because that is what a card
/// that costs zero mana actually shows. Not every old card can be derived - a variable cost has
/// no fixed generic number and no colour - and the honest answer there is what the definition
/// printed, never an invented "{X}".
/// </para>
/// </remarks>
public static class CardManaCost
{
    /// <summary>
    /// The printed mana cost as text: the raw string when the definition carries one, otherwise
    /// the cost derived from the generic value and the coloured symbols.
    /// </summary>
    /// <returns>
    /// The printed cost, or null when it cannot be stated from the data at hand. Null is the
    /// answer for a symbol the engine does not recognise, because a guessed symbol is a card the
    /// client shows wrong and a replay cannot reproduce.
    /// </returns>
    public static string? FromDefinition(CardDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        // As printed, byte for byte - empty included. "Present" is not "non-empty": a land's ""
        // is a real answer, and deriving a "{0}" from it would be a lie.
        if (definition.PrintedManaCost is not null)
            return definition.PrintedManaCost;

        // A land that lost its printed string still prints no cost. A basic land's ManaColors
        // names what it *produces*, not what it costs, so deriving from them would show "{G}" on
        // a card that is free to play.
        if (definition.HasType("Land"))
            return string.Empty;

        var builder = new StringBuilder();

        if (definition.ManaValue > 0)
            builder.Append('{')
                .Append(definition.ManaValue.ToString(CultureInfo.InvariantCulture))
                .Append('}');

        foreach (var name in definition.ManaColors)
        {
            var symbol = ColourSymbol(name);

            // An unrecognised symbol stops the derivation instead of dropping the symbol: a cost
            // that silently loses a colour is a card the mana rules will let a player cast wrong.
            if (symbol is null)
                return null;

            builder.Append('{').Append(symbol).Append('}');
        }

        // Nothing generic, nothing coloured, and not a land: a zero-cost card. This is the one
        // case a hand-written definition needs and a variable-cost card cannot be told apart from
        // in this data - which is why the raw string exists for the variable case.
        return builder.Length == 0 ? "{0}" : builder.ToString();
    }

    /// <summary>
    /// One <see cref="CardDefinition.ManaColors"/> entry as the letter it prints as, or null for a
    /// name this engine does not know.
    /// </summary>
    /// <remarks>
    /// Accepts both spellings the codebase uses: the catalogue stores the printed letter ("R") and
    /// a hand-written data file spells the colour out ("Red"). They are the same colour and
    /// normalising here keeps that in one place rather than in every reader.
    /// </remarks>
    private static string? ColourSymbol(string name)
    {
        var trimmed = name.Trim();

        if (trimmed.Length == 0)
            return null;

        return trimmed.ToUpperInvariant() switch
        {
            "W" or "WHITE" => "W",
            "U" or "BLUE" => "U",
            "B" or "BLACK" => "B",
            "R" or "RED" => "R",
            "G" or "GREEN" => "G",
            "C" or "COLORLESS" => "C",
            _ => null,
        };
    }
}
