// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Core;

/// <summary>
/// The only thing an unreadable ability does, and it does that loudly.
/// </summary>
/// <remarks>
/// <para>
/// A snapshot is tied to one rules version and one card data version, and
/// <c>MatchSnapshotter.TryRestore</c> refuses one that does not match. So an ability that cannot be
/// read back is not a normal case - it is a snapshot from an engine that changed, a hand-edited
/// file, or a game module that does not implement <c>ParseCardAbility</c>.
/// </para>
/// <para>
/// All three produce the same thing: a stack entry that is on the stack and resolves into a log
/// line saying it could not be read. The alternative - an effect that does nothing without a word -
/// leaves a match that silently loses a spell, and the replay will show the card being cast and
/// nothing coming of it.
/// </para>
/// </remarks>
public sealed class UnreadableAbilityEffect : IEffect
{
    public string Id => "unreadable_ability";

    public string Describe() => "nothing - this ability could not be rebuilt from the snapshot";

    public void Resolve(EffectContext ctx) =>
        ctx.Log("An ability on the stack could not be rebuilt from the snapshot and did nothing.");
}
