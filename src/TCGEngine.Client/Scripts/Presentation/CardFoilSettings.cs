// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>Process-local visual preference snapshot; no disk reads or gameplay state per card.</summary>
internal static class CardFoilSettings
{
    internal static bool Enabled { get; private set; } = true;
    internal static bool ReducedMotion { get; private set; }
    internal static void Apply(bool enabled, bool reducedMotion)
    { Enabled = enabled; ReducedMotion = reducedMotion; }
}
