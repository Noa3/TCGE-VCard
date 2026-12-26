// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The text of a decision's question and options in the reader's language. A game whose questions have their own
/// translated shapes answers first (<see cref="GamePrompt"/>, <see cref="GameOption"/>); every other question goes
/// through the server-text catalogue, and what that does not know stays as received.
/// </summary>
public static partial class DecisionLabels
{
    public static string Prompt(DecisionView decision, Func<string, object[], string> text)
    {
        string? label = null;
        GamePrompt(decision, text, ref label);
        return label ?? TCGEngine.Client.Localization.ServerTextLocalization.Localize(decision.Prompt);
    }

    public static string Option(DecisionView decision, DecisionOption option, Func<string, object[], string> text)
    {
        string? label = null;
        GameOption(decision, option, text, ref label);
        // A label of a card option that is a whole fixed phrase is taken for the card's printed name and stays as received.
        return label ?? TCGEngine.Client.Localization.ServerTextLocalization.Localize(option.Label, allowExact: option.Card is not { IsValid: true });
    }

    /// <summary>True for a question that picks cards from a looked-at part of a library, shown on its own pages.</summary>
    internal static bool IsLibraryPick(DecisionView decision)
    {
        var pick = false;
        GameLibraryPick(decision, ref pick);
        return pick;
    }

    static partial void GamePrompt(DecisionView decision, Func<string, object[], string> text, ref string? label);
    static partial void GameOption(DecisionView decision, DecisionOption option, Func<string, object[], string> text, ref string? label);
    static partial void GameLibraryPick(DecisionView decision, ref bool pick);
}
