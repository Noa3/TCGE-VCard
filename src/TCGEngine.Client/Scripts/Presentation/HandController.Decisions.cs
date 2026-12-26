// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class HandController
{
    /// <summary>Render current decision intent only on existing, disclosed hand surfaces.</summary>
    public void SetDecisionSelection(IReadOnlySet<CardInstanceId>? selected)
    {
        foreach (var (id, face) in _faces)
        {
            var mark = face.Revealed && face.Card?.Id == id && selected?.Contains(id) == true;
            if (face.Selected == mark) continue;
            face.Selected = mark;
            face.QueueRedraw();
        }
    }
}
