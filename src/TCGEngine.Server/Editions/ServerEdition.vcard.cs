// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

public static partial class ServerEdition
{
    /// <summary>The game id used when none is named.</summary>
    public const string DefaultGameId = TCGEngine.Games.VCard.VCardOffer.GameId;

    /// <summary>The folder under the user's local application data that holds decks, replays and accounts.</summary>
    public const string DataFolderName = "TCGE VCard";

    /// <summary>The server's name in its start text.</summary>
    public const string ServerName = "TCGE VCard server";

    /// <summary>The author line of the start text.</summary>
    public const string Author = "Author: Noa3";

    /// <summary>The release shown in the start text and at /health: the version the edition's tree sets for every project.</summary>
    public static string Release { get; } = typeof(ServerEdition).Assembly.GetName().Version!.ToString(3);
}
