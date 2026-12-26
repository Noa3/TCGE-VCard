// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>The heading of a match and of its result: the edition's own name in a single-game edition, the table's in the full one.</summary>
public static class EditionTitle
{
    /// <summary>The edition's name spaced like the table titles: "T C G E  /  N A M E".</summary>
    public static string Of(string tableTitle)
    {
        if (UiLook.Edition is null) return tableTitle;
        var words = ClientEdition.ApplicationName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => string.Join(' ', word.ToUpperInvariant().ToCharArray()));
        return string.Join("  /  ", words);
    }
}
