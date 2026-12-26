// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>The score ids that count life points, as the games of this build publish them.</summary>
internal static class LifeScores
{
    /// <summary>Whether a published score is a life total.</summary>
    public static bool IsLife(string? scoreId) => scoreId is "core.life"
        ;
}
