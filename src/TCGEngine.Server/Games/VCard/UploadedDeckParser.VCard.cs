// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

using TCGEngine.Core;
using TCGEngine.Games.VCard;

/// <summary>
/// The VCard part of the deck import: VCard deck text is read by the reader the deck workshop writes for.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why VCard does not go through <see cref="DeckFormats.Read"/>.</b> A VCard deck file is this engine's own: no
/// other tool writes one, and the workshop names every card by name, set and number
/// (<see cref="VCardDeckSource.LineName"/>). Five VCard names carry a parenthesis of their own ("CyYu (Shark Mode)",
/// a card of the Water starter deck), and the shared grammar reads a name only up to its first parenthesis, so
/// <c>3 CyYu (Shark Mode) (AW) 5</c> was not a readable line here while the workshop read it back as the card.
/// <see cref="DeckList.ParseText"/> takes the last parenthesis for the set and is the reader the workshop's own
/// load uses; with it the room reads a VCard deck exactly as the workshop that wrote it.
/// </para>
/// <para>
/// <b>The same refusals as every other upload.</b> Every warning of the reader refuses the deck, and so does a
/// sideboard: <see cref="DeckList.ParseText"/> passes over a <c>SIDEBOARD:</c> line and would read the cards under
/// it into the main deck, so such a line is refused here before reading.
/// </para>
/// </remarks>
public static partial class UploadedDeckParser
{
    private static bool TryReadVCard(string text, string name, out DeckFormats.Parsed parsed, out string? error)
    {
        parsed = null!;
        error = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim('\r', ' ', '\t');
            if (line.StartsWith("SIDEBOARD:", StringComparison.OrdinalIgnoreCase) || line.StartsWith("SB:", StringComparison.OrdinalIgnoreCase)
                || line.Equals("Sideboard", StringComparison.OrdinalIgnoreCase))
            {
                error = "The deck carries a sideboard or extra section, which is not supported here.";
                return false;
            }
        }
        var read = DeckList.ParseText(text, name);
        if (read.Warnings.Count > 0)
        {
            error = read.Warnings[0];
            return false;
        }
        parsed = new DeckFormats.Parsed(read.Name, read.Format, read.Leader,
            read.Cards.Select(entry => new DeckFormats.Entry(entry.Name, entry.Count, entry.SetCode, entry.CollectorNumber)).ToArray(),
            Array.Empty<string>(), Array.Empty<string>()) { Versions = read.Versions };
        return true;
    }

    /// <summary>Why a VCard line names no card, in words that say how to name one; null for another game.</summary>
    private static string? VCardRefusal(TCGEngine.Core.IDeckSource source, DeckFormats.Entry entry)
    {
        if (source is not VCardDeckSource vcard || entry.SetCode is not null || entry.CollectorNumber is not null) return null;
        var named = vcard.CardsNamed(entry.Name);
        return named.Count == 0
            ? $"The deck names a card this game does not have: '{entry.Name}'."
            : $"'{entry.Name}' names {named.Count} VCard card(s); a VCard deck names each card by set and number, "
              + $"for example '{entry.Count} {VCardDeckSource.LineName(named[0])}'.";
    }
}
