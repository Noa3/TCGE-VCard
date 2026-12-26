// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Which VCard moments the client may answer for the player: a phase that offers nothing but "continue".
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the client presses it at all.</b> VCard's Start of Turn, Draw and Turn End phases (6.2.0.1) offer the
/// player exactly one thing in this build - "Continue" - so a player pressed a button three times a turn to
/// say nothing, and a beginner read each press as a decision. The one real choice of a turn is when to end the
/// Main Phase; that stays the player's.
/// </para>
/// <para>
/// <b>Only the exact forced shape.</b> The player's own seat, no question pending, no result, exactly one offer
/// for that seat, that offer a pass the VCard rules caption "Continue", and not the Main Phase. The moment a
/// later version offers anything else in those phases - a triggered effect, a response - the shape no longer
/// matches and the button is the player's again. The command sent is the offer the server made, unchanged.
/// </para>
/// <para>
/// <b>Never a response window.</b> While the player holds priority in the other seat's turn (the Queue, 4.6.5;
/// <see cref="VCardResponseWindow"/>), "Pass" is a decision - to let the opponent's play resolve unanswered - and
/// is never sent for the player, whatever the offers look like.
/// </para>
/// </remarks>
public static class VCardPhaseAutomation
{
    /// <summary>The offer to send for the player, or null when the moment is theirs to decide.</summary>
    public static LegalAction? ForcedContinue(PlayerView view, string? gameId)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (!string.Equals(gameId, "vcard", StringComparison.Ordinal) || view.Outcome is not null
            || !view.Viewer.IsValid || view.PendingDecisions.Count != 0 || view.Phase == "Main"
            || view.PriorityPlayer != view.Viewer || VCardResponseWindow.Answering(view, view.Viewer, gameId))
            return null;
        var own = view.LegalActions.Where(offer => offer.Action.Player == view.Viewer).Take(2).ToArray();
        return own is [{ Action: PassPriorityAction, Label: "Continue" } only] ? only : null;
    }
}
