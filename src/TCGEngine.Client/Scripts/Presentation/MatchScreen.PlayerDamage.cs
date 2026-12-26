// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private PlayerDamageVfx _playerDamage = null!;
    private void ApplyPlayerDamage(PlayerView view, bool baseline) => _playerDamage.Apply(view, baseline, _presentation);
}
