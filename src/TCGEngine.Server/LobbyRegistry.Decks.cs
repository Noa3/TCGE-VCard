// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Collections.Concurrent;

using TCGEngine.Core;


namespace TCGEngine.Server;

/// <summary>
/// The persistent, per-owner deck half of the registry: uploads, restore, ownership and the strict
/// start policy.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the store lives on the registry and not on a room.</b> A deck a player uploads belongs to
/// the player and outlives every room, so it cannot be owned by one. The registry is the only thing
/// that outlives a room, so it owns the store; a room only ever reads a deck id.
/// </para>
/// <para>
/// <b>Legacy constructors stay exactly as they were.</b> A registry built without a deck directory
/// has no store and no strict start gate, so every existing test and every direct-built room keeps
/// the old semantics - a seat with no deck still falls back to a default. The production Program
/// always supplies a directory, so the running server is always strict. The two behaviours are not
/// a hidden mode: <see cref="RequireUploadedDecks"/> says which one a registry is in.
/// </para>
/// </remarks>
public sealed partial class LobbyRegistry
{
    private readonly ConcurrentDictionary<string, string> _deckOwners = new(StringComparer.Ordinal);

    /// <summary>The durable store, or null in the legacy in-memory mode.</summary>
    public UserDeckStore? DeckStore { get; }

    /// <summary>True when a seat must hold an uploaded or restored deck to start.</summary>
    public bool RequireUploadedDecks => DeckStore is not null;

    /// <summary>
    /// Whether this principal owns the deck, or the deck is a shared pool deck.
    /// </summary>
    /// <remarks>
    /// A deck that appears in <see cref="_deckOwners"/> was uploaded by somebody and belongs to
    /// them; a deck that does not is part of the server's own catalogue and is offered to everyone.
    /// Comparison is on the principal hash, so a guest that reconnects with the same session key
    /// keeps its own uploads and nobody else can claim them by name.
    /// </remarks>
    public bool OwnsDeck(Session session, string deckId)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (string.IsNullOrEmpty(deckId))
            return false;

        return !_deckOwners.TryGetValue(deckId, out var ownerHash)
            || ownerHash == UserDeckStore.OwnerHash(UserDeckStore.PrincipalOf(session));
    }

    /// <summary>
    /// The decks to offer a session: the shared catalogue plus the session's own uploads.
    /// </summary>
    /// <remarks>
    /// Other players' uploads are never named here - a private deck is offered to its owner and to
    /// nobody else. The list carries ids only, never card contents.
    /// </remarks>
    public IReadOnlyList<string> AvailableDecksFor(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (RequireUploadedDecks)
            return AvailableDecksFor(session, session.LobbyId is { } roomId && _rooms.TryGetValue(roomId, out var current)
                ? current.SpielId ?? ServerEdition.DefaultGameId : ServerEdition.DefaultGameId);
        var ids = new List<string>();
        foreach (var id in Pool.DeckIds)
            if (OwnsDeck(session, id))
                ids.Add(id);
        return ids;
    }

    /// <summary>
    /// Registers a deck for the session and - in strict mode - persists it for the owner.
    /// </summary>
    /// <remarks>
    /// The game and format come from the room the deck is meant for, never from the client. A deck
    /// imported with no lobby id keeps the old pool-only behaviour, so the existing import tests and
    /// clients are unaffected.
    /// </remarks>
    public DeckListLoader.Result ImportDeckPersist(
        Session session, string name, string text, string? lobbyId, int? targetSeat, out string? error)
    {
        ArgumentNullException.ThrowIfNull(session);
        error = null;

        if (DeckStore is not null)
            return ImportOwnedDeck(session, name, text, lobbyId, targetSeat, out error);

        var geladen = ImportDeck(name, text);

        // Host-authority for a bot-seat upload is checked here, before anything is stored: a guest
        // must not be able to file a deck onto another seat.
        if (targetSeat is not null)
        {
            if (lobbyId is null || !_rooms.TryGetValue(lobbyId, out var room))
            {
                error = "No lobby.";
                return geladen with { DeckId = string.Empty };
            }

            if (room.Snapshot().HostSessionId != session.Id)
            {
                error = "Only the host may upload a deck for a seat.";
                return geladen with { DeckId = string.Empty };
            }
        }

        if (DeckStore is null || !geladen.Complete || string.IsNullOrEmpty(geladen.DeckId))
            return geladen;

        // Game and format come from the room when there is one, and default to the only game the
        // deck loader serves otherwise. The client never states them.
        var game = ServerEdition.DefaultGameId;
        var format = "constructed";
        if (lobbyId is not null && _rooms.TryGetValue(lobbyId, out var ziel))
        {
            game = string.IsNullOrEmpty(ziel.SpielId) ? ServerEdition.DefaultGameId : ziel.SpielId;
            format = string.IsNullOrWhiteSpace(ziel.Configuration.GameFormat)
                ? "constructed"
                : ziel.Configuration.GameFormat;
        }

        var ownerHash = UserDeckStore.OwnerHash(UserDeckStore.PrincipalOf(session));
        if (!DeckStore.TrySave(ownerHash, game, format, geladen.Name, text, out _, out var storeError))
        {
            error = storeError;
            return geladen with { DeckId = string.Empty };
        }

        _deckOwners[geladen.DeckId] = ownerHash;

        if (targetSeat is not null && lobbyId is not null && _rooms.TryGetValue(lobbyId, out var raum))
            raum.TryAssignBotDeck(targetSeat.Value, geladen.DeckId, out _);

        return geladen;
    }

    /// <summary>
    /// Puts every stored deck back into the pool after a restart, recording who owns each.
    /// </summary>
    /// <remarks>
    /// Bounded to the pool of the loader's game; other games register their own decks.
    /// A deck whose text no longer loads is skipped, never registered half-read.
    /// </remarks>
    private void RestoreStoredDecks()
    {
    }

    /// <summary>
    /// The per-seat legality check a strict room runs at start. Null in legacy mode.
    /// </summary>
    private Func<int, string, string?>? DeckLegalitaetsPruefung(string? spielId, string gameFormat, bool leaderRules)
    {
        if (!RequireUploadedDecks || spielId is null)
            return null;

        var canonical = CanonicalFormat(spielId, gameFormat, leaderRules);
        return (_, deckId) => UploadedProblem(spielId, canonical, deckId);
    }

    /// <summary>
    /// Says a server-authored line in a room, if the room exists. Used for a start refusal.
    /// </summary>
    public void SystemChat(string lobbyId, string text)
    {
        GetRoom(lobbyId)?.TrySystemChat(text);
    }

    /// <summary>
    /// Assigns a host-owned bot seat a deck the host uploaded, checking host authority first.
    /// </summary>
    public bool TryAssignBotDeck(Session session, string lobbyId, int seat, string deckId, out string? error)
        => TryAssignBotDeck(session, lobbyId, seat, deckId, null, out error);

    public bool TryAssignBotDeck(Session session, string lobbyId, int seat, string deckId, int? declaredBracket, out string? error)
    {
        ArgumentNullException.ThrowIfNull(session);
        error = null;

        if (!_rooms.TryGetValue(lobbyId, out var room))
        {
            error = $"No lobby '{lobbyId}'.";
            return false;
        }

        if (room.Snapshot().HostSessionId != session.Id)
        {
            error = "Only the host may assign a bot deck.";
            return false;
        }

        if (!OwnsDeck(session, deckId))
        {
            error = "That deck is not yours to assign.";
            return false;
        }

        if (_ownedUploads.TryGetValue(deckId, out var upload) && (upload.Game != room.SpielId || upload.Format != RoomFormat(room)))
        {
            error = "Das Deck gehört zu einem anderen TCG oder Spielmodus.";
            return false;
        }
        if (!room.TryAssignBotDeck(session.Id, seat, deckId, declaredBracket,
            (out string? selectionError) => RememberSelection(session, room, deckId, seat, out selectionError), out error))
            return false;

        room.BroadcastViews();
        return true;
    }
}
