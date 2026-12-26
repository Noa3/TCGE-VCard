// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Bots;

/// <summary>Opt-in decision boundary that receives only an authorized player projection.</summary>
/// <remarks>This does not restrict the separate legacy full-state action interface.</remarks>
public interface IPlayerViewDecisionBot
{
    DecisionAnswer? DecideDecision(PlayerView view, DecisionId id);
}
