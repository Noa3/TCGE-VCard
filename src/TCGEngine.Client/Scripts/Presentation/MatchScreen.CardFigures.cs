// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

// Figures a game may stand on its disclosed cards, switched by the match menu's figure preference. A game that has
// them implements these hooks in its own folder; without one they do nothing.
public partial class MatchScreen
{
    private bool _spiritModelsEnabled;

    partial void CreateSpiritFigures();
    partial void ClearSpiritFigures();
    partial void ReleaseSpiritFigures();
    partial void RefreshSpiritFigures();

    private void OnSpiritModelsChanged(bool enabled)
    {
        if (!IsInsideTree() || IsQueuedForDeletion()) return;
        _spiritModelsEnabled = enabled;
        RefreshSpiritFigures();
    }
}
