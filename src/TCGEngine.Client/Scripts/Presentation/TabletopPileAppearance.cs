// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>Bounded presentation of a public quantity, never a list of card identities.</summary>
public static class TabletopPileAppearance
{
    public const int MaximumLayers = 200;

    public static int Layers(int publicCount) => Math.Clamp(publicCount, 1, MaximumLayers);

    public static float Height(int publicCount)
    {
        var count = Math.Clamp(publicCount, 0, MaximumLayers);
        // Preserve ordinary deck framing; compress larger libraries rather than flattening at 60.
        // A hidden empty mesh still needs an invertible transform for rendering and projection.
        return .045f + Math.Min(count, 60) * .007f + Math.Max(count - 60, 0) * .002f;
    }
}
