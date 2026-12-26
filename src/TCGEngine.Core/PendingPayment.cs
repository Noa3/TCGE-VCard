// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json.Serialization;

namespace TCGEngine.Core;

/// <summary>
/// A payment a player has been asked for and has not yet answered (CR 117.12).
/// </summary>
/// <remarks>
/// <para>
/// The open question, in the state rather than on the card that asked it. A rollback rebuilds the
/// stack from the board, so a question that lived on a card object would vanish with the rewind -
/// leaving a player holding a prompt for a card that is no longer casting, and an answer that
/// applies to nothing.
/// </para>
/// <para>
/// <b>Serializable, and that is the whole point of the fields.</b> A replay records the state at
/// every action boundary, and a payment that a replay cannot restore produces a replay that stops
/// at a question. So: the number that was asked for, and who was asked. The condition object that
/// owns the consequence is rebuilt from the card when the replay is read, not serialized - it is
/// data derived from a definition, and a snapshot that carried it would carry a second copy of
/// every card's rule and could disagree with the first.
/// </para>
/// <para>
/// <b>Who was asked</b> is a fact about the game, not about the card. "Its controller" resolves to a
/// player at the moment the question is asked, and the player it resolved to is what a rollback
/// needs to put back - not the text, which would have to be resolved again and might resolve
/// differently now.
/// </para>
/// </remarks>
/// <param name="Player">The player who was asked to pay.</param>
/// <param name="Amount">How much was asked for, with {X} already resolved.</param>
/// <param name="Description">What the question was, for a log or a replay viewer.</param>
/// <param name="ResolutionId">
/// Which resolution is waiting for this answer.
/// </param>
/// <remarks>
/// <para>
/// The last field is what lets an answer finish the effect that asked. A payment with no
/// resolution to return to would be a question with a number and no consequence: the engine would
/// know that a player paid, and nothing would happen.
/// </para>
/// <para>
/// It is a resolution id and not a card id, because the same card asks twice - a payment trigger on
/// the first spell and again on the second - and both questions are open at different times with
/// different amounts. A card id cannot tell them apart; a resolution id is what the wait is
/// actually for.
/// </para>
/// </remarks>
public sealed record PendingPayment(
    [property: JsonPropertyName("player")] PlayerId Player,
    [property: JsonPropertyName("amount")] int Amount,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("resolutionId")] long ResolutionId);
