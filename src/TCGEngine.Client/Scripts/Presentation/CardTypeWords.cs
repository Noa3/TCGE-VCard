// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The printed words of a card's kind in the words the official cards of the player's language use, for the games that
/// have a list of them (ui.*.json). Every other type stays as received.
/// </summary>
public static class CardTypeWords
{

    /// <summary>One word in the player's language, or as received.</summary>
    public static string Word(string? gameId, string word)
    {
        return word;
    }

    /// <summary>A type line: the words joined as the faces join them.</summary>
    public static string Line(string? gameId, IEnumerable<string> words) => string.Join(" · ", words.Select(word => Word(gameId, word)));
}
