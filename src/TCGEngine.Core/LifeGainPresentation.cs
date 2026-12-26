// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>Sanitized cumulative positive life gain, separate from net score changes and deterministic state.</summary>
public sealed record LifeGainTotal(long FirstSequence, long Sequence, PlayerId Player, long Amount);

/// <summary>
/// Cosmetic history scoped to one viewer. Epoch is a GUID in N format and changes on restore/reset.
/// Sequence advances only for gains disclosed to that viewer; removing a revoked total does not advance it.
/// Consumers must establish a silent baseline on first observation, reconnect or context change.
/// </summary>
public sealed record LifeGainFeedView(string Epoch, long Sequence, IReadOnlyList<LifeGainTotal> Totals);
