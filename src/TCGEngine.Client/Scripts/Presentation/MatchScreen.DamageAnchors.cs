// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private static bool HasDamageAnchorGeometry(CardActor3D actor) => IsInstanceValid(actor)
        && !actor.IsQueuedForDeletion() && actor.IsInsideTree() && actor.IsVisibleInTree();

    private bool CanRetainDamageAnchor(CardInstanceId id)
    {
        // A public departure may use its previous board position without retaining an actor.
        // An actor still owned by this board must not masquerade as that departure fallback.
        return !_cards.TryGetValue(id, out var actor) || HasDamageAnchorGeometry(actor)
            && actor.IsRevealed && actor.PresentedCard is not null;
    }
}
