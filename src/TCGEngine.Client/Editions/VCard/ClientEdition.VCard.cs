// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client;

public static partial class ClientEdition
{
    /// <summary>The name in the window title.</summary>
    public const string ApplicationName = "TCGE VCard";

    /// <summary>The folder under the user's local application data that holds this client's replays.</summary>
    public const string DataFolderName = "TCGE VCard";

    /// <summary>The game a deck workshop opened outside a room shows, and the one a nameless room is read as.</summary>
    public static string DefaultGameId => TCGEngine.Games.VCard.VCardOffer.GameId;

    // The whole application wears VCard's look: palette, frames, menu pictures and name plate.
    static partial void ApplyLook() => Presentation.UiLook.Edition = Presentation.EditionLook.VCard;
}
