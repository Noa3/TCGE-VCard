// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class LobbyScreen
{
    private bool CanUseLobbyButton(BaseButton button) =>
        IsInsideTree() && !IsQueuedForDeletion() && IsVisibleInTree()
        && IsInstanceValid(button) && button.IsInsideTree() && !button.IsQueuedForDeletion()
        && button.IsVisibleInTree() && !button.Disabled;
}
