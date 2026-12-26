// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Core;

/// <summary>
/// What a game module has to publish so the server can offer it without knowing what it is.
/// </summary>
/// <remarks>
/// <para>
/// <b>So the core names the game, the format and the rules together.</b> A module registers
/// itself once at startup; the server then asks the registry which games there are, which formats
/// one has, and which rules object plays it. Nothing in the server changes when another module
/// arrives, and nothing in one game changes when another is added - which is the property that makes
/// "add a trading card game" mean adding a module rather than editing the lobby.
/// </para>
/// <para>
/// <b>Not a plugin system.</b> The registry is a list built in code, and a module is present
/// because the program referenced it. Loading assemblies by name at runtime would buy nothing
/// here and would cost a place where a game's name decides what a lobby does.
/// </para>
/// </remarks>
public sealed record Spielangebot
{
    /// <summary>Stable id a deck file and a lobby both use (one lowercase word).</summary>
    public required string Id { get; init; }

    /// <summary>What the game is called on a shelf, for a menu.</summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// The formats this game offers, by name. Not the format objects themselves: a client builds
    /// its menu from the names, and a server validates against the module that owns them.
    /// </summary>
    public required IReadOnlyList<string> Formats { get; init; }

    /// <summary>Builds a fresh rules object. A match owns one, and rules objects hold match state.</summary>
    public required Func<IGameRules> RegelnErzeugen { get; init; }

    /// <summary>
    /// The cards this game deals, by deck id.
    /// </summary>
    /// <remarks>
    /// <b>Part of the game, not of the server.</b> One server-wide pool would deal one game's starter decks
    /// to a lobby of another game, and the rules would look them up and find nothing. The pool travels with
    /// the game because the cards are a property of the game, and a second server-wide list of them would
    /// be a second place to forget one.
    /// </remarks>
    public required IReadOnlyDictionary<string, IReadOnlyList<string>> Decks { get; init; }

    /// <summary>
    /// The cards this game deals, for a lobby that asks a game rather than naming a pool.
    /// </summary>
    /// <remarks>
    /// Built once per registration rather than per lobby: a pool loads its catalogue, and a
    /// thirteen-megabyte catalogue per lobby would make creating a room an expensive operation for
    /// reasons nobody asked for. The pool is read-only once built, so sharing it is safe - and a
    /// lobby that dealt from it and changed it would be the bug, which the interface does not
    /// offer: there is no way to add a deck through this.
    /// </remarks>
    public required ICardPool CardPool { get; init; }

    /// <summary>
    /// The seats this game supports, at least and at most.
    /// </summary>
    /// <remarks>
    /// <b>A property of the game, like its formats.</b> The printed rules decide how many people
    /// can sit at the table - for a two-player game a four-seat lobby is not a variant, it is a game
    /// that does not exist. The defaults keep the server's 2..6 window, so a game that says nothing
    /// behaves as before.
    /// </remarks>
    public int MinPlayers { get; init; } = 2;

    /// <summary>See <see cref="MinPlayers"/>.</summary>
    public int MaxPlayers { get; init; } = 6;

    /// <summary>
    /// Whether this game has team seating (2v2 and the like).
    /// </summary>
    /// <remarks>
    /// Same reasoning as the seat count: teams are a property of the rules that define them, and
    /// a game with no team rules must not be able to start a team table that then plays without
    /// any.
    /// </remarks>
    public bool TeamsAllowed { get; init; } = true;

    /// <summary>
    /// The starting life total for a format in this game.
    /// </summary>
    /// <param name="formatName">The format the lobby named, if any.</param>
    /// <param name="leaderRoom">Whether the lobby asked for a format with a designated leader card (the lobby's saved flag).</param>
    /// <param name="wunsch">The life total the lobby asked for, or zero for "no opinion".</param>
    /// <remarks>
    /// The default is: an explicit number the lobby gave, otherwise nothing - zero, meaning the
    /// rules decide it. Returning the request unchanged is the honest answer for a game whose
    /// rules set life during setup rather than here, and it is what stops a game with no opinion
    /// from being handed another game's number.
    /// </remarks>
    public Func<string?, bool, int, int> Startleben { get; init; } =
        (_, _, wunsch) => wunsch;
}

/// <summary>
/// The games this server can start, by id.
/// </summary>
/// <remarks>
/// <para>
/// <b>Registered once, at startup, by the program that knows what it ships.</b> The registry
/// itself is empty until somebody calls <see cref="Registriere"/>, so a test that builds a registry
/// and a lobby gets whatever the program registered rather than a global that a previous test left
/// in a state. That is the difference between a lookup and a shared mutable service, and it is why
/// a lobby's game name cannot depend on test order.
/// </para>
/// <para>
/// <b>An unknown name is refused, not defaulted.</b> A lobby that fell back to another game would deal
/// that game's decks, apply its starting life and run its phases to a game the host asked to be
/// something else. The caller gets a list of what there is instead, which is also what a client
/// needs to build a menu.
/// </para>
/// </remarks>
public sealed class SpielRegistry
{
    private readonly Dictionary<string, Spielangebot> _spiele =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The games registered here, in registration order.</summary>
    public IReadOnlyCollection<Spielangebot> Spiele => _spiele.Values;

    /// <summary>Whether a game is registered, and whether it has the named format.</summary>
    public bool Kennt(string spielId, string format) =>
        _spiele.TryGetValue(spielId, out var spiel)
        && (string.IsNullOrWhiteSpace(format)
            || spiel.Formats.Any(f => string.Equals(f, format, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Whether a game is registered at all.</summary>
    public bool Kennt(string spielId) => _spiele.ContainsKey(spielId);

    /// <summary>
    /// The formats of one game, or an empty list for a game nobody registered.
    /// </summary>
    public IReadOnlyList<string> FormateVon(string spielId) =>
        _spiele.TryGetValue(spielId, out var spiel)
            ? spiel.Formats
            : Array.Empty<string>();

    /// <summary>
    /// The decks of one game, or an empty map for a game nobody registered.
    /// </summary>
    /// <remarks>
    /// Empty rather than null, so a caller asks for a deck and gets a "no such deck" answer
    /// instead of a null reference at the point where a seat is being dealt. The lobby's own
    /// check is then the one that refuses, with the deck id in the message.
    /// </remarks>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> DecksVon(string spielId) =>
        _spiele.TryGetValue(spielId, out var spiel)
            ? spiel.Decks
            : new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>The deck ids a game offers, for a lobby's dropdown and a deck check.</summary>
    public IReadOnlyList<string> DeckIdsVon(string spielId) =>
        DecksVon(spielId).Keys.ToList();

    /// <summary>
    /// The game a format name belongs to, or null when no game offers it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A lobby is created with a format name and nothing else, so somebody has to turn that name
    /// into a game. The obvious implementation - keep the game id in the lobby - would make every
    /// client invent a game id and would let a lobby claim to play one game in another's format.
    /// </para>
    /// <para>
    /// <b>Ambiguity is refused, not resolved.</b> Two games offering the same format name is a
    /// real possibility and not a mistake to paper over: a lobby created with that name could
    /// mean two different games, and picking one would deal the other one's decks. The caller gets
    /// null and asks.
    /// </para>
    /// </remarks>
    public string? SpielIdAusFormat(string? formatName)
    {
        if (string.IsNullOrWhiteSpace(formatName))
            return null;

        var treffer = _spiele.Values
            .Where(s => s.Formats.Contains(formatName, StringComparer.OrdinalIgnoreCase))
            .Select(s => s.Id)
            .ToList();

        return treffer.Count == 1 ? treffer[0] : null;
    }

    /// <summary>Every registered game, in registration order.</summary>
    public IReadOnlyList<Spielangebot> AlleGames() => _spiele.Values.ToList();

    /// <summary>
    /// The game a lobby gets when it named no format at all.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A lobby with no format used to mean "Constructed", because Constructed was the only thing
    /// there was. Saying that here instead makes it a fact about the registry rather than an
    /// assumption in the lobby - and the assumption was the bug: the lobby refused to start any
    /// game it had not been told the name of, including the one it had always started.
    /// </para>
    /// <para>
    /// <b>First registered, and that is a choice with a reason.</b> A server offers the game it was
    /// told to lead. With one game the answer is forced; with several, registration order is the
    /// order the host intended, and guessing alphabetically would silently change what an unnamed
    /// lobby plays when a second game is added.
    /// </para>
    /// </remarks>
    public Spielangebot? Standardspiel() => _spiele.Values.FirstOrDefault();

    /// <summary>
    /// The game a lobby is playing: the one that offers its format, or the default when it named
    /// none.
    /// </summary>
    public string? SpielIdAusFormatOderStandard(string? formatName) =>
        SpielIdAusFormat(formatName) ?? Standardspiel()?.Id;

    /// <summary>
    /// The starting life total for a lobby in a format.
    /// </summary>
    /// <param name="spielId">The game being played.</param>
    /// <param name="formatName">The format the lobby named, if any.</param>
    /// <param name="leaderRoom">Whether the lobby asked for a format with a designated leader card (the lobby's saved flag).</param>
    /// <param name="wunsch">
    /// The life total the lobby asked for, or zero for "no opinion".
    /// </param>
    /// <remarks>
    /// <para>
    /// <b>The game answers, and a number wins.</b> A game says what a format starts at, and an
    /// explicit number overrides it - except where the format fixes the number itself. That exception
    /// belongs to the game too, which is why the game gets the lobby's flag as an input rather than the
    /// lobby resolving it.
    /// </para>
    /// </remarks>
    public int Startleben(string spielId, string? formatName, bool leaderRoom, int wunsch) =>
        _spiele.TryGetValue(spielId, out var spiel)
            ? spiel.Startleben(formatName, leaderRoom, wunsch)
            : wunsch;

    /// <summary>
    /// A factory for a game's rules, or null when the game nobody registered.
    /// </summary>
    /// <remarks>
    /// A factory rather than an instance, and it is a lambda so the null check happens here once
    /// instead of at every caller with a null-forgiving operator in between. A caller that wanted a
    /// rules object and got one built by the registry knows the game exists; a caller that got null
    /// knows it does not, and neither has to trust a bang it cannot check.
    /// </remarks>
    public Func<IGameRules>? RegelfabrikFuer(string spielId) =>
        _spiele.TryGetValue(spielId, out var spiel) ? spiel.RegelnErzeugen : null;

    /// <summary>One registered game by id, or null when nobody registered it.</summary>
    public Spielangebot? Angebot(string spielId) =>
        _spiele.GetValueOrDefault(spielId);

    /// <summary>What a client builds its menu from: every game with its formats.</summary>
    public IReadOnlyList<Spielangebot> Angebote() => _spiele.Values.ToList();

    /// <summary>
    /// A fresh rules object for a game, or null when the game is unknown.
    /// </summary>
    /// <remarks>
    /// A new object every call, never a shared one. A rules object holds the format it was
    /// configured with and reads it while the match runs; a single instance for the whole server
    /// would give every lobby in the process the same format, and the second one created would
    /// silently play the first one's game.
    /// </remarks>
    /// <summary>
    /// The card pool of one game, or null when the game nobody registered.
    /// </summary>
    /// <remarks>
    /// Null rather than an empty pool: an empty pool would let a lobby be created and then fail
    /// at the first deck, and the failure would name a deck id rather than the game that had none.
    /// </remarks>
    public ICardPool? PoolFuer(string spielId) =>
        _spiele.TryGetValue(spielId, out var spiel) ? spiel.CardPool : null;

    public IGameRules? RegelnFuer(string spielId) =>
        _spiele.TryGetValue(spielId, out var spiel) ? spiel.RegelnErzeugen() : null;

    /// <summary>
    /// Adds a game, or reports that its id is taken.
    /// </summary>
    /// <remarks>
    /// Refused rather than overwritten, because a duplicate id means two modules disagree about
    /// what a lobby of that game is, and the second registration would win silently. Whoever
    /// registered second would find that their format list, their rules and somebody else's deck
    /// validation all disagree - and the first sign of it would be a game that plays wrong rules.
    /// </remarks>
    public bool Registriere(Spielangebot angebot, out string? error)
    {
        ArgumentNullException.ThrowIfNull(angebot);
        error = null;

        if (string.IsNullOrWhiteSpace(angebot.Id))
        {
            error = "Ein Spiel braucht eine Kennung.";
            return false;
        }

        if (_spiele.ContainsKey(angebot.Id))
        {
            error = $"Das Spiel '{angebot.Id}' ist bereits registriert. "
                  + "Zwei Module mit derselben Kennung würden verschiedenes unter demselben Namen "
                  + "anbieten.";
            return false;
        }

        _spiele[angebot.Id] = angebot;
        return true;
    }

    /// <summary>
    /// The error a caller should report for an unknown game or format, listing what there is.
    /// </summary>
    /// <remarks>
    /// The list is part of the message on purpose: a client that asked for a game this server does
    /// not have needs to know what it does have, and an operator reading a log needs the same line
    /// to tell a typo from a version difference.
    /// </remarks>
    public string? Formatfehler(string spielId, string format)
    {
        if (Kennt(spielId) is false)
        {
            var vorhanden = string.Join(", ", _spiele.Keys);
            return $"Unbekanntes Spiel '{spielId}'. Vorhanden: {(vorhanden.Length > 0 ? vorhanden : "keine")}.";
        }

        if (Kennt(spielId, format))
            return null;

        var erlaubt = string.Join(", ", _spiele[spielId].Formats);
        return $"Das Spiel '{spielId}' kennt das Format '{format}' nicht. Erlaubt: {erlaubt}.";
    }
}
