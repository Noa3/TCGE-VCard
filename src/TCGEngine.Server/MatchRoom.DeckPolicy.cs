// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

using TCGEngine.Core;

/// <summary>
/// The policy the room applies to decks before a game may start, and the system-chat notice a
/// refusal leaves behind.
/// </summary>
/// <remarks>
/// <b>Why this is a separate file.</b> The start line in <see cref="MatchRoom.TryStart"/> builds the
/// engine and owns the seat checks; this file owns the one question the start line could not answer
/// on its own - whether a seat's deck is acceptable under the format the room actually plays, asked
/// as a callback the registry supplies so the room does not have to know what a format is. Keeping it
/// apart means the engine-building code is not edited every time a game adds a legality rule.
/// </remarks>
public sealed partial class MatchRoom
{
    public Func<string, string?>? UploadedDeckNameLookup { get; init; }
    /// <summary>Whether a session owns the selected deck's private validation details.</summary>
    public Func<string, string, bool>? CanReadDeckDiagnostic { get; init; }
    /// <summary>
    /// When true, a seat with no deck blocks the start, humans and bots alike.
    /// </summary>
    /// <remarks>
    /// <b>Explicit, never implied.</b> The production server sets this and hands every seat a deck it
    /// restored or received. A test- or legacy-built room leaves it false and keeps the older
    /// behaviour, where a seat falls back to a default deck. The flag is named here rather than
    /// hidden inside the deck lookup, so a reader can see which mode a room is in and a test can
    /// prove both.
    /// </remarks>
    public bool RequireUploadedDecks { get; init; }

    /// <summary>
    /// The cards behind a deck the game's own pool does not hold - an uploaded deck, by id.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why a callback rather than a richer pool.</b> A game's pool is read-only once built and is
    /// shared by every room; an uploaded deck is one player's and arrives after the pool exists.
    /// Registering it into the pool would mutate shared process state and hand one room's upload to
    /// every other room playing that game. Asking for the cards instead lets a read-only pool deal a
    /// deck it was never told about, without a second pool and without touching the first.
    /// </para>
    /// <para>
    /// Returns the card ids of an uploaded deck, or null for a deck this callback does not own - in
    /// which case the room falls back to the game's own pool. It is consulted before the pool
    /// everywhere the room asks whether a deck exists or what it holds, so the underlying
    /// <see cref="Pool"/> stays exactly the game's own and is used unchanged for the rules and the
    /// simulation.
    /// </para>
    /// </remarks>
    public Func<string, IReadOnlyList<string>?>? UploadedDeckLookup { get; init; }

    /// <summary>
    /// The finishes of an uploaded deck's copies by card id, or null for a deck without any and for a deck this
    /// callback does not own.
    /// </summary>
    /// <remarks>
    /// Asked beside <see cref="UploadedDeckLookup"/> when the match starts and put into the seat's
    /// <see cref="PlayerConfig.Finishes"/>: cosmetic, already checked against the printings by the registry, and
    /// never a reason to refuse a start.
    /// </remarks>
    public Func<string, IReadOnlyDictionary<string, string>?>? UploadedDeckFinishes { get; init; }

    /// <summary>
    /// The finish of each copy of an uploaded deck's printings whose copies differ, by card id, or null for a deck
    /// without any; put into the seat's <see cref="PlayerConfig.MixedFinishes"/> beside <see cref="UploadedDeckFinishes"/>.
    /// </summary>
    public Func<string, IReadOnlyDictionary<string, IReadOnlyList<string>>?>? UploadedDeckMixedFinishes { get; init; }

    /// <summary>
    /// An extra legality check the registry supplies, run for every seat - bot seats included -
    /// immediately before the engine is built.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>What it adds over the built-in check.</b> The room's own format check runs only when a
    /// game format is named on the lobby. A lobby that chose a TCG and no format string would then
    /// start with decks nobody re-checked. This callback is the registry's way to enforce the
    /// chosen TCG and format anyway, using the same rules object the game would play with.
    /// </para>
    /// <para>
    /// <b>The registry resolves a deck the pool does not hold.</b> It receives the seat index and the
    /// deck id; an uploaded deck - which the process's own pool does not carry - is looked up by the
    /// registry, using the same cards the room would deal (see <see cref="UploadedDeckLookup"/> and
    /// <see cref="DeckFuer"/>).
    /// </para>
    /// <para>
    /// Returns null when the deck is acceptable, or a private diagnostic. Module validators may
    /// name cards; the room must authorize the recipient instead of publishing this text.
    /// </para>
    /// </remarks>
    public Func<int, string, string?>? DeckLegalitaet { get; init; }

    /// <summary>
    /// The cards this room would deal for a deck id, or null when nothing knows the id.
    /// </summary>
    /// <remarks>
    /// <b>Uploaded first, the game's pool second.</b> The order is fixed in one place so the start
    /// line, the deck chooser and the bot assignment cannot disagree about which decks exist - a
    /// disagreement that once let a deck be accepted in one place and refused in another.
    /// </remarks>
    private IReadOnlyList<string>? DeckCardsOrNull(string deckId)
    {
        if (string.IsNullOrEmpty(deckId))
            return null;

        if (UploadedDeckLookup?.Invoke(deckId) is { Count: > 0 } uploaded)
            return uploaded;

        return Cards.DeckIds.Contains(deckId) ? (SpielPool ?? Pool).GetDeckById(deckId) : null;
    }

    /// <summary>Whether this room can deal a deck id at all - an uploaded one or the game's own.</summary>
    private bool KnownDeck(string deckId) =>
        !string.IsNullOrEmpty(deckId)
        && (UploadedDeckLookup?.Invoke(deckId) is { Count: > 0 } || Cards.DeckIds.Contains(deckId));

    /// <summary>
    /// Assigns a deck to a bot seat the host owns, checking the caller is the host.
    /// </summary>
    /// <remarks>
    /// <b>Atomic host authority, bot occupancy and the known-deck lookup.</b> The seat and the deck
    /// are checked under the same lock as the authority check, so a refused caller can never have
    /// moved anything. The overload without a host id stays for a caller that already holds this
    /// authority (for example a registry method that has checked it); the runtime build uses this
    /// one.
    /// </remarks>
    public bool TryAssignBotDeck(string hostSessionId, int seat, string deckId, out string? error)
        => TryAssignBotDeck(hostSessionId, seat, deckId, null, out error);

    public bool TryAssignBotDeck(string hostSessionId, int seat, string deckId, int? declaredBracket, out string? error)
        => TryAssignBotDeck(hostSessionId, seat, deckId, declaredBracket, null, out error);

    internal bool TryAssignBotDeck(string hostSessionId, int seat, string deckId, int? declaredBracket,
        PersistDeckSelection? persistSelection, out string? error)
    {
        lock (_gate)
        {
            error = null;

            if (!string.Equals(Configuration.HostSessionId, hostSessionId, StringComparison.Ordinal))
            {
                error = "Only the host may assign a bot deck.";
                return false;
            }

            return TryAssignBotDeck(seat, deckId, declaredBracket, persistSelection, out error);
        }
    }

    /// <summary>
    /// Assigns a deck to a bot seat the host owns. Host-authority is enforced by the caller.
    /// </summary>
    /// <remarks>
    /// The seat must be a bot seat (or empty, in which case nothing is assigned here - the seat has
    /// no bot to hold a deck), and the deck must be one this room's game knows - its own pool or an
    /// uploaded deck the room was given a lookup for. Returning the reason rather than throwing keeps
    /// a bad assignment a refused command, not a dropped connection.
    /// </remarks>
    public bool TryAssignBotDeck(int seat, string deckId, out string? error)
        => TryAssignBotDeck(seat, deckId, null, out error);

    public bool TryAssignBotDeck(int seat, string deckId, int? declaredBracket, out string? error)
        => TryAssignBotDeck(seat, deckId, declaredBracket, null, out error);

    private bool TryAssignBotDeck(int seat, string deckId, int? declaredBracket,
        PersistDeckSelection? persistSelection, out string? error)
    {
        lock (_gate)
        {
            error = null;

            if (Started)
            {
                error = "The game has already started.";
                return false;
            }

            if (seat < 0 || seat >= _seats.Count)
            {
                error = $"No seat {seat}.";
                return false;
            }

            var target = _seats[seat];
            if (!target.IsBot)
            {
                error = $"Seat {seat} is not a bot seat.";
                return false;
            }

            if (!KnownDeck(deckId))
            {
                error = "That deck is not available for a bot seat.";
                return false;
            }

            if (persistSelection is not null && !persistSelection(out error)) return false;
            target.DeckId = deckId;
            target.TakeGameChoice(declaredBracket);
            return true;
        }
    }

    /// <summary>
    /// Appends a server-authored line to the room chat and pushes it to every connected member.
    /// </summary>
    /// <remarks>
    /// <b>Why the failure lives in chat.</b> A host who presses start and is refused sees an error
    /// on the button; the other players see nothing and keep waiting. A system line puts the same
    /// reason in the room where everyone is looking. The text is authored here and carries only the
    /// seat number and a reason - never a deck list and never a credential.
    /// </remarks>
    public bool TrySystemChat(string text)
    {
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            if (!_chat.TrySystem(text, out var added))
                return false;

            if (added)
            {
                var update = new ChatStateMessage { RoomId = LobbyId, Entries = _chat.Read() };
                foreach (var seat in _seats.Where(s => !s.IsBot && s.Connected && s.SessionId is not null))
                    if (_sinks.TryGetValue(seat.SessionId!, out var target))
                        target.Send(update);
            }

            return true;
        }
    }

    /// <summary>
    /// Refuses a start for a deck reason, and says so in room chat. Returns false so a caller writes
    /// it as the return value of <see cref="TryStart"/>.
    /// </summary>
    /// <remarks>
    /// <b>Only reached after the host check.</b> <see cref="TryStart"/> refuses a non-host before any
    /// deck question is asked, so a start attempt by somebody other than the host never injects a
    /// line into the room - the chat notice is for the table, not for whoever pressed the button.
    /// This method accepts public text only. Private validator details are filtered separately
    /// by RefuseDeckStart before the caller receives its own correlated error.
    /// </remarks>
    private bool RefuseStart(string reason)
    {
        TrySystemChat(reason);
        return false;
    }

    private const string PublicDeckProblem = "Deckprüfung fehlgeschlagen; bitte das Deck im Editor prüfen.";

    private string DeckDiagnosticForHost(int seatIndex, string diagnostic)
    {
        var seat = _seats[seatIndex];
        var allowed = CanReadDeckDiagnostic?.Invoke(Configuration.HostSessionId, seat.DeckId)
            ?? (seat.SessionId == Configuration.HostSessionId && !seat.IsBot);
        return allowed ? diagnostic : PublicDeckProblem;
    }

    private bool RefuseDeckStart(int seatIndex, string diagnostic, out string? error)
    {
        error = NichtKonform(seatIndex, DeckDiagnosticForHost(seatIndex, diagnostic));
        // The chat is a shared durable history, even when the requesting host owns this deck.
        return RefuseStart(NichtKonform(seatIndex, PublicDeckProblem));
    }

    /// <summary>
    /// The refusal sentence an admission check leaves behind, filtered per deck.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Owning seat zero is not owning the other seats' decks.</b> A host that started the room may
    /// read the identity details of a deck it owns, and of any deck the lobby's own authorization
    /// callback grants it. The opponent's hidden deck stays hidden even though the refusal is about
    /// it: the correlated error is delivered to the host, and a host that learns which opponent card
    /// stopped the match has learned the opponent's deck.
    /// </para>
    /// <para>
    /// A detail that belongs to no deck - "two seats named one deck id for different lists" - is
    /// dropped rather than shown: it names seat names and deck ids, and it is not this channel's
    /// business. The public sentence is then the whole answer.
    /// </para>
    /// </remarks>
    private string AdmissionError(string publicReason, IReadOnlyList<MatchAdmissionDiagnostic> diagnostics)
    {
        var readable = new List<string>();

        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.DeckId is null)
                continue;

            var allowed = CanReadDeckDiagnostic is not null
                ? CanReadDeckDiagnostic(Configuration.HostSessionId, diagnostic.DeckId)
                : _seats.Any(seat => !seat.IsBot
                    && seat.SessionId == Configuration.HostSessionId
                    && seat.DeckId == diagnostic.DeckId);

            if (allowed)
                readable.Add(diagnostic.Detail);
        }

        return readable.Count == 0 ? publicReason : publicReason + " " + string.Join("; ", readable);
    }

    /// <summary>
    /// The public refusal line for a seat: its display name and seat number, never a deck list.
    /// </summary>
    private string NichtKonform(int seatIndex, string grund) =>
        NichtKonform(new[] { _seats[seatIndex] }, grund);

    /// <summary>The public refusal line for a set of seats, by display name and seat number.</summary>
    private string NichtKonform(IReadOnlyList<Seat> seats, string grund)
    {
        var who = string.Join(", ", seats.Select(s => $"Deck von {AnzeigeName(s)} (Platz {s.Index})"));
        return $"{who} nicht konform: {grund}";
    }

    /// <summary>
    /// A seat's name as it may appear in a public line: control characters removed and bounded, so a
    /// name cannot smuggle a line break into the transcript or the chat.
    /// </summary>
    private static string AnzeigeName(Seat seat)
    {
        var safe = new string((seat.DisplayName ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();

        if (safe.Length == 0)
            return seat.IsBot ? "Bot" : "ein Spieler";

        return safe.Length > 40 ? safe[..40] : safe;
    }
}
