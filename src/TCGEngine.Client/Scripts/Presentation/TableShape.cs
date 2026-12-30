// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>What a create-table form has to ask, read from the table sizes the server offers for a game.</summary>
public static class TableShape
{
    /// <summary>The limits of the game that plays this format, or null when the server named none (an older server).</summary>
    public static GameTableLimits? Of(IReadOnlyList<GameTableLimits>? offered, string? format) =>
        string.IsNullOrWhiteSpace(format) ? null
            : offered?.FirstOrDefault(limits => limits.Formats.Contains(format.Trim(), StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Whether the game is played by one fixed number of people without teams: nothing about the seating is left to choose,
    /// so a form leaves it out. Unknown limits are never such a game.
    /// </summary>
    public static bool OneArrangement(GameTableLimits? limits) =>
        limits is { TeamsAllowed: false } && limits.MinPlayers == limits.MaxPlayers && limits.MinPlayers >= 2;

    /// <summary>The seating the room is created with when the form does not ask: a duel for two, otherwise free-for-all.</summary>
    public static string Seating(GameTableLimits limits) => limits.MaxPlayers == 2 ? LobbyFormat.Duel : LobbyFormat.FreeForAll;
}
