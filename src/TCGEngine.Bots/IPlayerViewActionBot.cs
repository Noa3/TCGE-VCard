// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Bots;

/// <summary>Opt-in ordinary action selection from one authorized player projection.</summary>
/// <remarks>
/// Return an exact action instance from this view's legal offers. Null retains the caller's
/// offered-pass policy; it never authorizes another full-state callback. Specialized combat
/// policies take precedence. The legacy ITcgBot API and trusted driver observers remain separate.
/// This contract restricts callback input, not arbitrary in-process code or legacy bot access.
/// </remarks>
public interface IPlayerViewActionBot
{
    GameAction? DecideAction(PlayerView view);
}
