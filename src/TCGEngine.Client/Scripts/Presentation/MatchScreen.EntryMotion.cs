// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private int EntryMotionBudget => _world.Quality == 0 ? 4 : _world.Quality == 1 ? 8 : 12;

    private void UpdateEntryMotionPreferences()
    {
        var keep = _world.ReducedMotion ? 0 : EntryMotionBudget;
        foreach (var actor in _cards.Values.Where(actor => actor.EntryMotionActive))
        {
            if (keep > 0) keep--;
            else actor.CancelEntryMotion();
        }
    }

    private void ApplyEntryMotion(PublicPresentationDelta changes)
    {
        if (changes.IsBaseline || _world.ReducedMotion
            || !_presentation.PriorityTable && !_presentation.IsDuel)
        {
            foreach (var actor in _cards.Values) actor.CancelEntryMotion();
            return;
        }
        var budget = EntryMotionBudget - _cards.Values.Count(actor => actor.EntryMotionActive);
        foreach (var cue in changes.Cards)
        {
            if (budget <= 0) break;
            if (cue.Kind != BoardCueKind.Arrival || !_cards.TryGetValue(cue.Card, out var actor)
                || !actor.IsRevealed || actor.PresentedCard is null || actor.EntryMotionActive) continue;
            actor.BeginEntryMotion(_presentation);
            if (actor.EntryMotionActive) budget--;
        }
    }
}
