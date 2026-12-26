// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Games.VCard;

/// <summary>One line of a Power Level total, named by the rule that produces it.</summary>
/// <param name="Name">The term's name, matching rule 7.2.0.2's list.</param>
/// <param name="Rule">The paragraph that produces it.</param>
/// <param name="Value">What it contributes. Always 0 when <paramref name="Implemented"/> is false.</param>
/// <param name="Implemented">
/// Whether this module computes the term at all. False is not "zero" - it is "not answered", and the
/// difference is the whole point of carrying the flag.
/// </param>
public sealed record VCardPowerTerm(string Name, string Rule, int Value, bool Implemented);

/// <summary>
/// The Power Level of one side, itemised instead of summed.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a breakdown rather than an int.</b> Rule 7.2.0.2 totals seven terms. While evolution was the
/// only one, a number was enough. With more than one, a number cannot answer "why is this 10" - and the
/// documentation sentence "five of the seven terms contribute nothing" would be a claim nobody could
/// check. As a list, a test can assert the <em>composition</em>: evolution carries the printed level,
/// the Mascot element bonus carries its point, and the unreachable terms are explicitly marked as not
/// implemented rather than silently counted as zero.
/// </para>
/// <para>
/// <b>Which terms exist and why each is where it is.</b>
/// <see cref="Evolution"/> carries the printed level of the card in the Active Spot, so an evolved
/// VTuber contributes its higher level by construction. <see cref="MascotElementBonus"/> is a fixed rule
/// value (4.1.2.5: "+1 PL ... if they are the same element") that needs only two structured fields. The
/// other five are not implemented for stated reasons, not for lack of time: the Mascot Pairing needs a
/// "paired VTuber" field the catalogue does not carry, and counters, statuses, Allies and Worlds need
/// subsystems or readable card text this module has none of.
/// </para>
/// </remarks>
public sealed record VCardPowerLevel(IReadOnlyList<VCardPowerTerm> Terms)
{
    /// <summary>The total the rules compare (7.3.0.1).</summary>
    public int Total => Terms.Sum(term => term.Value);

    /// <summary>The value of one named term.</summary>
    public int ValueOf(string name) => Terms.First(term => term.Name == name).Value;

    /// <summary>Whether this module computes the named term at all.</summary>
    public bool IsImplemented(string name) => Terms.First(term => term.Name == name).Implemented;

    /// <summary>The names of the terms that are carried but not computed.</summary>
    public IReadOnlyList<string> UnimplementedTerms =>
        Terms.Where(term => !term.Implemented).Select(term => term.Name).ToList();
}
