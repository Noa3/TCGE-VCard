// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>[final] The events of <see cref="VCardEffectReader"/>'s Final5 heads.</summary>
public static partial class VCardWatchEvents
{
    /// <summary>[final] A player attached an Ally to a VTuber (8.2.3.3); the event's card is the Ally itself.</summary>
    public const string AllyAttached = "ally-attached";

    /// <summary>
    /// [final] A player's effect discarded one or more status effects from a VTuber or a board spot that player controls: one
    /// event per effect and per distinct VTuber or spot, raised when the effect has resolved; the event's card is the VTuber, or
    /// the VTuber standing on the spot (none on an empty spot).
    /// </summary>
    public const string StatusDiscarded = "status-discarded";
}

/// <summary>
/// [final] The rules side of the last open cards of round r1223: which player's effect is resolving, the attached Allies a player's
/// effects discarded this turn, the Ally named by an attach event (and Undertowing it), and the discarded status effects.
/// </summary>
public sealed partial class VCardRules
{
    /// <summary>[final] Turn history key: an attached Ally went to a discard pile through an effect or cost this player resolved.</summary>
    internal const string AlliesDiscardedFact5 = "allies-discarded";

    /// <summary>[final] The queue entry being advanced when it is a card's effect; null for a rules step or an end-of-phase cleanup.</summary>
    private VCardPendingEffect? _resolvingEntry5;

    /// <summary>[final] The player resolving the current effect: its controller, or the opponent for a mirrored step ("Your Opp. may ...").</summary>
    private PlayerId? _resolver5;

    /// <summary>
    /// [hook from <c>PumpQueue</c>] Advances one entry while it is known as the resolving effect; once it is finished, its discarded
    /// status effects raise their events (dc-236: once per effect and per distinct VTuber or spot, at the end of the entry).
    /// </summary>
    private bool AdvanceResolving5(MatchState state, VCardPendingEffect head, IEffectRuntime runtime)
    {
        var (outerEntry, outerResolver) = (_resolvingEntry5, _resolver5);
        var effect = head.Kind == "ability";
        _resolvingEntry5 = effect ? head : null;
        _resolver5 = effect ? new PlayerId(head.Controller) : null;
        bool finished;
        try
        {
            finished = Advance(state, head, runtime);
        }
        finally
        {
            (_resolvingEntry5, _resolver5) = (outerEntry, outerResolver);
        }

        if (finished && head.StatusDiscarded5.Count > 0)
        {
            var discarded = head.StatusDiscarded5.ToList();
            head.StatusDiscarded5.Clear();
            foreach (var key in discarded)
                RaiseStatusDiscarded5(state, key);
        }

        return finished;
    }

    /// <summary>[hook from <c>RunStep</c>] The player a step is resolved by (a mirrored step: the opponent); null outside an effect.</summary>
    private PlayerId? ResolveStepAs5(PlayerId you)
    {
        var outer = _resolver5;
        if (_resolver5 is not null)
            _resolver5 = you;
        return outer;
    }

    /// <summary>[hook from <c>RunStep</c>] The step is done: the effect's own resolver again.</summary>
    private void StepResolved5(PlayerId? outer)
    {
        if (_resolver5 is not null)
            _resolver5 = outer;
    }

    /// <summary>
    /// [hook from <c>Moved5</c>] An attached Ally went to a discard pile (with its VTuber too) through an effect or cost a player
    /// resolved: counted for that player (fp-090, the lead's reading). Rules steps and the After Combat steps do not count.
    /// </summary>
    private void AllyDiscarded5(MatchState state, CardInstance card, ZoneId from, ZoneId to)
    {
        if (_resolver5 is not { } resolver || from.Kind != ZoneKind.AttachedSupport || to.Kind != ZoneKind.Graveyard)
            return;
        var ally = new[] { card.DefinitionId, CopiedId(card) }.OfType<string>()
            .Any(id => _catalogue.Find(id) is { } printed && EffectTypes.SubtypeOf(printed) == VCardSupportSubtype.Ally);
        if (ally)
            BumpTurn(state, resolver, AlliesDiscardedFact5);
    }

    /// <summary>[hook from <c>RaiseWatch5</c>] "an Ally with Lock": the event's card prints the Lock Effect Type (4.1.3.5b).</summary>
    private bool WatchWithLock5(VCardWatch watch, CardInstance? card) => !watch.WithLock || (card is not null && HasLock(card));

    /// <summary>[hook from <c>PerformChoices5</c>] The instructions of this file; Stop for a kind no engine code knows.</summary>
    private StepOutcome PerformFinal5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        switch (step.Kind)
        {
            case VCardInstructionKind.UndertowSubject:
            {
                // 8.1 Undertow: the attached Ally the event named, still attached, Unlocked and with Lock, is forced into a Locked
                // state; its Lock effect does not run.
                if (state.Cards.TryGet(new CardInstanceId(entry.Subject)) is not { Zone.Kind: ZoneKind.AttachedSupport } ally
                    || ally.Controller == you || ally.IsTapped || ally.IsFaceDown || !HasLock(ally))
                    return StepOutcome.Stop;
                if (CancelledByBolster(state, runtime, ally, you, step.Text))
                    return StepOutcome.Done;
                ally.IsTapped = true;
                runtime.Log($"{name} Undertows {state.Player(ally.Controller).DisplayName}'s {state.Cards.GetDefinition(ally.Id).Name}: it is Locked without its Lock effect.");
                return StepOutcome.Done;
            }

            default:
                return StepOutcome.Stop;
        }
    }

    /// <summary>
    /// [hook from the places that remove a status effect] The resolving player discarded a status effect from a VTuber they control;
    /// kept on the resolving entry once per VTuber until it is finished.
    /// </summary>
    private void StatusDiscarded5(MatchState state, PlayerId actor, CardInstance vt)
    {
        if (vt.Controller == actor && IsVtSpot(vt.Zone))
            KeepStatusDiscarded5($"{actor.Value}:vt:{vt.Id.Value}");
    }

    /// <summary>[hook from the places that remove a status effect] ... from a board spot the resolving player controls.</summary>
    private void StatusDiscarded5(MatchState state, PlayerId actor, ZoneId spot)
    {
        if (spot.Owner == actor && IsVtSpot(spot))
            KeepStatusDiscarded5($"{actor.Value}:spot:{(spot.Kind == ZoneKind.ActiveSpot ? "active" : spot.Slot.ToString(System.Globalization.CultureInfo.InvariantCulture))}");
    }

    /// <summary>[hook] A removed option of a status question: <c>status:{card}:{token}</c> a VTuber's token, <c>spot:{owner}:{key}</c> a spot's.</summary>
    private void StatusOptionDiscarded5(MatchState state, PlayerId actor, string optionId)
    {
        var parts = optionId.Split(':');
        if (parts.Length < 3 || !int.TryParse(parts[1], out var number))
            return;
        if (parts[0] == "status" && state.Cards.TryGet(new CardInstanceId(number)) is { } vt)
            StatusDiscarded5(state, actor, vt);
        else if (parts[0] == "spot")
        {
            var owner = new PlayerId(number);
            if (parts[^1] == "active")
                StatusDiscarded5(state, actor, ActiveSpot(owner));
            else if (int.TryParse(parts[^1], out var slot))
                StatusDiscarded5(state, actor, BackstageSlot(owner, slot));
        }
    }

    private void KeepStatusDiscarded5(string key)
    {
        if (_resolvingEntry5 is { } entry && !entry.StatusDiscarded5.Contains(key))
            entry.StatusDiscarded5.Add(key);
    }

    /// <summary>One kept discard: the event, with the VTuber (still on the board) or the one on the spot as its card.</summary>
    private void RaiseStatusDiscarded5(MatchState state, string key)
    {
        var parts = key.Split(':');
        var actor = new PlayerId(int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture));
        CardInstance? vt;
        if (parts[1] == "vt")
        {
            vt = state.Cards.TryGet(new CardInstanceId(long.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture)));
            if (vt is not null && !IsVtSpot(vt.Zone))
                vt = null; // it left the board in the same effect
        }
        else
        {
            var spot = parts[2] == "active" ? ActiveSpot(actor) : BackstageSlot(actor, int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture));
            vt = state.Zone(spot).Order.Select(state.Cards.Get).FirstOrDefault(card => _catalogue.Find(card.DefinitionId)?.Kind == VCardCardKind.Vt);
        }

        RaiseWatch5(state, VCardWatchEvents.StatusDiscarded, actor, vt);
    }

    /// <summary>[hook from <c>SameVt5</c>] A kept discard follows its VTuber to its new top card (4.1.1.3e).</summary>
    private static void StatusDiscardedSameVt5(VCardEffectContext context, string before, string after)
    {
        foreach (var entry in context.Queue)
        {
            for (var index = 0; index < entry.StatusDiscarded5.Count; index++)
            {
                var kept = entry.StatusDiscarded5[index];
                if (kept.Contains(":vt:", StringComparison.Ordinal) && kept.EndsWith(before, StringComparison.Ordinal))
                    entry.StatusDiscarded5[index] = kept[..^before.Length] + after;
            }
        }
    }
}
