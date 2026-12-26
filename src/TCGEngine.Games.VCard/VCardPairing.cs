// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Games.VCard;

/// <summary>
/// Mascot Pairing: which VTuber a Mascot is paired with, derived from structured catalogue data.
/// </summary>
/// <remarks>
/// <para>
/// <b>Rule 4.1.2.6a describes a picture, and the catalogue records a personality.</b> The rule pairs a
/// Mascot with "the VTuber, or any evolutions of that VTuber, shown in the top right of the Active
/// Mascot card" - an image, so no field says it directly. But the source gives a Mascot and the VTuber
/// it depicts the same <see cref="VCardCard.PersonalityId"/>, and 4.1.2.6b requires them to share a set.
/// Those two fields together are the derivation, and it was measured before being trusted rather than
/// assumed: 212 of 212 playable Mascots and 636 of 636 playable VTubers carry a personality, and of the
/// 195 groups that resolve to a single VTuber name the remainder are evolution lines whose stages print
/// different names for the same person - which 4.1.2.6a covers by saying "or any evolutions".
/// </para>
/// <para>
/// <b>Why this is a separate type instead of a private method.</b> Pairing decides two bonuses (the
/// element bonus of 4.1.2.5 and the paired bonus of 4.1.2.6c), and a wrong derivation would silently
/// change every contest. As its own function it can be tested on cards that are not on a board, so a
/// regression shows up as a pairing question rather than as a strange combat result.
/// </para>
/// </remarks>
public static class VCardPairing
{
    /// <summary>
    /// Whether <paramref name="mascot"/> is paired with <paramref name="vt"/> (4.1.2.6a, 4.1.2.6b).
    /// </summary>
    /// <remarks>
    /// Same set and same personality. An evolution of the depicted VTuber satisfies this as well, because
    /// every stage of a line carries the line's personality - which is exactly what 4.1.2.6a's "or any
    /// evolutions of that VTuber" asks for, without a second lookup walk.
    /// </remarks>
    public static bool IsPaired(VCardCard mascot, VCardCard vt)
    {
        ArgumentNullException.ThrowIfNull(mascot);
        ArgumentNullException.ThrowIfNull(vt);

        if (mascot.Kind != VCardCardKind.Mascot || vt.Kind != VCardCardKind.Vt)
            return false;

        if (mascot.PersonalityId is null || vt.PersonalityId is null)
            return false;

        return string.Equals(mascot.SetCode, vt.SetCode, StringComparison.Ordinal)
               && string.Equals(mascot.PersonalityId, vt.PersonalityId, StringComparison.Ordinal);
    }
}
