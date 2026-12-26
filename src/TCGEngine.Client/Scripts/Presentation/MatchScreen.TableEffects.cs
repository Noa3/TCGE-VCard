// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private TableEffects3D _tableEffects = null!;

    private void ApplyTableEffects(PlayerView? previous, PlayerView current, PublicPresentationDelta changes)
    {
        if (changes.IsBaseline || _world.ReducedMotion)
        {
            _tableEffects.Clear();
            return;
        }

        _tableEffects.Prune();
        var accent = _world.TableAccent;
        // The stack has no physical card origin. One central cue per batch, never a
        // path from a hand, an inferred caster or a selected target.
        if (changes.AddedStack.Count > 0)
            _tableEffects.Burst(new Vector3(0, .36f, 0), Vector3.Up, accent, 22);

        foreach (var link in changes.StartedCombat)
        {
            if (_tableEffects.Full) return;
            if (link.Kind != TableLinkKind.Attack || link.State != TableLinkState.Confirmed
                || link.From.Card is not { } attacker || !_cards.TryGetValue(attacker, out var actor)
                || CombatEndpoint(link.From) is not { } from || CombatEndpoint(link.To) is not { } to) continue;
            CardActor3D? defender = null;
            if (link.To.Card is { } target && !_cards.TryGetValue(target, out defender)) continue;
            var origin = _world.ToLocal(from);
            var heading = (_world.ToLocal(to) - origin) with { Y = 0 };
            _tableEffects.Burst(origin, heading.Normalized() + Vector3.Up * .45f, accent, 14,
                actor, defender);
        }

        foreach (var cue in changes.Cards)
        {
            if (_tableEffects.Full) return;
            if (cue.Kind != BoardCueKind.Arrival || !_cards.TryGetValue(cue.Card, out var actor)
                || CombatEndpoint(new(Card: cue.Card)) is null) continue;
            _tableEffects.Burst(_world.ToLocal(actor.LandingCenter), Vector3.Up, accent, 66, actor);
        }
    }
}