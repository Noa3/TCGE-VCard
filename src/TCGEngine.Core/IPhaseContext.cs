// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// Opaque, game-defined sub-state for the current phase. The core holds it without knowing the
/// concrete type, so a game module can model whatever its phases need (combat steps; a
/// phase chain; nothing at all) without the core changing.
/// </summary>
public interface IPhaseContext
{
    /// <summary>Name of the sub-state, for logs and the client ("declare blockers").</summary>
    string Step { get; }

    /// <summary>True while the sub-state still needs player input before the phase can advance.</summary>
    bool IsAwaitingInput { get; }
}
