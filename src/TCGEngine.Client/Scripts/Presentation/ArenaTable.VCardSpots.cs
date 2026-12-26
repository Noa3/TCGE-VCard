// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    /// <summary>The VCard stage while it is the table's set piece; null on every other table.</summary>
    public VCardStage3D? VCardStage => _vcardVisible ? _vcardStage : null;
}
