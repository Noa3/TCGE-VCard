// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// [cards3] The turn-long restrictions of 8.1 Havoc ("Havoc Effects may either have immediate Effects, or turn-long
/// Effects"): turn-history facts on the player they bind, read where the rules act. A Havoc line runs at the very
/// beginning of the opponent's turn (before the Draw Phase), after the turn history was reset, so "this turn" is that turn.
/// </summary>
public static class VCardRestrictions
{
    /// <summary>"Your Opp. cannot trigger Snaps this turn." (Clumsy Mimi)</summary>
    public const string NoSnaps = "no-snaps";

    /// <summary>"Your Opp. cannot draw more than 2 cards this turn." (Fluffer) - the fact holds the cap.</summary>
    public const string DrawCap = "draw-cap";

    /// <summary>"Your Opp. cannot attach Allies to their Active VT this turn." (Nihmune)</summary>
    public const string NoAlliesOnActive = "no-allies-active";

    /// <summary>"Your Opp. cannot attach Allies to any VT they control this turn." (Nihmune's Invoke)</summary>
    public const string NoAllies = "no-allies";

    /// <summary>"Your Opp's Passives do not trigger their effects this turn." (Goro)</summary>
    public const string NoPassives = "no-passives";

    /// <summary>"Your Opp. draws 1 extra card when evolving VT's this turn." (Dark Bradley) - the fact holds the extra cards.</summary>
    public const string EvolveExtraDraw = "evolve-extra-draw";
}

/// <summary>
/// [cards3] Round 4 families of engineer cards3 on the board: the Havoc restrictions (<see cref="VCardRestrictions"/>),
/// Corrupt (8.1) and the Shields' rules on their host (4.3.1.2).
/// </summary>
public sealed partial class VCardRules
{
    /// <summary>Turn history key: the cards a player drew this turn while a draw cap binds them.</summary>
    private const string DrawnFact = "drawn";

    /// <summary>Turn history keys of Corrupt: any, and by a Backstage VTuber ("If a Backstage VT you control Corrupted your Mascot this turn").</summary>
    internal const string CorruptedFact = "corrupted";
    internal const string CorruptedFromBackstageFact = "corrupted-backstage";

    /// <summary><see cref="VCardInstruction.Fact"/> of a Corrupt that names "this Mascot": the card itself must be the Active Mascot.</summary>
    internal const string ThisMascotFact = "this-mascot";

    /// <summary>Turn history key: the player applied a Status Effect (8.2.7) to a VTuber or a spot ("If you applied a status effect this turn").</summary>
    internal const string StatusAppliedFact = "status";

    // ------------------------------------------------------------------------------------------ delayed lines

    /// <summary>8.1 Fuel, Invoke[X], Greed: a gate that is a cost the player pays.</summary>
    private static bool IsCostGate(VCardGate gate) => gate.Kind is VCardGateKind.Fuel or VCardGateKind.Invoke or VCardGateKind.Greed;

    /// <summary>
    /// 8.1 Grow/Havoc/Aftershock: the line is scheduled, it does not resolve now. Kept on the player whose next turn fires it,
    /// as "the next turn of that player after this one" rather than a turn number: the combat winner starts the next round
    /// (7.4.3.1), so turns do not strictly alternate and a computed number could name a turn that belongs to nobody.
    /// </summary>
    private void ScheduleDelayed(MatchState state, VCardPendingEffect entry, VCardGate gate, PlayerId you)
    {
        if (gate.Kind == VCardGateKind.Later)
        {
            ScheduleLater5(state, entry, gate, you); // [v1] kept for an event of this turn or until after combat
            return;
        }

        var opponent = OpponentOf(state, you);
        var (owner, step) = gate.Kind switch
        {
            VCardGateKind.Grow => (you, PhaseStartOfTurn),
            VCardGateKind.Havoc => (opponent, PhaseStartOfTurn),
            _ => (you, PhaseTurnEnd),
        };
        state.Player(owner).Delayed.Add(new DelayedEffect(step, null, DelayedKind, entry.Line,
            $"{entry.Source}|{entry.CardId}|{entry.Ability}|{entry.Controller}|{state.TurnNumber}"));
    }

    // ------------------------------------------------------------------------------------------ Havoc restrictions

    /// <summary>Writes a turn-long restriction on the player it binds; the printed sentence is the log line.</summary>
    private StepOutcome Restrict(MatchState state, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var bound = step.Side == VCardSide.Opponent ? OpponentOf(state, you) : you;
        Queue(state); // the context that carries the turn history
        var turn = Effects(state)!.Turn;
        var key = $"{bound.Value}:{step.Fact}";
        switch (step.Fact)
        {
            case VCardRestrictions.DrawCap:
                // The lowest cap binds. Draws are counted from the moment a cap exists - a Havoc sets it before the Draw Phase.
                turn[key] = turn.TryGetValue(key, out var cap) ? Math.Min(cap, step.Amount) : step.Amount;
                break;
            case VCardRestrictions.EvolveExtraDraw:
                turn[key] = turn.GetValueOrDefault(key) + Math.Max(1, step.Amount);
                break;
            default:
                turn[key] = 1;
                break;
        }

        runtime.Log($"{name}: \"{step.Text}\".");
        return StepOutcome.Done;
    }

    private static bool Restricted(MatchState state, PlayerId player, string restriction) => TurnCount(state, player, restriction) > 0;

    /// <summary>
    /// Every draw of the rules and effects (6.2.1.2, 4.1.1.5b/6b, 6.2.2.2a, "draw N"): one card at a time, stopped by a draw
    /// cap ("cannot draw more than 2 cards this turn") once the player drew that many this turn.
    /// </summary>
    private void DrawCards(MatchState state, IEffectRuntime runtime, PlayerId player, int count)
    {
        var handBefore = state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Count;
        try
        {
            if (!Restricted(state, player, VCardRestrictions.DrawCap))
            {
                if (count > 0)
                    runtime.DrawCard(player, count);
                return;
            }

            var cap = TurnCount(state, player, VCardRestrictions.DrawCap);
            for (var drawn = 0; drawn < count; drawn++)
            {
                if (TurnCount(state, player, DrawnFact) >= cap)
                {
                    runtime.Log($"{state.Player(player).DisplayName} cannot draw more cards this turn.");
                    return;
                }

                runtime.DrawCard(player);
                BumpTurn(state, player, DrawnFact);
            }
        }
        finally
        {
            Drew5(state, player, handBefore); // [v1] "When you draw from your deck": once per draw instruction
        }
    }

    /// <summary>"Your Opp. cannot trigger Snaps this turn": a Snap card of that player is played, its Snap does not trigger.</summary>
    private bool SnapBarred(MatchState state, CardInstance card, PlayerId controller, VCardTrigger trigger, string programId) =>
        trigger == VCardTrigger.OnPlay && Restricted(state, controller, VCardRestrictions.NoSnaps)
        && _catalogue.Find(programId) is { Kind: VCardCardKind.Vt or VCardCardKind.Mascot } printed
        && EffectTypes.EffectTypeOf(printed) == VCardEffectType.Snap;

    /// <summary>
    /// "Your Opp's Passives do not trigger their effects this turn": the conditional-repeatable effects (4.4.1.1) of that
    /// player's cards with a Passive - a Passive VTuber or Mascot, a World (4.1.4.4), an Ally's "Passive:" section - do not
    /// trigger. Reading: the conditional-ongoing ones (+PL while ...) keep applying - they do not "trigger" (4.4.1.5).
    /// </summary>
    private bool PassivesSilenced(MatchState state, CardInstance card, VCardAbility ability) =>
        ability.Trigger is not (VCardTrigger.Static or VCardTrigger.OnPlay or VCardTrigger.OnLock or VCardTrigger.EndOfAfterCombat
            or VCardTrigger.OnDraw)
        && (Restricted(state, card.Controller, VCardRestrictions.NoPassives) || Silenced5(state, card)) // [v1] "that card's Passives"
        && HasEffectType(_catalogue.Require(ProgramIdOf(card)), VCardEffectType.Passive);

    /// <summary>
    /// Why an Ally may not be attached to this VTuber now, or null: a Shield's "Must be attached to a Fire VT" and the Havoc
    /// restrictions "cannot attach Allies to their Active VT / any VT they control this turn".
    /// </summary>
    private string? AllyAttachRefusal(MatchState state, VCardCard ally, CardInstance host, PlayerId player)
    {
        if (RequiredHostElement(ally) is { } element
            && !string.Equals(_catalogue.Require(host.DefinitionId).Element, element, StringComparison.OrdinalIgnoreCase))
            return $"{ally.Name} must be attached to a {element} VTuber.";
        if (Restricted(state, player, VCardRestrictions.NoAllies))
            return "An effect stops this player from attaching Allies this turn.";
        if (host.Zone.Kind == ZoneKind.ActiveSpot && Restricted(state, player, VCardRestrictions.NoAlliesOnActive))
            return "An effect stops this player from attaching Allies to their Active VTuber this turn.";
        return ClosedRefusal6(state, host); // [final6] "Additional Allies cannot be attached to this VT."
    }

    // ------------------------------------------------------------------------------------------ Shields

    /// <summary>The Element an Ally's "Must be attached to a ... VT" names, or null.</summary>
    private string? RequiredHostElement(VCardCard ally) =>
        ReadingOf(ally.Id).Program?.With(VCardTrigger.Static).SelectMany(ability => ability.Lines).SelectMany(line => line.Steps)
            .FirstOrDefault(step => step.Kind == VCardInstructionKind.AttachOnlyTo)?.Filter?.Element;

    /// <summary>
    /// 4.3.1.2 with the Shields: "Your Opp's Active VT does not get elemental advantage from this VT" - an Ally with that rule
    /// attached to this VTuber ("this VT" on an Ally is its host) takes the opponent's advantage over it away.
    /// </summary>
    private bool ShieldedFromAdvantage(MatchState state, CardInstance? vt) =>
        vt is not null && AlliesOn(state, vt).Any(ally => ReadingOf(ProgramIdOf(ally)).Program is { } program
                                                         && program.With(VCardTrigger.Static).SelectMany(ability => ability.Lines)
                                                             .SelectMany(line => line.Steps)
                                                             .Any(step => step.Kind == VCardInstructionKind.DenyElementalAdvantage));

    // ------------------------------------------------------------------------------------------ moving Allies

    /// <summary><see cref="VCardInstruction.Fact"/> of a move that names "this Ally" / attaches from the discard pile.</summary>
    internal const string ThisAllyFact = "this-ally";
    internal const string FromDiscardFact = "from-discard";
    internal const string BothPlayersFact = "both-players";

    /// <summary>
    /// 8.2.2.5-6: an Ally moves - it is detached and attached to another VTuber its controller controls (the resolving player
    /// chooses both, an opponent's Ally included: "Move an Opp's Ally to a different Opp's VT"); a VTuber that may not hold it
    /// (8.1 Submerge, a Shield's "Must be attached to a Fire VT") is no destination. "Attach one of your discarded Ally's to a
    /// Backstage VT you control" takes it from the discard pile instead. No Ally or no destination: nothing happens (1.1.0.3).
    /// </summary>
    private StepOutcome MoveAlly(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you,
        string name)
    {
        // "Both players may move an Ally they control ...": each player in turn (the resolving one first) chooses up to one of
        // their Allies and where it goes; one player's "no" (or no Ally) does not stop the other's move. Stages: 2 per player
        // (the Ally, then its VTuber) in EventStage.
        var both = step.Fact == BothPlayersFact;
        PlayerId[] movers = both ? [you, OpponentOf(state, you)] : [step.Side == VCardSide.Opponent ? OpponentOf(state, you) : you];
        var source = state.Cards.TryGet(new CardInstanceId(entry.Source));

        while (entry.EventStage / 2 < movers.Length)
        {
            var owner = movers[entry.EventStage / 2];
            var chooser = both ? owner : step.Chooser == VCardSide.Opponent ? OpponentOf(state, you) : you;

            List<CardInstance> Destinations(CardInstance ally) =>
                OwnVts(state, owner)
                    .Where(vt => vt.Id != ally.AttachedTo && !vt.IsFaceDown && vt.CounterTotal(VCardTokens.Submerge) == 0)
                    .Where(vt => step.Target?.Place != VCardPlace.Backstage || vt.Zone.Kind == ZoneKind.Backstage)
                    .Where(vt => Closer6(state, vt) is null) // [final6] "Additional Allies cannot be attached to this VT."
                    .Where(vt => RequiredHostElement(_catalogue.Require(ProgramIdOf(ally))) is not { } element
                                 || string.Equals(_catalogue.Require(vt.DefinitionId).Element, element, StringComparison.OrdinalIgnoreCase))
                    .ToList();

            if (entry.EventStage % 2 == 0)
            {
                List<CardInstance> allies = step.Fact switch
                {
                    ThisAllyFact => source is { Zone.Kind: ZoneKind.AttachedSupport } self && self.Controller == owner ? [self] : [],
                    FromDiscardFact => ZoneCards(state, ZoneId.Of(ZoneKind.Graveyard, owner)).Select(state.Cards.Get)
                        .Where(card => _catalogue.Find(state.Cards.GetDefinition(card.Id).Id) is { } printed
                                       && EffectTypes.SubtypeOf(printed) == VCardSupportSubtype.Ally).ToList(),
                    _ => OwnVts(state, owner).SelectMany(vt => AlliesOn(state, vt)).ToList(),
                };
                allies = allies.Where(ally => Destinations(ally).Count > 0).ToList();
                var outcome = ChooseCards(state, entry, runtime, chooser, allies, 1, both, name, step.Text, chosen =>
                {
                    entry.MovingAlly = chosen[0].Id.Value;
                    entry.EventStage++;
                });
                if (outcome == StepOutcome.Waiting)
                    return outcome;
                if (entry.EventStage % 2 == 0)
                {
                    // Nothing to move (or "no" to "may"): the move did not happen (1.1.0.3) - the next player's still may.
                    if (!both)
                        return StepOutcome.Stop;
                    entry.EventStage += 2;
                    continue;
                }
            }

            if (state.Cards.TryGet(new CardInstanceId(entry.MovingAlly)) is not { } moving || Destinations(moving) is not { Count: > 0 } destinations)
            {
                if (!both)
                    return StepOutcome.Stop;
                entry.EventStage++;
                continue;
            }

            CardInstance? host = null;
            if (entry.DecisionId != 0)
            {
                var answer = TakeAnswer(entry);
                host = destinations.FirstOrDefault(vt => answer.Contains($"card:{vt.Id.Value}"));
                if (host is null && !both)
                    return StepOutcome.Stop;
            }
            else if (destinations.Count == 1)
            {
                host = destinations[0];
            }
            else
            {
                var options = destinations.Select(vt => new DecisionOption($"card:{vt.Id.Value}", CardLabel(state, vt), vt.Id)).ToList();
                return Ask(state, entry, runtime, chooser, DecisionKind.ChooseTarget,
                    $"{name}: choose the VTuber {state.Cards.GetDefinition(moving.Id).Name} moves to.", options, 1, 1);
            }

            if (host is not null)
            {
                runtime.MoveCard(moving.Id, EnsureZone(state, AttachmentsOf(host.Zone)));
                moving.AttachedTo = host.Id;
                entry.Subject = host.Id.Value;
                runtime.Log($"{state.Cards.GetDefinition(moving.Id).Name} moves to {state.Cards.GetDefinition(host.Id).Name}.");
                Attached5(state, runtime, chooser, host, moving); // [v1] 8.2.3.3: moving an attached Ally is attaching it
            }

            entry.EventStage++;
        }

        return StepOutcome.Done;
    }

    // ------------------------------------------------------------------------------------------ Corrupt

    /// <summary>The VTuber on the board of this player that holds their Corrupt token, or null.</summary>
    private CardInstance? CorruptedVt(MatchState state, PlayerId player) =>
        VtuberZones(player).SelectMany(zone => state.Zone(zone).Order).Select(state.Cards.Get)
            .FirstOrDefault(vt => vt.CounterTotal(VCardTokens.Corrupt) > 0);

    /// <summary>
    /// 4.1.2.6 with 8.1 Corrupt: the player's Active Mascot is Paired with this VTuber - with the Corrupted one while there is one
    /// ("that Player's Active Mascot is Paired with that VTuber"), otherwise by its printed pairing.
    /// </summary>
    private bool PairedWith(MatchState state, PlayerId player, CardInstance vt)
    {
        if (ActiveMascot(state, player) is not { } mascot)
            return false;
        if (CorruptedVt(state, player) is { } corrupted)
            return corrupted.Id == vt.Id;
        return VCardPairing.IsPaired(mascot, _catalogue.Require(vt.DefinitionId));
    }

    /// <summary>
    /// "This VT / A VT you control / a Backstage VT you control Corrupts your Mascot" (8.1 Corrupt): the VTuber gets the
    /// player's one Corrupt token (another one of theirs loses it); a VTuber already Corrupted or Paired gets +1 PL. Without an
    /// Active Mascot there is nothing to Corrupt; "this Mascot" must be the Active Mascot. "That VT" afterwards is the VTuber.
    /// </summary>
    private StepOutcome CorruptMascot(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        if (ActiveMascot(state, you) is null)
            return StepOutcome.Stop;
        var source = state.Cards.TryGet(new CardInstanceId(entry.Source));
        if (step.Fact == ThisMascotFact && source?.Zone != MascotSpot(you))
            return StepOutcome.Stop;

        var target = step.Target!;
        List<CardInstance> candidates = target.Place == VCardPlace.This
            ? ThisVt(state, source) is { } self && self.Controller == you ? [self] : []
            : OwnVts(state, you).Where(vt => target.Place != VCardPlace.Backstage || vt.Zone.Kind == ZoneKind.Backstage).ToList();

        return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, chosen =>
        {
            var vt = chosen[0];
            var already = vt.CounterTotal(VCardTokens.Corrupt) > 0 || PairedWith(state, you, vt);
            foreach (var other in OwnVts(state, you).Where(other => other.Id != vt.Id))
                other.Counters.RemoveAll(counter => counter.Type == VCardTokens.Corrupt);
            if (already)
                AddPowerLevel(vt, 1);
            if (vt.CounterTotal(VCardTokens.Corrupt) == 0)
                AddToken(vt, VCardTokens.Corrupt, 1);

            entry.Subject = vt.Id.Value;
            BumpTurn(state, you, CorruptedFact);
            if (vt.Zone.Kind == ZoneKind.Backstage)
                BumpTurn(state, you, CorruptedFromBackstageFact);
            runtime.Log($"{state.Cards.GetDefinition(vt.Id).Name} Corrupts {state.Player(you).DisplayName}'s Mascot.");
        });
    }
}
