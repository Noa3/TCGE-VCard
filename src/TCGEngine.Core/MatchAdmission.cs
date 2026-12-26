// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Collections.Generic;

namespace TCGEngine.Core;

/// <summary>One seat's deck as the caller supplied it, before anything is keyed by deck id.</summary>
/// <remarks>
/// <para>
/// The deck id is a name a lobby agreed on; the card list is what the seat actually holds. Two seats
/// can name one deck id and mean two different decks, and a match that keys decks by that name before
/// looking at the lists deals one seat the other seat's cards while recording both. This record keeps
/// the pair together for exactly as long as it takes to refuse that case.
/// </para>
/// <para>
/// The list is the caller's; a rules module that certifies it must copy what it keeps.
/// </para>
/// </remarks>
public readonly record struct SeatDeck(
    PlayerId Seat,
    string DisplayName,
    string DeckId,
    IReadOnlyList<string> Cards);

/// <summary>
/// The card list a seat will actually be dealt, or the reason that question has no answer.
/// </summary>
/// <remarks>
/// <para>
/// <b>One list, decided once.</b> A rules module may already hold a deck under the id a seat asked
/// for - a lobby imported it, a tutorial registered it, a test built the pool with it. Auditing the
/// list the caller passed while the game deals the one the module already held is how an unsupported
/// card reached play while the audit reported the deck clean. The module answers this question before
/// the seed is drawn, and the answer is what gets certified, dealt and recorded.
/// </para>
/// <para>
/// A conflict between the two lists is a refusal, not a silent preference for either: the caller and
/// the module disagree about what the seat is holding, and picking one would rewrite the recording.
/// </para>
/// </remarks>
public readonly record struct DeckResolution(
    bool Accepted,
    IReadOnlyList<string> Cards,
    string? Conflict)
{
    /// <summary>This list is the one the seat will be dealt.</summary>
    public static DeckResolution Use(IReadOnlyList<string> cards) => new(true, cards, null);

    /// <summary>The supplied list and the module's own list disagree; nothing is dealt.</summary>
    public static DeckResolution Refuse(string conflict) => new(false, Array.Empty<string>(), conflict);
}

/// <summary>
/// One operator-facing detail of a refused match, tied to the seat and deck it belongs to.
/// </summary>
/// <remarks>
/// <para>
/// <b>The seat is part of the diagnostic.</b> A detail that names a card names it because some deck
/// contains it. Handed to an operator who may read that deck it is a bug report; handed to anybody
/// else it is that deck's contents. Keeping the pair together is what lets the server decide, per
/// detail, whether its recipient is allowed to see it - a flat list of strings cannot be filtered
/// and every producer that shipped one had to leak all of it or none of it.
/// </para>
/// <para>
/// A diagnostic with a null deck is about the match rather than one deck - a seat naming a deck id
/// that another seat used for different cards, for instance. It still never goes to a client.
/// </para>
/// </remarks>
/// <param name="Seat">The seat the detail is about, when it is about one seat.</param>
/// <param name="DeckId">The deck the detail may reveal contents of, when it is about one deck.</param>
/// <param name="Detail">What the operator may read. Never fit for a client.</param>
public sealed record MatchAdmissionDiagnostic(PlayerId? Seat, string? DeckId, string Detail)
{
    /// <summary>A detail about one seat's deck.</summary>
    public static MatchAdmissionDiagnostic ForDeck(PlayerId seat, string deckId, string detail) =>
        new(seat, deckId, detail);

    /// <summary>A detail about the match as a whole; no deck may be read from it.</summary>
    public static MatchAdmissionDiagnostic ForMatch(string detail) => new(null, null, detail);
}

/// <summary>
/// A rules module's verdict on the pre-match admission check.
/// </summary>
/// <remarks>
/// <para>
/// <b>Two audiences, two messages.</b> <see cref="PublicReason"/> goes to the clients that asked for
/// the match, so it may not name a hidden card, a hidden deck or a random outcome.
/// <see cref="Diagnostics"/> goes to the operator, who has to be able to see which card stopped the
/// match or nothing can be fixed - each entry carrying the seat and deck it belongs to so the caller
/// can decide who may read it.
/// </para>
/// <para>
/// A verdict is a value, not an exception, so a module can refuse without knowing whether its caller
/// is a test, a room or a replay. The engine turns a refusal into
/// <see cref="MatchAdmissionException"/> at its own boundary.
/// </para>
/// </remarks>
public sealed record MatchAdmission(
    bool Admitted,
    string PublicReason,
    IReadOnlyList<MatchAdmissionDiagnostic> Diagnostics)
{
    /// <summary>The module certified everything it was asked about.</summary>
    public static MatchAdmission Accept { get; } =
        new(true, string.Empty, Array.Empty<MatchAdmissionDiagnostic>());

    /// <summary>A refusal with the reason a client may see and the details only an operator may.</summary>
    public static MatchAdmission Refuse(
        string publicReason, params MatchAdmissionDiagnostic[] diagnostics) =>
        new(false, publicReason, diagnostics);
}

/// <summary>
/// Thrown when a match is refused before it exists: no seed was drawn, no card was dealt, no event
/// was emitted and there is nothing to roll back.
/// </summary>
/// <remarks>
/// <para>
/// A supported ingress - a room start, a direct caller, a replay - gets a match or this. What it does
/// not get is a match that started with a card nobody implemented and discovered it in turn three,
/// because by then a payment has happened and there is no undo that would not be a different feature.
/// </para>
/// <para>
/// <see cref="PublicReason"/> is the only text fit for a client. <see cref="Diagnostics"/> names the
/// deck ids, seat numbers and card ids, and belongs to the owner/operator channel - per deck, because
/// owning one seat is not owning the others.
/// </para>
/// </remarks>
public sealed class MatchAdmissionException : Exception
{
    public MatchAdmissionException(
        string message,
        string publicReason,
        IReadOnlyList<MatchAdmissionDiagnostic> diagnostics)
        : base(message)
    {
        PublicReason = publicReason;
        Diagnostics = diagnostics ?? Array.Empty<MatchAdmissionDiagnostic>();
    }

    /// <summary>What a client may be told. Never names a hidden card, deck or random outcome.</summary>
    public string PublicReason { get; }

    /// <summary>What the operator may be told, per seat and deck, so a refusal can be diagnosed.</summary>
    public IReadOnlyList<MatchAdmissionDiagnostic> Diagnostics { get; }
}
