// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// How the VCard module presents itself to a server: one game, three point formats, a fresh rules
/// object per match.
/// </summary>
/// <remarks>
/// <para>
/// <b>The decks and the pool travel with the game.</b> A lobby that asked for VCard must be dealt VCard
/// cards. The failure this prevents is the one the other modules' remarks describe: a lobby dealt
/// another game's starter decks, whose definitions these rules cannot find, and the error surfacing in
/// the middle of a match instead of at the lobby.
/// </para>
/// <para>
/// <b>Three formats, and they differ only in the winning score.</b> Standard is three points, Quick one
/// and Marathon five (rule 2.1.0.1 makes the number the format's decision). A "quick" format that also
/// shrank the deck would be a different game with a familiar name.
/// </para>
/// <para>
/// <b>Two seats, no teams.</b> The rules describe a duel: one Active Spot each (3.1.2.1), one shared
/// World Spot (3.3.0.1), and combat between two Active VTubers (7.3.0.1). A four-seat table is not a
/// variant of that, and no rule defines teams.
/// </para>
/// </remarks>
public static class VCardOffer
{
    /// <summary>The game id a deck file and a lobby both use.</summary>
    public const string GameId = "vcard";

    /// <summary>The registration, with a fresh rules object per call.</summary>
    public static Spielangebot Build() => new()
    {
        Id = GameId,
        DisplayName = "VCard TCG",
        Formats = VCardFormat.All.Select(format => format.Name).ToList(),
        RegelnErzeugen = () => new VCardRules(VCardCatalog.Load(), DeckLists()),
        Decks = DeckLists(),
        CardPool = Pool(),

        MinPlayers = 2,
        MaxPlayers = 2,
        TeamsAllowed = false,

        // VCard has no life total: the score starts at zero and reaching the format's target wins
        // (2.1.0.1, 7.4.3.2). A lobby's life setting is therefore not consulted - a match started at
        // twenty would be a match no rule in this game can explain.
        Startleben = (format, leaderRules, wunsch) => 0,
    };

    /// <summary>The two starter decks, expanded from (id, copies) into plain card-id lists.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> DeckLists() =>
        VCardStarterDecks.Decks().ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<string>)pair.Value
                .SelectMany(entry => Enumerable.Repeat(entry.Id, entry.Count))
                .ToList(),
            StringComparer.Ordinal);

    /// <summary>The card pool this game deals from: its starter decks and the catalogue.</summary>
    public static ICardPool Pool() =>
        new SimpleCardPool(DeckLists(), VCardDefinitions.Build(VCardCatalog.Load()).Values.ToArray());

    /// <summary>
    /// Registers this game, reporting rather than throwing on a duplicate.
    /// </summary>
    /// <remarks>
    /// A duplicate id means two modules disagree about what a lobby called "vcard" is, and throwing here
    /// would take the server down at startup for a mistake a warning would have caught. The error is
    /// returned and the caller decides.
    /// </remarks>
    public static bool RegisterIn(SpielRegistry registry, out string? error)
    {
        ArgumentNullException.ThrowIfNull(registry);

        if (registry.Kennt(GameId) is false)
            return registry.Registriere(Build(), out error);

        error = $"The game '{GameId}' is already registered (existing formats: "
                + $"{string.Join(", ", registry.FormateVon(GameId))}).";
        return false;
    }
}
