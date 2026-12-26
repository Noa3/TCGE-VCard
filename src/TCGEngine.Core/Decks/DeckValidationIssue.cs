// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>Local builder diagnostics, not a protocol or server-legality decision.</summary>
/// <remarks>
/// Appended, never renumbered. 10-13 come from a game's published format lists:
/// <see cref="FormatNotLegal"/>, <see cref="FormatBanned"/> and <see cref="FormatRestricted"/> carry
/// <c>FormatName</c> and <c>CardName</c> (restricted also <c>Limit</c> and <c>Count</c>);
/// <see cref="FormatLeader"/> carries <c>FormatName</c>, the designated leader's name in <c>CardName</c>
/// (empty when none) and the types the format accepts for it in <c>CardType</c>.
/// </remarks>
public enum DeckValidationCode { Source, MinimumSize, MaximumSize, BannedType, CopyLimit, UniqueName,
    LeaderRequired = 6, LeaderIdentity = 7, LeaderMetadata = 8, LeaderUnavailable = 9,
    FormatNotLegal = 10, FormatBanned = 11, FormatRestricted = 12, FormatLeader = 13,
    // FormatName, the designated Signature Spell's name in CardName (empty when none) and the kinds it may be in
    // CardType.
    SignatureSpell = 14,
    // The cards set aside at setup, and the cards kept beside the deck: Limit and Count.
    DealtAsideSize = 90, SideSize = 91
}

/// <summary>Retains the legacy diagnostic verbatim while exposing only supplied values for UI translation.</summary>
public sealed record DeckValidationIssue(DeckValidationCode Code, string Message,
    string FormatName = "", string CardName = "", int Limit = 0, long Count = 0, string CardType = "");
