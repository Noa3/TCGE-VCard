// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private bool _showCustomBacks;

    // The match translation notification may arrive before the menu has been created.
    private void UpdateVisualQuickControls() => _menu?.RefreshOptionCaptions();
    private void UpdateVisualPreferenceSaveStatus() => _menu?.RefreshSaveStatus();
}
