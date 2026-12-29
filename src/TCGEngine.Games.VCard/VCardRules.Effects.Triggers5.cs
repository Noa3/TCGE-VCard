// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json.Serialization;
using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>[v1] The standing effects of engineer V1 (round r1223): turn-history facts on the player they bind, like <see cref="VCardRestrictions"/>.</summary>
public static class VCardStanding
{
    /// <summary>"can only play one Support": the fact holds the lowest limit (6.2.2.2b's two otherwise).</summary>
    public const string SupportCap = "support-cap";

    /// <summary>"cannot swap the positions of their VT's": a swap the player would make does not happen.</summary>
    public const string NoSwaps = "no-swaps";

    /// <summary>"may not play a Mascot".</summary>
    public const string NoMascots = "no-mascots";

    /// <summary>"This Mascot may only be Locked once each turn": Locks of that card this turn, an Unlock between them too.</summary>
    public const string LockOnce = "lock-once";

    /// <summary>A World's rule: "Reinforcements do not count towards the Support Limit during a player's turn".</summary>
    public const string ReinforcementsUncounted = "reinforcements-uncounted";

    /// <summary>A card's rule while it is on the board: "VT's that are Submerged cannot have Buffs applied to them".</summary>
    public const string NoBuffsSubmerged = "no-buffs-submerged";

    /// <summary>"Store 1 Coin for after combat": the After Combat discard keeps one Coin of this card's controller.</summary>
    public const string StoreCoin = "store-coin";

    /// <summary>A pending state on a player that lasts until it is used or ends ("their next Crit", "The next time ...").</summary>
    public const string Pending = "pending";

    /// <summary>"Your Opp. cannot play a World next turn".</summary>
    public const string NoWorlds = "no-worlds";

    /// <summary>"may not play Supports of the same subtype": a second Support of a subtype played this turn is refused.</summary>
    public const string NoSameSubtype = "no-same-subtype";

    /// <summary>A rule on the card itself: "This Mascot may not be Locked the turn it is played."</summary>
    public const string NotLockedTurnPlayed = "not-locked-turn-played";

    /// <summary>A World's rule: "Players may only Lock 1 card on their turn" (the amount is the limit).</summary>
    public const string LockCap = "lock-cap";

    /// <summary>A World's rule: "Players may only evolve 1 VT on their turn".</summary>
    public const string EvolveCap = "evolve-cap";

    /// <summary><see cref="VCardInstruction.Token"/> of a standing effect: when it binds.</summary>
    public const string NextTurn = "next-turn";
    public const string ThisTurn = "this-turn";
    public const string Rule = "rule";
}

/// <summary>[v1] The events the rules raise.</summary>
public static partial class VCardWatchEvents
{
    /// <summary>Every event the rules raise; a <see cref="VCardWatch"/> head read for another event would never trigger.</summary>
    public static IReadOnlySet<string> Raised => VCardRules.RaisedWatchEvents5;
}

/// <summary>[v1] The turn ledger beyond this and the previous turn: each player's last finished turn and the previous combat.</summary>
public sealed partial class VCardEffectContext
{
    /// <summary>
    /// The history of each player's most recent finished turn, by seat ("on your Opp's last turn"): kept when that turn ends, so
    /// it is right when the combat winner takes two turns in a row (7.4.3.1) and during the After Combat Phase.
    /// </summary>
    public Dictionary<string, Dictionary<string, int>> TurnOf { get; set; } = new(StringComparer.Ordinal);

    /// <summary>The seat whose turn finished last ("last turn"), or -1.</summary>
    public int LastFinisher { get; set; } = -1;

    /// <summary>The previous combat's winner seat; -1 a complete tie (7.3.1.8a), -2 no combat yet.</summary>
    public int PreviousCombat { get; set; } = -2;

    /// <summary>The ledger holds something a later turn reads: the context must stay.</summary>
    /// <summary>Lines kept for later (<see cref="VCardGateKind.Later"/>): each runs when its event happens, until it ends.</summary>
    public List<VCardLater5> Later { get; set; } = [];

    /// <summary>Board spots a player may not play a VTuber onto ("You cannot play a VT in that spot this turn").</summary>
    public List<VCardSpotBar5> SpotBars { get; set; } = [];

    /// <summary>Players whose next Crit fails ("cause your Opp. to fail their next Crit").</summary>
    public List<int> FailNextCrit { get; set; } = [];

    /// <summary>Players whose next card discarded from their deck by the opponent is drawn instead ("The next time ...").</summary>
    public List<int> DrawInstead { get; set; } = [];

    /// <summary>
    /// Each board VTuber's Power Level without its top card's printed level, as last compared (card id to value): "gained/lost PL
    /// this turn" (VCardRules PlCompared5).
    /// </summary>
    public Dictionary<long, int> PlSeen { get; set; } = [];

    /// <summary>Players who reveal every card they draw until after combat.</summary>
    public List<int> RevealDraws { get; set; } = [];

    /// <summary>Cards whose Passives do not trigger ("until the end of your Opp's next turn").</summary>
    public List<VCardSilence5> Silenced { get; set; } = [];

    [JsonIgnore]
    public bool HoldsLedger5 => TurnOf.Count > 0 || PreviousCombat != -2 || Later.Count > 0 || SpotBars.Count > 0 || Silenced.Count > 0
        || FailNextCrit.Count > 0 || DrawInstead.Count > 0 || RevealDraws.Count > 0 || PlSeen.Count > 0
        || NoPlayUntilCombat.Count > 0 || NoSwapUntilCombat.Count > 0 || NoEvolve5.Count > 0 || SubmergeWatch5.Count > 0 || AllyReturn5.Count > 0 || StoreCoins5.Count > 0 // [choices5]
        || BoostOnly6.Count > 0 // [final6]
        || Pairing8.Count > 0 || FoodMarks8.Count > 0; // [final8]
}

/// <summary>[v1] A bar on a board spot: the player it binds, the spot (<c>owner:kind:slot</c>), when it ends, the turn it began.</summary>
public sealed class VCardSpotBar5
{
    public int Player { get; set; }
    public string Spot { get; set; } = "";
    public string Until { get; set; } = VCardStanding.ThisTurn;
    public int Turn { get; set; }
}

/// <summary>[v1] A card whose Passives do not trigger until the end of the next turn of <see cref="Bound"/>, begun on <see cref="Turn"/>.</summary>
public sealed class VCardSilence5
{
    public long Card { get; set; }
    public int Bound { get; set; }
    public int Turn { get; set; }
}

/// <summary>[v1] A kept line: its card, ability and line, its controller, the event it waits for and when it ends.</summary>
public sealed class VCardLater5
{
    public long Source { get; set; }
    public string CardId { get; set; } = "";
    public int Ability { get; set; }
    public int Line { get; set; }
    public int Controller { get; set; }
    public string Event { get; set; } = "";
    public string Who { get; set; } = nameof(VCardSide.Any);
    public string Until { get; set; } = "once";
    public int Turn { get; set; }

    /// <summary>The one card the line waits for ("If you play that PL9 VT this turn": the searched card); 0 for any.</summary>
    public long Card { get; set; }

    /// <summary>The remembered spot (<c>SpotKey5</c>) a VT must be played onto, or "".</summary>
    public string Spot { get; set; } = "";

    /// <summary>The VTuber the line names when it runs ("Revive it at the end of that turn"); 0: the event's card.</summary>
    public long Subject { get; set; }
}

public sealed partial class VCardRules
{
    /// <summary>Turn history keys of the ledger (see <see cref="VCardEffectContext.Turn"/>).</summary>
    internal const string CardPlayedPrefix5 = "card-played:";
    internal const string SnapFact5 = "snap";
    internal const string UnlockedFact5 = "unlocked";
    internal const string WorldReplacedFact5 = "world-replaced-other";
    internal const string EvolvedBackstagePrefix5 = "evolved-back:";
    internal const string WorldDiscardedFact5 = "world-discarded";
    internal const string MilledOpponentFact5 = "milled-opp";
    internal const string AttachedToPrefix5 = "attached-to:";
    internal const string AttachedToThisFact5 = "attached-to-this";
    internal const string PairedWithThisFact5 = "paired-with-this";
    internal const string ThatNoPlay5 = "that-no-play";
    internal const string VtOnlyFact5 = "vt-only";
    internal const string EndOfHavocTurn5 = "end-of-havoc-turn";
    internal const string HavocTurn5 = "havoc-turn";
    internal const string SpotPlay5 = "spot";
    internal const string DrawAgainFact5 = "draw-again";

    /// <summary>The Draw instruction running is a "draw again" (it raises no draw event); set only around that step.</summary>
    private bool _quietDraw5;

    /// <summary>[hook from the hand and deck discards of an effect] "when you discard a Support from your Opp's hand or deck".</summary>
    private void DiscardedFromOpp5(MatchState state, PlayerId you, CardInstanceId card)
    {
        if (state.Cards.TryGet(card) is { Zone.Kind: ZoneKind.Graveyard } discarded && discarded.Owner != you)
            RaiseWatch5(state, VCardWatchEvents.DiscardFromOpp, you, discarded);
    }

    /// <summary>[hook from DrawCards] One draw instruction finished: an event when it drew at least one card.</summary>
    private void Drew5(MatchState state, PlayerId player, int handBefore)
    {
        if (!_quietDraw5 && state.Phase != PhaseSetup && state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Count > handBefore)
            RaiseWatch5(state, VCardWatchEvents.YouDraw, player, null);
    }
    internal const string SpotThenTurnEnd5 = "spot-turn-end";
    internal const string UniqueBuffFact5 = "unique-buff";
    internal const string EruptsFact5 = "erupts";
    internal const string TargetedAdjacentFact5 = "targeted-adjacent";
    internal const string LeftMostFact5 = "left-most";
    internal const string SubjectGainedFact5 = "subject-gained-pl";
    internal const string EmptyBackstageFact5 = "empty-backstage";
    internal const string OppLostCountFact5 = "opp-vts-lost-pl";
    private const string GainedPrefix5 = "gained-pl:";
    private const string LostPrefix5 = "lost-pl:";
    internal const string ChainVtFact5 = "chain-vt";
    private const string ChainVtPrefix5 = "chain-vt:";
    internal const string DiscardOnlyFact5 = "discard-only";
    internal const string ReshuffledFact5 = "reshuffled";
    internal const string RightMostFact5 = "right-most";
    internal const string MatchesThatMascotFact5 = "matches-that-mascot";
    internal const string NotTargetedFact5 = "not-targeted";
    private const string TargetedPrefix5 = "targeted:";
    internal const string UniqueStatusFact5 = "unique-status";
    private const string AppliedPrefix5 = "applied:";
    internal const string MovedThisTurnFact5 = "moved-this-turn";
    private const string MovedPrefix5 = "moved:";
    internal const string NoAdjacentFact5 = "no-adjacent";
    internal const string PlayedNamePrefix5 = "played-name:";
    internal const string MascotReplacedPrefix5 = "mascot-replaced:";
    internal const string NewMascotElementFact5 = "new-mascot-element";
    internal const string FailNextCritFact5 = "fail-next-crit";
    internal const string DrawInsteadFact5 = "draw-instead";
    internal const string RevealDrawsFact5 = "reveal-draws";
    private const string FuelVtPrefix5 = "fuel-vt:";
    internal const string ThatNoLock5 = "that-no-lock";
    internal const string ThatSpotNoVt5 = "that-spot-no-vt";
    internal const string UntilWorldOrCombat5 = "until-world-or-combat";
    private const string NoPlayPrefix5 = "no-play:";
    internal const string SubjectAlreadyDecayedFact5 = "subject-already-decayed";
    internal const string FirstVtLockedFact5 = "first-vt-locked";
    private const string LockedCardPrefix5 = "locked-card:";
    private const string AlreadyDecayedPrefix5 = "already-decayed:";
    private const string ReinforcementsCountedKey5 = "reinforcements-counted";

    /// <summary>The <see cref="DelayedEffect.Kind"/> of a standing effect that binds a player from their next turn on.</summary>
    private const string StandingKind5 = "vcard:standing";

    // ------------------------------------------------------------------------------------------ the ledger

    /// <summary>
    /// A card played (8.2.3.1: moved from a hand onto the board; an evolution is played too): "if this VT was not played this turn"
    /// reads its id, and a Snap card played from hand triggered a Snap (4.4.3.1) unless a Havoc barred it or it was cancelled.
    /// </summary>
    private void RecordPlay5(MatchState state, CardInstance card, VCardCard printed, PlayerId player, bool evolved, bool cancelled)
    {
        BumpTurn(state, player, CardPlayedPrefix5 + card.Id.Value);
        BumpTurn(state, player, PlayedNamePrefix5 + printed.Name.Replace('’', '\'')); // "If you played <name> this turn"
        if (!evolved && !cancelled && printed.Kind is VCardCardKind.Vt or VCardCardKind.Mascot
            && EffectTypes.EffectTypeOf(printed) == VCardEffectType.Snap && !SnapBarred(state, card, player, VCardTrigger.OnPlay, printed.Id))
            BumpTurn(state, player, SnapFact5);
    }

    /// <summary>"If you replaced the Active World with one of a different element this turn": a World played over another one.</summary>
    private void RecordWorldReplaced5(MatchState state, VCardCard played)
    {
        if (ActiveWorld(state).Select(world => _catalogue.Require(world.DefinitionId)).FirstOrDefault() is not { } previous)
            return;
        // The lead's reading (r1223), not an official ruling: the World replaced is discarded by the player who played the new one.
        BumpTurn(state, state.ActivePlayer, WorldDiscardedFact5);
        var element = played.Element ?? VCardDeckValidator.NeutralElement;
        if (!WorldElementIs(previous, element))
            BumpTurn(state, state.ActivePlayer, WorldReplacedFact5);
    }

    /// <summary>The finished turn's history is that player's last turn from now on ("on your Opp's last turn", "last turn").</summary>
    private static void EndTurn5(MatchState state)
    {
        if (Effects(state) is not { } context)
            return;
        context.Later.RemoveAll(later => later.Until is "once" or "turn" && later.Turn <= state.TurnNumber); // "turn": a Havoc window
        context.SpotBars.RemoveAll(bar => bar.Until == VCardStanding.ThisTurn && bar.Turn <= state.TurnNumber);
        // "until the end of your Opp's next turn": a turn of theirs that began after the silence.
        context.Silenced.RemoveAll(silence => silence.Bound == state.ActivePlayer.Value && state.TurnNumber > silence.Turn);
        var finisher = state.ActivePlayer.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (context.Turn.Count == 0)
            context.TurnOf.Remove(finisher);
        else
            context.TurnOf[finisher] = new Dictionary<string, int>(context.Turn, StringComparer.Ordinal);
        context.LastFinisher = state.ActivePlayer.Value;
    }

    /// <summary>"If you lost the previous combat": the combat just resolved (7.3), its winner or a complete tie.</summary>
    private static void RecordCombat5(MatchState state, PlayerId? winner)
    {
        Queue(state);
        Effects(state)!.PreviousCombat = winner?.Value ?? -1;
        Effects(state)!.Later.RemoveAll(later => later.Until == "combat"); // "until after combat"
        EndSpotBars5(state, null);
        Effects(state)!.RevealDraws.Clear(); // "until after combat"
        Effects(state)!.NoPlayUntilCombat.Clear(); // [choices5] "cannot be played until after combat"
        Effects(state)!.NoSwapUntilCombat.Clear(); // [choices5] "cannot swap your VT's again until after combat"
        Effects(state)!.NoEvolve5.Clear(); // [choices5] the evolve bar that lasts until after combat
    }

    /// <summary>A line with a <see cref="VCardGateKind.Later"/> gate whose costs and early condition held: kept, it runs later.</summary>
    private void ScheduleLater5(MatchState state, VCardPendingEffect entry, VCardGate gate, PlayerId you)
    {
        var watch = gate.Later!;
        if (watch.ThatCard && entry.Found == 0)
            return; // the search found nothing: there is no "that VT" to play
        if (watch.Until is SpotPlay5 or SpotThenTurnEnd5 && string.IsNullOrEmpty(entry.ThatSpot5))
            return; // no spot was named
        Queue(state);
        Effects(state)!.Later.Add(new VCardLater5
        {
            Source = entry.Source, CardId = entry.CardId, Ability = entry.Ability, Line = entry.Line, Controller = you.Value,
            Event = watch.Event, Who = watch.Who.ToString(),
            Until = watch.Until is null or EndOfHavocTurn5 ? "once" : watch.Until == HavocTurn5 ? "turn" : watch.Until,
            Turn = state.TurnNumber, Card = watch.ThatCard ? entry.Found : 0,
            Spot = watch.Until is SpotPlay5 or SpotThenTurnEnd5 ? entry.ThatSpot5 ?? "" : "",
        });
    }

    private const string SpotBarRefusal5 = "An effect stops this player from playing a VT onto that spot.";

    /// <summary>
    /// "that VT" of an adjacency: the instruction's subject while it is a VTuber on the board, else the VTuber the trigger named
    /// ("you may discard 1 card from the top of your deck. If you do, +1 PL to an adjacent VT to the VT that evolved").
    /// </summary>
    private static long EventVt5(MatchState state, VCardPendingEffect entry) =>
        state.Cards.TryGet(new CardInstanceId(entry.Subject)) is { } subject && IsVtSpot(subject.Zone) ? entry.Subject : entry.EventSubject5;

    private static string SpotKey5(ZoneId spot) => $"{spot.Owner?.Value}:{spot.Kind}:{spot.Slot}";

    /// <summary>The card a DiscardVt instruction discards, and its spot, for "that VT" and "that spot" in the line.</summary>
    private static void That5(VCardPendingEffect entry, CardInstance vt)
    {
        entry.ThatCard5 = vt.Id.Value;
        entry.ThatSpot5 = SpotKey5(vt.Zone);
    }

    /// <summary>"That Mascot cannot be played this turn", "That VT cannot be Locked this turn", the spot bars. Nothing named: nothing.</summary>
    private StepOutcome ThatBar5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var card = entry.ThatCard5 > 0 ? state.Cards.TryGet(new CardInstanceId(entry.ThatCard5)) : null;
        switch (step.Fact)
        {
            case ThatNoPlay5 when card is not null:
                BumpTurn(state, card.Owner, NoPlayPrefix5 + card.Id.Value);
                break;
            case ThatNoLock5 when card is not null:
                BumpTurn(state, card.Controller, LockBarredPrefix + card.Id.Value); // the bar Green Gang's "cannot be Locked this turn" uses
                break;
            case ThatSpotNoVt5 when entry.ThatSpot5 is { } spot:
                Queue(state);
                Effects(state)!.SpotBars.Add(new VCardSpotBar5
                {
                    Player = (step.Side == VCardSide.Opponent ? OpponentOf(state, you) : you).Value, Spot = spot,
                    Until = step.Token ?? VCardStanding.ThisTurn, Turn = state.TurnNumber,
                });
                break;
            default:
                return StepOutcome.Done;
        }

        runtime.Log($"{name}: \"{step.Text}\".");
        return StepOutcome.Done;
    }

    /// <summary>"Target an empty spot on your Opp's Backstage": asked when there are two or more; none: nothing is targeted.</summary>
    private StepOutcome TargetSpot5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        if (step.Side == VCardSide.You)
            return TargetOwnSpot5(state, entry, step, runtime, you, name);
        var owner = OpponentOf(state, you);
        var spots = Enumerable.Range(0, BackstageSlots).Select(slot => BackstageSlot(owner, slot)).Where(spot => state.Zone(spot).Count == 0).ToList();
        ZoneId? chosen = null;
        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            chosen = spots.Cast<ZoneId?>().FirstOrDefault(spot => answer.Contains($"spot:backstage:{spot!.Value.Slot}"));
        }
        else if (spots.Count == 1)
        {
            chosen = spots[0];
        }
        else if (spots.Count > 1)
        {
            var options = spots.Select(spot => new DecisionOption($"spot:backstage:{spot.Slot}", $"Opponent's Backstage Spot {spot.Slot + 1} (empty)")).ToList();
            return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose a board spot for \"{step.Text}\".", options, 1, 1);
        }

        if (chosen is not { } target)
            return StepOutcome.Stop;
        entry.ThatSpot5 = SpotKey5(target);
        runtime.Log($"{name} targets {state.Player(owner).DisplayName}'s Backstage Spot {target.Slot + 1}."); // both players read the log
        return StepOutcome.Done;
    }

    /// <summary>
    /// "Target an empty spot on your board" (the lead's reading: any empty VT spot of yours, the Active Spot included): it becomes
    /// "that board spot" of the line; none empty: nothing is targeted.
    /// </summary>
    private StepOutcome TargetOwnSpot5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var spots = VtuberZones(you).Where(spot => state.Zone(spot).Count == 0).ToList();
        ZoneId? chosen = null;
        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            chosen = spots.Cast<ZoneId?>().FirstOrDefault(spot => answer.Contains(OwnSpotOptionId(spot!.Value)));
        }
        else if (spots.Count == 1)
        {
            chosen = spots[0];
        }
        else if (spots.Count > 1)
        {
            var options = spots.Select(spot => new DecisionOption(OwnSpotOptionId(spot), OwnSpotLabel(state, spot))).ToList();
            return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose a board spot for \"{step.Text}\".", options, 1, 1);
        }

        if (chosen is not { } target)
            return StepOutcome.Stop;
        entry.ThatSpot5 = SpotKey5(target);
        runtime.Log(target.Kind == ZoneKind.ActiveSpot
            ? $"{name} targets {state.Player(you).DisplayName}'s Active Spot."
            : $"{name} targets {state.Player(you).DisplayName}'s Backstage Spot {target.Slot + 1}.");
        return StepOutcome.Done;
    }

    /// <summary>"Target a VT or Mascot your Opp. controls, that card's Passives do not trigger ...": a face-up card of their board.</summary>
    private StepOutcome Silence5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var opponent = OpponentOf(state, you);
        var candidates = VtuberZones(opponent).Append(MascotSpot(opponent)).SelectMany(zone => state.Zone(zone).Order).Select(state.Cards.Get)
            .Where(card => !card.IsFaceDown)
            // Best-first for the asker: a card with a Passive, whose effect the silence stops.
            .OrderBy(card => HasEffectType(_catalogue.Require(ProgramIdOf(card)), VCardEffectType.Passive) ? 0 : 1).ToList();
        return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, chosen =>
        {
            Queue(state);
            foreach (var card in chosen)
                Effects(state)!.Silenced.Add(new VCardSilence5 { Card = card.Id.Value, Bound = opponent.Value, Turn = state.TurnNumber });
        });
    }

    /// <summary>Whether a silence holds this card's Passives (<see cref="PassivesSilenced"/> reads which abilities are Passives).</summary>
    private static bool Silenced5(MatchState state, CardInstance card) =>
        Effects(state) is { Silenced.Count: > 0 } context && context.Silenced.Any(silence => silence.Card == card.Id.Value);

    /// <summary>Why a spot bar refuses this VTuber play, or null: its spot (a PL8's, or the VTuber an evolution is played onto).</summary>
    private string? SpotRefusal5(MatchState state, VCardCard card, PlayCardAction play)
    {
        if (card.Kind != VCardCardKind.Vt || Effects(state) is not { SpotBars.Count: > 0 } context)
            return null;
        var player = play.Player;
        ZoneId? spot = card.PowerLevel == 8
            ? state.Zone(ActiveSpot(player)).Count == 0 ? ActiveSpot(player)
              : ChosenBackstageSlot(play) is { } chosen ? BackstageSlot(player, chosen) : FreeBackstageSlot(state, player)
            : play.Targets.Count > 0 && state.Cards.TryGet(play.Targets[0]) is { } lower ? lower.Zone : null;
        return spot is { } target && context.SpotBars.Any(bar => bar.Player == player.Value && bar.Spot == SpotKey5(target))
            ? SpotBarRefusal5
            : null;
    }

    /// <summary>A World played by a player ends their bars "until they play a World"; combat ends them all.</summary>
    private static void EndSpotBars5(MatchState state, PlayerId? worldPlayer)
    {
        if (Effects(state) is not { SpotBars.Count: > 0 } context)
            return;
        context.SpotBars.RemoveAll(bar => bar.Until == UntilWorldOrCombat5 && (worldPlayer is null || bar.Player == worldPlayer.Value.Value));
    }

    /// <summary>
    /// "move a VT you control to an empty spot" (8.2.2.2): the VT (Backstage ones first: an empty Active Spot does not fight), then the
    /// empty spot of the same board; no VT or no empty spot: nothing. Its Allies go with it (G14).
    /// </summary>
    private StepOutcome MoveToEmptySpot5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        List<ZoneId> Empty() => new[] { ActiveSpot(you) }.Concat(Enumerable.Range(0, BackstageSlots).Select(slot => BackstageSlot(you, slot)))
            .Where(spot => state.Zone(spot).Count == 0).OrderBy(spot => spot.Kind == ZoneKind.ActiveSpot ? 1 : 0).ToList();
        if (entry.EventStage == 0)
        {
            var open = OwnVts(state, you).Where(vt => !vt.IsFaceDown).OrderBy(vt => vt.Zone.Kind == ZoneKind.ActiveSpot ? 1 : 0);
            var vts = entry.DecisionId == 0 ? Movable6(state, runtime, open) : open.Where(vt => !Anchored6(state, vt)).ToList(); // [final6]
            if (Empty().Count == 0 || vts.Count == 0)
                return StepOutcome.Stop;
            var outcome = ChooseCards(state, entry, runtime, you, vts, 1, false, name, step.Text, chosen =>
            {
                entry.ThatCard5 = chosen[0].Id.Value;
                entry.EventStage = 1;
            });
            if (outcome == StepOutcome.Waiting || entry.EventStage == 0)
                return outcome == StepOutcome.Waiting ? outcome : StepOutcome.Stop;
        }

        var moving = state.Cards.TryGet(new CardInstanceId(entry.ThatCard5));
        var spots = Empty();
        string Label(ZoneId spot) => spot.Kind == ZoneKind.ActiveSpot ? "Your Active Spot (empty)" : $"Your Backstage Spot {spot.Slot + 1} (empty)";
        ZoneId? target = null;
        if (moving is not null && spots.Count > 0)
        {
            if (entry.DecisionId != 0)
            {
                var answer = TakeAnswer(entry);
                target = spots.Cast<ZoneId?>().FirstOrDefault(spot => answer.Contains(SpotOptionId(spot!.Value)));
            }
            else if (spots.Count == 1)
            {
                target = spots[0];
            }
            else
            {
                return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose the empty spot {state.Cards.GetDefinition(moving.Id).Name} moves to.",
                    spots.Select(spot => new DecisionOption(SpotOptionId(spot), Label(spot))).ToList(), 1, 1);
            }
        }

        entry.EventStage = 0;
        if (moving is null || target is not { } to)
            return StepOutcome.Stop;
        MoveVt(state, runtime, moving, to); // not MoveCard: a move costs an Exalted VT its Power Level (8.1)
        runtime.Log(to.Kind == ZoneKind.ActiveSpot
            ? $"{state.Cards.GetDefinition(moving.Id).Name} moves to {state.Player(you).DisplayName}'s Active Spot."
            : $"{state.Cards.GetDefinition(moving.Id).Name} moves to {state.Player(you).DisplayName}'s Backstage Spot {to.Slot + 1}.");
        return StepOutcome.Done;
    }

    /// <summary>
    /// "Shuffle 1 card from your hand into your deck": the player picks the card (the question is theirs alone, the log does not name
    /// it); an empty hand stops the line (1.1.0.3: "Discard 2 cards from your hand, draw 2 cards" with too few does nothing).
    /// </summary>
    private StepOutcome HandToDeck5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var hand = state.Zone(ZoneId.Of(ZoneKind.Hand, you)).Order.Select(state.Cards.Get).ToList();
        if (hand.Count < step.Amount)
            return StepOutcome.Stop;
        var outcome = ChooseCards(state, entry, runtime, you, hand, step.Amount, false, name, step.Text, chosen =>
        {
            foreach (var card in chosen)
                runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Library, you));
            runtime.Shuffle(ZoneId.Of(ZoneKind.Library, you)); // 8.3.6
            runtime.Log($"{state.Player(you).DisplayName} shuffles {chosen.Count} card(s) from their hand into their deck.");
        });
        return outcome;
    }

    /// <summary>
    /// "both players may discard up to 3 cards from their hand and draw the same amount": the active player first, then the other
    /// (the lead's decision, r1223); each is asked alone, 0 to 3 cards, and one player's refusal does not stop the other's.
    /// </summary>
    private StepOutcome BothDiscardDraw5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, string name)
    {
        var only = step.Fact == DiscardOnlyFact5; // "you and your Opp. discard 1 card": exactly one each, nothing drawn
        var you = new PlayerId(entry.Controller);
        PlayerId[] order = only ? [you, OpponentOf(state, you)] : [state.ActivePlayer, OpponentOf(state, state.ActivePlayer)];
        while (entry.EventStage < order.Length)
        {
            var player = order[entry.EventStage];
            var hand = state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.Select(state.Cards.Get).ToList();
            if (entry.DecisionId == 0)
            {
                if (hand.Count == 0)
                {
                    entry.EventStage++;
                    continue;
                }

                var most = Math.Min(step.Amount, hand.Count);
                var cards = hand.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList();
                if (only)
                    return Ask(state, entry, runtime, player, DecisionKind.ChooseCard,
                        $"{name}: choose 1 card to discard from your hand (\"{step.Text}\").", cards, 1, 1);
                return Ask(state, entry, runtime, player, DecisionKind.ChooseCard,
                    $"{name}: choose up to {most} cards to discard from your hand; you draw as many (\"{step.Text}\").",
                    hand.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList(), 0, most);
            }

            var answer = TakeAnswer(entry);
            var picked = hand.Where(card => answer.Contains($"card:{card.Id.Value}")).Take(step.Amount).ToList();
            if (HoldDiscard9(state, entry, picked, answer)) // [final9] the World's discard question first
                return StepOutcome.Waiting;
            var chosen = picked.Where(card => Discard9(state, entry, runtime, card)).ToList(); // [final9] the ones not returned instead
            if (only && chosen.Count > 0)
                runtime.Log($"{state.Player(player).DisplayName} discards {string.Join(", ", chosen.Select(card => state.Cards.GetDefinition(card.Id).Name))}.");
            else if (!only && chosen.Count > 0)
            {
                runtime.Log($"{state.Player(player).DisplayName} discards {chosen.Count} card(s) and draws as many.");
                DrawCards(state, runtime, player, chosen.Count);
            }

            entry.EventStage++;
        }

        entry.EventStage = 0;
        return StepOutcome.Done;
    }

    /// <summary>
    /// The lead's reading (r1223): a Havoc's "If your Opp. does not play a Mascot this turn" is judged at the END of that turn - when
    /// the Havoc fires (8.1: at the start of the opponent's turn) the line is kept until that turn's end, then read and run.
    /// </summary>
    private bool WaitsForEndOfHavocTurn5(MatchState state, VCardPendingEffect entry, VCardLine line, PlayerId you)
    {
        var waits = line.Gates.Where(gate => gate.Later?.Until is EndOfHavocTurn5 or HavocTurn5).ToList();
        if (!entry.SingleLine || entry.FromLater5 || waits.Count == 0)
            return false;
        foreach (var wait in waits)
            ScheduleLater5(state, entry, wait, you); // "Havoc: When your Opp. plays a VT this turn, ...": every such event that turn
        return true;
    }

    /// <summary>A keyword triggered: "when you trigger an Invoke"; Fuel records the VTuber whose Fuel it was ("that VT").</summary>
    private void KeywordTriggered5(MatchState state, VCardGate gate, PlayerId you, CardInstance? source)
    {
        if (gate.Kind == VCardGateKind.Invoke)
            RaiseWatch5(state, VCardWatchEvents.Invoke, you, null);
        if (gate.Kind == VCardGateKind.Chain && ThisVt(state, source) is { } chained)
            BumpTurn(state, you, ChainVtPrefix5 + chained.Id.Value); // "a VT you control that triggered Chain this turn"
        if (gate.Kind == VCardGateKind.Fuel && ThisVt(state, source) is { } fueled)
            BumpTurn(state, you, FuelVtPrefix5 + fueled.Id.Value);
    }

    /// <summary>
    /// The lead's reading (r1223) of "If you triggered Fuel this turn, +2 PL to that VT": a VT whose Fuel you triggered this turn and
    /// that is still on your board (its lower form's Fuel counts after an evolution); with several, you pick.
    /// </summary>
    private StepOutcome ChooseFueledVt5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var fueled = OwnVts(state, you)
            .Where(vt => new[] { vt.Id }.Concat(ZoneCards(state, StackOf(vt.Zone))).Any(id => TurnCount(state, you, FuelVtPrefix5 + id.Value) > 0)).ToList();
        if (fueled.Count == 0)
            return StepOutcome.Stop;
        return ChooseCards(state, entry, runtime, you, fueled, 1, false, name, step.Text, chosen => entry.Subject = chosen[0].Id.Value);
    }

    /// <summary>
    /// The lead's reading (r1223) of "cause your Opp. to fail their next Crit": the whole next Crit of that player fails, every coin
    /// of a Crit(X); no coin is drawn, and the flips are shown as failed. Null when the player has no such Crit pending.
    /// </summary>
    private IReadOnlyList<CoinToss>? ForcedCritFail5(MatchState state, IEffectRuntime runtime, VCardPendingEffect entry, PlayerId flipper, int crit)
    {
        if (Effects(state) is not { FailNextCrit.Count: > 0 } context || !context.FailNextCrit.Remove(flipper.Value))
            return null;
        var why = _catalogue.Find(entry.CardId)?.Name ?? "Crit";
        state.RandomOutcomes.Record(flipper, RandomOutcomeKind.Coin, 2, Enumerable.Repeat(2, crit).ToArray(), why, crit: true);
        runtime.Log($"{state.Player(flipper).DisplayName}'s Crit fails: an effect made it fail.");
        return Enumerable.Repeat(new CoinToss(CoinFace.Tails, flipper, why), crit).ToList();
    }

    /// <summary>
    /// "The next time your Opp. discards a card from your deck, draw that card instead": the card the resolving player would discard
    /// from the other player's deck (the top card, or a revealed one: the lead's reading, r1223) is drawn by its owner instead,
    /// exactly once. The log does not name it.
    /// </summary>
    private bool DrawnInstead5(MatchState state, IEffectRuntime runtime, PlayerId discarder, CardInstanceId card)
    {
        var owner = state.Cards.Get(card).Owner;
        if (owner == discarder || Effects(state) is not { DrawInstead.Count: > 0 } context || !context.DrawInstead.Remove(owner.Value))
            return false;
        runtime.MoveCard(card, ZoneId.Of(ZoneKind.Hand, owner)); // a draw from the deck: Erupt (8.1) sees it
        runtime.Log($"{state.Player(owner).DisplayName} draws the card instead of discarding it.");
        return true;
    }

    /// <summary>"Your Opp. reveals cards they draw until after combat": each card that player draws is shown to both, when drawn.</summary>
    private void RevealDrawn5(MatchState state, IEffectRuntime runtime, CardInstance card)
    {
        if (Effects(state) is { RevealDraws.Count: > 0 } context && context.RevealDraws.Contains(card.Owner.Value))
            runtime.Log($"{state.Player(card.Owner).DisplayName} reveals {state.Cards.GetDefinition(card.Id).Name}, drawn.");
    }

    /// <summary>[hook of the "may" question] "No" first where yes costs the asked player: discarding their own Mascot.</summary>
    private static bool DeclineFirst5(VCardInstruction step) => step.Kind == VCardInstructionKind.DiscardMascot;

    /// <summary>
    /// "Discard the highest PL VT you control": the VTubers with the highest Power Level now; with a tie the resolving player picks
    /// (the lead's reading, r1223). A Bolster cancels it as any discard by an effect.
    /// </summary>
    private StepOutcome DiscardHighestVt5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var vts = OwnVts(state, you).ToList();
        if (vts.Count == 0)
            return StepOutcome.Stop;
        var highest = vts.Max(vt => LevelOf(state, vt));
        return ChooseCards(state, entry, runtime, you, vts.Where(vt => LevelOf(state, vt) == highest).ToList(), 1, false, name, step.Text, chosen =>
        {
            foreach (var vt in chosen.Where(vt => !CancelledByBolster(state, runtime, vt, you, step.Text)))
                DiscardFromBoard(state, runtime, vt);
        });
    }

    /// <summary>
    /// A Buff or Status Effect this player applied ("For each unique Buff you applied this turn"): the lead's reading (r1223) counts
    /// the different kinds, so the fact grows once per kind and turn.
    /// </summary>
    private static void Applied5(MatchState state, PlayerId player, string token)
    {
        var kind = token is VCardTokens.Food or VCardTokens.Bless or VCardTokens.Bolster ? UniqueBuffFact5
            : VCardTokens.VtStatuses.Contains(token) || VCardTokens.SpotStatuses.Contains(token) ? UniqueStatusFact5
            : null;
        if (kind is null)
            return;
        if (TurnCount(state, player, AppliedPrefix5 + token) == 0)
            BumpTurn(state, player, kind);
        BumpTurn(state, player, AppliedPrefix5 + token);
    }

    /// <summary>A Mascot replaced by one of a different element (4.1.2.3): the new element is remembered for the rest of the turn.</summary>
    private void RecordMascotReplaced5(MatchState state, VCardCard played)
    {
        var player = state.ActivePlayer;
        if (state.Zone(MascotSpot(player)).Order.Select(id => _catalogue.Find(state.Cards.Get(id).DefinitionId)).FirstOrDefault() is not { } previous
            || string.Equals(previous.Element, played.Element, StringComparison.OrdinalIgnoreCase))
            return;
        Queue(state);
        var prefix = $"{player.Value}:{MascotReplacedPrefix5}";
        foreach (var key in Effects(state)!.Turn.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)).ToList())
            Effects(state)!.Turn.Remove(key); // "the new element": the latest replacement's
        BumpTurn(state, player, MascotReplacedPrefix5 + (played.Element ?? VCardDeckValidator.NeutralElement));
    }

    private static string? NewMascotElement5(MatchState state, PlayerId you)
    {
        var prefix = $"{you.Value}:{MascotReplacedPrefix5}";
        return Effects(state)?.Turn.Keys.FirstOrDefault(key => key.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
    }

    /// <summary>The target words of this file on a chosen instruction.</summary>
    private List<CardInstance> Filtered5(MatchState state, VCardPendingEffect entry, VCardInstruction step, List<CardInstance> list, PlayerId you) => step.Fact switch
    {
        // "your left-most / right-most Backstage VT": the occupied Backstage Spot with the lowest / highest number (7.4.2.2 reads
        // the Backstage left to right).
        LeftMostFact5 => list.Where(vt => vt.Zone.Kind == ZoneKind.Backstage).OrderBy(vt => vt.Zone.Slot).Take(1).ToList(),
        RightMostFact5 => list.Where(vt => vt.Zone.Kind == ZoneKind.Backstage).OrderByDescending(vt => vt.Zone.Slot).Take(1).ToList(),
        // "a VT that matches the element of that Mascot": the played Mascot (QueuePlayTriggers' answered card); Neutral matches none.
        MatchesThatMascotFact5 => state.Cards.TryGet(new CardInstanceId(entry.Answered)) is { } mascot
                                  && _catalogue.Find(mascot.DefinitionId)?.Element is { } element
                                  && !string.Equals(element, VCardDeckValidator.NeutralElement, StringComparison.OrdinalIgnoreCase)
            ? list.Where(vt => string.Equals(_catalogue.Find(vt.DefinitionId)?.Element, element, StringComparison.OrdinalIgnoreCase)).ToList()
            : [],
        MovedThisTurnFact5 => list.Where(vt => new[] { vt.Id }.Concat(ZoneCards(state, StackOf(vt.Zone)))
            .Any(id => TurnCount(state, vt.Controller, MovedPrefix5 + id.Value) > 0)).ToList(),
        NoAdjacentFact5 => list.Where(vt => !AdjacentVts(state, vt).Any()).ToList(),
        ChainVtFact5 => list.Where(vt => new[] { vt.Id }.Concat(ZoneCards(state, StackOf(vt.Zone)))
            .Any(id => TurnCount(state, you, ChainVtPrefix5 + id.Value) > 0)).ToList(),
        NotTargetedFact5 => list.Where(vt => TurnCount(state, vt.Controller, TargetedPrefix5 + vt.Id.Value) == 0).ToList(),
        NewMascotElementFact5 => NewMascotElement5(state, you) is { } element
            ? list.Where(vt => string.Equals(_catalogue.Find(vt.DefinitionId)?.Element, element, StringComparison.OrdinalIgnoreCase)).ToList()
            : [],
        _ => list,
    };

    /// <summary>
    /// "return all PL10 VT's on the board back to their deck": every PL10 VTuber of both boards (the lead's reading, r1223), its
    /// attached cards discarded (8.2.11.2), into its owner's deck, shuffled; a Bolster cancels it on the opponent's VTuber.
    /// </summary>
    private StepOutcome ReturnAllPl105(MatchState state, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var returned = new[] { you, OpponentOf(state, you) }.SelectMany(player => OwnVts(state, player))
            .Where(vt => _catalogue.Find(vt.DefinitionId)?.PowerLevel == 10).ToList();
        foreach (var vt in returned.Where(vt => !CancelledByBolster(state, runtime, vt, you, step.Text)))
        {
            if (vt.Zone is { Kind: ZoneKind.ActiveSpot, Owner: { } owner })
            {
                foreach (var attached in state.Zone(AttachedZone(owner)).Order.ToList())
                    runtime.MoveCard(attached, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(attached).Owner));
            }

            runtime.Log($"{name}: {state.Player(vt.Owner).DisplayName} returns {state.Cards.GetDefinition(vt.Id).Name} to their deck.");
            runtime.MoveCard(vt.Id, ZoneId.Of(ZoneKind.Library, vt.Owner));
            runtime.Shuffle(ZoneId.Of(ZoneKind.Library, vt.Owner));
        }

        return StepOutcome.Done;
    }

    /// <summary>
    /// VTs an effect chose or named (one VT, not "all VT's"): "If a VT targeted an adjacent VT this turn" (an effect of a VT of yours
    /// that hit a VT next to it) and the first time each turn the active player's effect targets a VT of the other player - both the
    /// lead's readings (r1223). Raised once, after the instruction did its work.
    /// </summary>
    private Action<IReadOnlyList<CardInstance>> Targeting5(MatchState state, VCardPendingEffect entry, PlayerId chooser, Action<IReadOnlyList<CardInstance>> apply) =>
        chosen =>
        {
            var vts = chosen.Where(card => IsVtSpot(card.Zone) && _catalogue.Find(card.DefinitionId)?.Kind == VCardCardKind.Vt)
                .Select(card => (Vt: card, Lower: ZoneCards(state, StackOf(card.Zone)).ToList())).ToList();
            apply(chosen);
            // An effect that returned only the top form (ReturnTopForm) hit the VTuber that still stands there as its lower form.
            Targeted5(state, entry, chooser, vts.Select(each => IsVtSpot(each.Vt.Zone)
                ? each.Vt
                : each.Lower.Select(state.Cards.Get).FirstOrDefault(form => IsVtSpot(form.Zone)) ?? each.Vt).ToList());
        };

    /// <summary>The turn facts recorded about a VTuber (not about one printed card) by its top card's id.</summary>
    private static readonly string[] VtFactPrefixes5 =
    [
        GainedPrefix5, LostPrefix5, ChainVtPrefix5, FuelVtPrefix5, TargetedPrefix5, MovedPrefix5, AttachedToPrefix5, AlreadyDecayedPrefix5,
        BuffedFactPrefix, LockedVtFactPrefix, LockBarredPrefix,
    ];

    /// <summary>ReturnTopForm: what happened to the VTuber this turn stays with the form that takes the spot back.</summary>
    private static void TurnFactsFollow5(MatchState state, CardInstanceId top, CardInstanceId below)
    {
        if (Effects(state)?.Turn is not { } turn)
            return;
        foreach (var key in turn.Keys.ToList())
        {
            var fact = key[(key.IndexOf(':') + 1)..];
            if (VtFactPrefixes5.FirstOrDefault(prefix => fact == prefix + top.Value) is not { } matched)
                continue;
            var name = key[..^fact.Length] + matched + below.Value;
            turn[name] = turn.GetValueOrDefault(name) + turn[key];
            turn.Remove(key);
        }
    }

    private void Targeted5(MatchState state, VCardPendingEffect entry, PlayerId chooser, IReadOnlyList<CardInstance> vts)
    {
        if (vts.Count == 0)
            return;
        var you = new PlayerId(entry.Controller);
        if (state.Cards.TryGet(new CardInstanceId(entry.Source)) is { } source && IsVtSpot(source.Zone) && source.Controller == you
            && _catalogue.Find(source.DefinitionId)?.Kind == VCardCardKind.Vt
            && vts.Any(vt => AdjacentVts(state, source).Any(adjacent => adjacent.Id == vt.Id)))
            BumpTurn(state, you, TargetedAdjacentFact5);
        var hit = vts.Where(vt => vt.Controller != you).ToList();
        if (you != state.ActivePlayer || chooser != you || hit.Count == 0 || TurnCount(state, you, WatchFact5 + VCardWatchEvents.Targets) > 0)
            return;
        foreach (var vt in hit)
            BumpTurn(state, vt.Controller, TargetedPrefix5 + vt.Id.Value);
        RaiseWatch5(state, VCardWatchEvents.Targets, you, hit[0]);
    }

    /// <summary>8.2.10.1: the discard pile went into the empty deck - the turn fact and the watchers.</summary>
    private void Reshuffled5(MatchState state, PlayerId player)
    {
        BumpTurn(state, player, ReshuffledFact5);
        RaiseWatch5(state, VCardWatchEvents.Reshuffle, player, null);
    }

    /// <summary>The Coins a player keeps through the After Combat discard (8.1 Coin Pile): one per card of theirs that stores one.</summary>
    private int StoredCoins5(MatchState state, PlayerId player) =>
        Math.Min(state.Player(player).Resources[VCardTokens.Coins], BoardInOrder(state, player).Count(card => HasRule5(card, VCardStanding.StoreCoin)));

    /// <summary>8.1 Bolster, 7.4.1.1: a VTuber discarded from a VT spot takes its Buffs with it.</summary>
    private void BuffsDiscarded5(MatchState state, CardInstance vt)
    {
        if (vt.CounterTotal(VCardTokens.Bolster) > 0)
            RaiseWatch5(state, VCardWatchEvents.BolsterDiscarded, vt.Controller, vt); // "When a Bolster token is discarded from a VT you control"
        if (vt.CounterTotal(VCardTokens.Food) > 0)
            RaiseWatch5(state, VCardWatchEvents.FoodDiscarded, vt.Controller, vt); // "After you discard Food"
    }

    /// <summary>
    /// The lead's reading (r1223): after every accepted action or answer and before every effect step, each board VTuber's Power
    /// Level without its top card's printed level is compared with the value last seen; a rise is "gained PL this turn", a drop
    /// "lost PL this turn" (both can hold). A VTuber new on the board - an evolution's new top card too - starts at its value.
    /// </summary>
    private void PlCompared5(MatchState state)
    {
        if (state.Phase == PhaseSetup)
            return;
        Queue(state);
        var seen = Effects(state)!.PlSeen;
        var now = new Dictionary<long, int>();
        foreach (var player in state.Players)
        {
            foreach (var vt in OwnVts(state, player.Id))
            {
                var value = LevelOf(state, vt) - (_catalogue.Find(vt.DefinitionId)?.PowerLevel ?? 0);
                now[vt.Id.Value] = value;
                if (!seen.TryGetValue(vt.Id.Value, out var before) || before == value)
                    continue;
                BumpTurn(state, vt.Controller, (value > before ? GainedPrefix5 : LostPrefix5) + vt.Id.Value);
            }
        }

        seen.Clear();
        foreach (var (id, value) in now)
            seen[id] = value;
    }

    /// <summary>The ledger of a board VTuber, its lower forms included ("that VT already gained PL this turn").</summary>
    private static bool PlChangedThisTurn5(MatchState state, CardInstance vt, string prefix) =>
        new[] { vt.Id }.Concat(ZoneCards(state, StackOf(vt.Zone))).Any(id => TurnCount(state, vt.Controller, prefix + id.Value) > 0);

    /// <summary>A kept line's costs were paid: its keywords triggered now ("If you triggered Invoke this turn", "when you trigger an Invoke").</summary>
    private void LaterPaid5(MatchState state, VCardLine line, PlayerId you)
    {
        foreach (var gate in line.Gates.Where(IsCostGate))
        {
            BumpTurn(state, you, VCardEffectReader.TriggerKey(gate.Kind.ToString()));
            if (gate.Kind == VCardGateKind.Invoke)
                RaiseWatch5(state, VCardWatchEvents.Invoke, you, null);
        }
    }

    /// <summary>The kept lines waiting for this event run now, each as its controller's effect; a <c>once</c> line is done then.</summary>
    private void FireLater5(MatchState state, string watched, PlayerId actor, CardInstance? card)
    {
        if (Effects(state) is not { Later.Count: > 0 } context)
            return;
        foreach (var later in context.Later.Where(later => later.Event == watched).ToList())
        {
            var controller = new PlayerId(later.Controller);
            if ((later.Who == nameof(VCardSide.You) && actor != controller) || (later.Who == nameof(VCardSide.Opponent) && actor == controller))
                continue;
            if (later.Card != 0 && card?.Id.Value != later.Card)
                continue; // "that PL9 VT": another card was played
            if (later.Spot.Length > 0 && (card is null || SpotKey5(card.Zone) != later.Spot))
                continue; // a remembered spot: a VT played elsewhere
            if (later.Until == SpotThenTurnEnd5)
            {
                // Used up: the line is kept for the end of this turn, for the VT played there.
                context.Later.Remove(later);
                context.Later.Add(new VCardLater5
                {
                    Source = later.Source, CardId = later.CardId, Ability = later.Ability, Line = later.Line, Controller = later.Controller,
                    Event = VCardWatchEvents.TurnEnd, Who = nameof(VCardSide.Any), Until = "once", Turn = state.TurnNumber, Subject = card!.Id.Value,
                });
                continue;
            }

            if (later.Until == SpotPlay5)
                context.Later.Remove(later); // used up by this VT
            // "at the end of this turn": the turn the line was kept on.
            if (watched == VCardWatchEvents.TurnEnd && later.Turn != state.TurnNumber)
                continue;
            Queue(state).Add(new VCardPendingEffect
            {
                Source = later.Source, CardId = later.CardId, Controller = later.Controller, Ability = later.Ability, Line = later.Line,
                SingleLine = true, Subject = later.Subject != 0 ? later.Subject : card?.Id.Value ?? 0, FromLater5 = true,
            });
            if (later.Until == "once")
                context.Later.Remove(later);
        }
    }

    /// <summary>The history of one player's last finished turn, or null.</summary>
    private static Dictionary<string, int>? TurnOf5(MatchState state, int seat) =>
        Effects(state)?.TurnOf.GetValueOrDefault(seat.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>
    /// A ledger read <c>[not|]turn|actor|fact[,fact]</c>: <c>this</c> turn, <c>last</c> finished turn, the opponent's last turn
    /// (<c>opp-last</c>); the facts of <c>you</c> or <c>opp</c>; any of the facts at least once.
    /// </summary>
    private int LedgerRead5(MatchState state, string value, PlayerId you, out bool negated)
    {
        var parts = value.Split('|');
        negated = parts[0] == "not";
        if (negated)
            parts = parts[1..];
        var opponent = OpponentOf(state, you);
        var turn = parts[0] switch
        {
            "this" => Effects(state)?.Turn,
            "last" => Effects(state) is { LastFinisher: >= 0 } context ? TurnOf5(state, context.LastFinisher) : null,
            _ => TurnOf5(state, opponent.Value),
        };
        var actor = parts[1] == "opp" ? opponent : you;
        return parts[2].Split(',').Sum(fact => TurnFacts(turn, actor, fact));
    }

    private int LedgerCount5(MatchState state, string value, PlayerId you) => value == OppLostCountFact5
        ? OwnVts(state, OpponentOf(state, you)).Count(vt => PlChangedThisTurn5(state, vt, LostPrefix5))
        : LedgerRead5(state, value, you, out _);

    /// <summary>The conditions of engineer V1; false for a kind no engine code knows (the reader then must not admit it).</summary>
    private bool Triggers5ConditionHolds(MatchState state, VCardCondition condition, PlayerId you, CardInstance? source, VCardPendingEffect? entry = null)
    {
        switch (condition.Kind)
        {
            case VCardConditionKind.Ledger when condition.Value == PairedWithThisFact5:
                return ThisVt(state, source) is { } paired && PairedWith(state, you, paired);
            case VCardConditionKind.Ledger when condition.Value == SubjectAlreadyDecayedFact5:
                return entry is { Subject: > 0 } && TurnCount(state, you, AlreadyDecayedPrefix5 + entry.Subject) > 0;
            case VCardConditionKind.Ledger when condition.Value == FirstVtLockedFact5:
                return source is not null && TurnCount(state, you, $"{WatchFact5}{VCardWatchEvents.Lock}:{VCardCardKind.Vt}") == 1
                       && TurnCount(state, you, LockedCardPrefix5 + source.Id.Value) == 1;
            case VCardConditionKind.Ledger when condition.Value == EmptyBackstageFact5:
                return Enumerable.Range(0, BackstageSlots).Count(slot => state.Zone(BackstageSlot(you, slot)).Count == 0) >= condition.Amount;
            case VCardConditionKind.Ledger when condition.Value == SubjectGainedFact5:
                return entry is { Subject: > 0 } && state.Cards.TryGet(new CardInstanceId(entry.Subject)) is { } gained && IsVtSpot(gained.Zone)
                       && PlChangedThisTurn5(state, gained, GainedPrefix5);
            case VCardConditionKind.Ledger when condition.Value == AttachedToThisFact5:
                return AttachedToThis5(state, you, source);
            case VCardConditionKind.Ledger:
            {
                var count = LedgerRead5(state, condition.Value!, you, out var negated);
                return negated ? count < Math.Max(1, condition.Amount) : count >= Math.Max(1, condition.Amount);
            }

            case VCardConditionKind.LostPreviousCombat:
                return Effects(state) is { PreviousCombat: >= 0 } context && context.PreviousCombat != you.Value;
            case VCardConditionKind.ThisNotPlayedThisTurn:
                return ThisVt(state, source) is { } vt
                       && state.Players.All(player => TurnCount(state, player.Id, CardPlayedPrefix5 + vt.Id.Value) == 0);
            case VCardConditionKind.NthOfKindThisTurn:
                return TurnCount(state, you, PlayedKindPrefix + condition.CardKind) == condition.Amount;
            case VCardConditionKind.EmptyBackstageAtLeast:
                return Enumerable.Range(0, BackstageSlots).Count(slot => state.Zone(BackstageSlot(you, slot)).Count == 0) >= condition.Amount;
            default:
                return false;
        }
    }

    // ------------------------------------------------------------------------------------------ standing effects

    /// <summary>
    /// A standing effect: written into the bound player's turn history now ("this turn"), or kept on that player until their next
    /// turn starts ("next turn", <see cref="BeginTurn5"/>). A rule on the card itself does nothing when it resolves.
    /// </summary>
    private StepOutcome Standing5(MatchState state, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var bound = step.Side == VCardSide.Opponent ? OpponentOf(state, you) : you;
        switch (step.Token)
        {
            case VCardStanding.ThisTurn:
                Bind5(state, bound, step.Fact!, step.Amount);
                break;
            case VCardStanding.Pending:
            {
                Queue(state);
                var list = step.Fact switch
                {
                    FailNextCritFact5 => Effects(state)!.FailNextCrit,
                    DrawInsteadFact5 => Effects(state)!.DrawInstead,
                    _ => Effects(state)!.RevealDraws,
                };
                if (!list.Contains(bound.Value))
                    list.Add(bound.Value);
                break;
            }

            case VCardStanding.NextTurn:
                state.Player(bound).Delayed.Add(new DelayedEffect(PhaseStartOfTurn, null, StandingKind5, Math.Max(1, step.Amount),
                    $"{step.Fact}|{state.TurnNumber.ToString(System.Globalization.CultureInfo.InvariantCulture)}"));
                break;
            default:
                return StepOutcome.Done;
        }

        runtime.Log($"{name}: \"{step.Text}\".");
        return StepOutcome.Done;
    }

    /// <summary>Writes a standing effect on a player for the current turn; the lowest Support limit binds.</summary>
    private static void Bind5(MatchState state, PlayerId bound, string fact, int amount)
    {
        Queue(state);
        var turn = Effects(state)!.Turn;
        var key = $"{bound.Value}:{fact}";
        turn[key] = fact == VCardStanding.SupportCap && turn.TryGetValue(key, out var cap) ? Math.Min(cap, Math.Max(1, amount)) : Math.Max(1, amount);
    }

    /// <summary>6.2.1: the standing effects due on the turn that starts now bind its player for that turn.</summary>
    private void BeginTurn5(MatchState state)
    {
        var player = state.Player(state.ActivePlayer);
        foreach (var due in player.Delayed.Where(entry => entry.Kind == StandingKind5
                                                          && int.Parse(entry.Detail.Split('|')[1], System.Globalization.CultureInfo.InvariantCulture) < state.TurnNumber)
                     .ToList())
        {
            player.Delayed.Remove(due);
            Bind5(state, player.Id, due.Detail.Split('|')[0], due.Amount);
        }
    }

    /// <summary>
    /// The Supports counted towards a player's limit this turn (6.2.2.2b, 4.6.4.4): the active player's Reinforcements not, while
    /// the Active World says so ("Reinforcements do not count towards the Support Limit during a player's turn").
    /// </summary>
    private int SupportsCounted5(MatchState state, PlayerId player) =>
        state.Player(player).Resources[SupportsPlayedKey]
        - (WorldCap5(state, VCardStanding.ReinforcementsUncounted) is not null ? TurnCount(state, player, ReinforcementsCountedKey5) : 0);

    /// <summary>The active player's Reinforcement went on the Queue and was counted as a Support (4.6.4.4).</summary>
    private static void ReinforcementCounted5(MatchState state, PlayerId player) => BumpTurn(state, player, ReinforcementsCountedKey5);

    /// <summary>"VT's that are Submerged cannot have Buffs applied to them" while a card with that rule is on the board.</summary>
    private bool BuffBarred5(MatchState state, CardInstance vt, string token) =>
        token is VCardTokens.Food or VCardTokens.Bless or VCardTokens.Bolster && vt.CounterTotal(VCardTokens.Submerge) > 0
        && state.Players.SelectMany(player => BoardInOrder(state, player.Id)).Concat(ActiveWorld(state)).Any(card => HasRule5(card, VCardStanding.NoBuffsSubmerged));

    /// <summary>The Supports a player may play this turn (6.2.2.2b), lowered by a standing "can only play one Support".</summary>
    private static int SupportCap5(MatchState state, PlayerId player) =>
        Restricted(state, player, VCardStanding.SupportCap) ? Math.Min(SupportsPerTurn, TurnCount(state, player, VCardStanding.SupportCap)) : SupportsPerTurn;

    /// <summary>Why a standing effect refuses this play from hand now, or null.</summary>
    private string? PlayRefusal5(MatchState state, VCardCard card, PlayCardAction play)
    {
        var player = play.Player;
        if (TurnCount(state, player, NoPlayPrefix5 + play.Card.Value) > 0)
            return "An effect stops this card from being played this turn.";
        if (Effects(state) is { } barred && barred.NoPlayUntilCombat.Contains(play.Card.Value)) // [choices5]
            return "An effect stops this card from being played until after combat.";
        if (card.EvolvesFrom is not null && play.Targets.Count > 0 && state.Cards.TryGet(play.Targets[0]) is { } evolveBase
            && EvolveBarred5(state, evolveBase)) // [choices5]
            return "An effect stops this VT from evolving until your Opp. plays a Mascot or until after combat.";
        if (SpotRefusal5(state, card, play) is { } spotBar)
            return spotBar;
        if (card.Kind == VCardCardKind.Mascot && Restricted(state, player, VCardStanding.NoMascots))
            return "An effect stops this player from playing a Mascot this turn.";
        if (card.Kind == VCardCardKind.World && Restricted(state, player, VCardStanding.NoWorlds))
            return "An effect stops this player from playing a World this turn.";
        // A PL9 or PL10 VTuber is only ever played as an evolution (4.1.1.4).
        if (card is { Kind: VCardCardKind.Vt, PowerLevel: >= 9 } && WorldCap5(state, VCardStanding.EvolveCap) is { } evolutions
            && TurnCount(state, player, EvolvedAnyFact) >= evolutions)
            return $"The Active World lets each player evolve only {evolutions} VT on their turn.";
        if (card.Kind != VCardCardKind.Support)
            return null;
        if (SupportsCounted5(state, player) >= SupportCap5(state, player) && SupportCap5(state, player) < SupportsPerTurn)
            return "An effect lets this player play only one Support this turn.";
        if (Restricted(state, player, VCardStanding.NoSameSubtype) && EffectTypes.SubtypeOf(card) is { } subtype
            && TurnCount(state, player, PlayedKindPrefix + subtype) > 0)
            return "An effect stops this player from playing a second Support of the same subtype this turn.";
        return null;
    }

    /// <summary>A rule on the card itself bars its Lock: "This Mascot may not be Locked the turn it is played."</summary>
    private bool LockBarred5(MatchState state, PlayerId player, CardInstance card) =>
        ((HasRule5(card, VCardStanding.NotLockedTurnPlayed) || WorldCap5(state, VCardStanding.NotLockedTurnPlayed) is not null)
            && TurnCount(state, player, CardPlayedPrefix5 + card.Id.Value) > 0)
        || (HasRule5(card, VCardStanding.LockOnce) && TurnCount(state, player, LockedCardPrefix5 + card.Id.Value) > 0)
        || (WorldCap5(state, VCardStanding.LockCap) is { } cap && TurnCount(state, player, WatchFact5 + VCardWatchEvents.Lock) >= cap);

    /// <summary>Whether a card's own program prints a rule (a static <see cref="VCardInstructionKind.Standing"/> line).</summary>
    private bool HasRule5(CardInstance card, string fact) =>
        ReadingOf(ProgramIdOf(card)).Program is { } program
        && program.With(VCardTrigger.Static).SelectMany(ability => ability.Lines).SelectMany(line => line.Steps)
            .Any(step => step is { Kind: VCardInstructionKind.Standing, Token: VCardStanding.Rule } && step.Fact == fact);

    /// <summary>The instructions of engineer V1.</summary>
    private StepOutcome PerformTriggers5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you,
        string name) => step.Kind switch
    {
        VCardInstructionKind.Standing => step.Fact == VCardFinal6.BoostOnlyThis ? BoostOnlyThis6(state, entry, step, runtime, you, name) // [final6]
            : Standing5(state, step, runtime, you, name),
        VCardInstructionKind.ThatBar => ThatBar5(state, entry, step, runtime, you, name),
        VCardInstructionKind.HandToDeck => HandToDeck5(state, entry, step, runtime, you, name),
        VCardInstructionKind.ReturnAllPl10 => ReturnAllPl105(state, step, runtime, you, name),
        VCardInstructionKind.DiscardHighestVt => DiscardHighestVt5(state, entry, step, runtime, you, name),
        VCardInstructionKind.ChooseFueledVt => ChooseFueledVt5(state, entry, step, runtime, you, name),
        VCardInstructionKind.MoveToEmptySpot => MoveToEmptySpot5(state, entry, step, runtime, you, name),
        VCardInstructionKind.BothDiscardDraw => BothDiscardDraw5(state, entry, step, runtime, name),
        VCardInstructionKind.TargetSpot => TargetSpot5(state, entry, step, runtime, you, name),
        VCardInstructionKind.Silence => Silence5(state, entry, step, runtime, you, name),
        _ => PerformChoices5(state, entry, step, runtime, you, name), // [choices5] VCardRules.Effects.Choices5.cs
    };

    // ------------------------------------------------------------------------------------------ watched events

    /// <summary>The events the rules raise (<see cref="RaiseWatch5"/>); a head the reader reads for any other event never triggers.</summary>
    internal static readonly IReadOnlySet<string> RaisedWatchEvents5 = new HashSet<string>(new[]
    {
        VCardWatchEvents.Lock, VCardWatchEvents.Unlock, VCardWatchEvents.TurnEnd, VCardWatchEvents.Evolve, VCardWatchEvents.Decay,
        VCardWatchEvents.Snap, VCardWatchEvents.BolsterBlocks, VCardWatchEvents.Buff, VCardWatchEvents.Attach,
        VCardWatchEvents.CritSuccess, VCardWatchEvents.Discarded, VCardWatchEvents.ThisMoved, VCardWatchEvents.Erupt,
        VCardWatchEvents.Invoke, VCardWatchEvents.SpendCoins, VCardWatchEvents.ThisAllyDiscarded, VCardWatchEvents.Targets,
        VCardWatchEvents.BolsterDiscarded, VCardWatchEvents.Reshuffle, VCardWatchEvents.Swap, VCardWatchEvents.FoodDiscarded, VCardWatchEvents.VtLeft,
        VCardWatchEvents.Revived, VCardWatchEvents.SpotPlayed, VCardWatchEvents.YouDraw,
        VCardWatchEvents.DiscardFromOpp,
        VCardWatchEvents.AllyAttached, VCardWatchEvents.StatusDiscarded, // [final] VCardRules.Effects.Final5.cs
    }.Concat(Enum.GetNames<VCardCardKind>().Concat(Enum.GetNames<VCardSupportSubtype>()).Select(VCardWatchEvents.Play)), StringComparer.Ordinal);

    /// <summary>
    /// A card changed zones: a card discarded during a turn (not by an After Combat step, 7.1.0.2: combat is no turn; not a lower form
    /// an evolution moved away, 4.1.1.3), and a VTuber that moved from one board spot to another.
    /// </summary>
    private void Moved5(MatchState state, CardInstance card, ZoneId from, ZoneId to)
    {
        if (_evolving || state.Phase == PhaseSetup)
            return;
        if (IsBoardZone(from) && !IsBoardZone(to) && Effects(state) is { Silenced.Count: > 0 } silencing)
            silencing.Silenced.RemoveAll(silence => silence.Card == card.Id.Value); // "that card": the one on the board
        // The After Combat steps and their effects run from the Queue (OnAfterCombat) until its cleanup entry has resolved.
        var afterCombat = Queue(state).Any(entry => entry.Kind is { } kind
            && (kind.StartsWith("ac-", StringComparison.Ordinal) || kind == "after-combat-cleanup"));
        if (to.Kind == ZoneKind.Graveyard && from.Kind != ZoneKind.Graveyard && !afterCombat)
            RaiseWatch5(state, VCardWatchEvents.Discarded, card.Owner, card);
        if (IsVtSpot(from) && !IsBoardZone(to) && _catalogue.Find(card.DefinitionId)?.Kind == VCardCardKind.Vt)
            RaiseWatch5(state, VCardWatchEvents.VtLeft, card.Controller, card, leftFrom: from); // "leaves the board"
        if (IsVtSpot(from) && IsVtSpot(to) && from != to && _catalogue.Find(card.DefinitionId)?.Kind == VCardCardKind.Vt)
        {
            BumpTurn(state, card.Controller, MovedPrefix5 + card.Id.Value); // "Feed all VT's that moved this turn" (a swap moves both, 8.2.2.3)
            RaiseWatch5(state, VCardWatchEvents.ThisMoved, card.Controller, card);
            SubmergedMoved5(state, card); // [choices5] "While that VT is Submerged this way, ... when that VT moves"
        }
        // "When this Ally is discarded from your board": the Ally itself is off the board now, so it is asked directly; the
        // VTuber it was attached to is "that VT" (none when that VTuber left first: its Allies were detached, FollowHost).
        if (from.Kind == ZoneKind.AttachedSupport && to.Kind == ZoneKind.Graveyard)
            Enqueue(state, card, VCardTrigger.Watch, card.Owner, firstPlayed: false,
                ability => ability.Watch?.Event == VCardWatchEvents.ThisAllyDiscarded, subject: card.AttachedTo?.Value ?? 0,
                programId: card.DefinitionId);
        AllyDiscarded5(state, card, from, to); // [final] "you discarded 2 or more attached Allies this turn"
    }

    /// <summary>A queued ability: an Erupt (<see cref="VCardTrigger.OnDraw"/>) is recorded and watched as triggered.</summary>
    private void Queued5(MatchState state, CardInstance card, VCardTrigger trigger, PlayerId controller)
    {
        if (trigger != VCardTrigger.OnDraw)
            return;
        BumpTurn(state, controller, VCardEffectReader.TriggerKey("Erupt"));
        BumpTurn(state, controller, EruptsFact5); // once per Erupt: "For each Erupt you triggered this turn" (the keyword's own record grows per line run)
        RaiseWatch5(state, VCardWatchEvents.Erupt, controller, card);
    }

    /// <summary>The ability id of a World's activated ability (<see cref="VCardTrigger.WorldAbility"/>) in <c>LegalActions</c>.</summary>
    public const string WorldAbilityId = "vcard:world-ability";

    /// <summary>Turn history key: this player used the Active World's ability this turn.</summary>
    private const string WorldAbilityUsedKey5 = "world-ability";

    /// <summary>An Ally was played onto a VTuber (8.2.3.3): the attach watchers, after the play's own "After" Passives.</summary>
    private void Played5(MatchState state, IEffectRuntime runtime, CardInstance card, VCardCard printed, PlayerId player)
    {
        PlayEvent5(state, card, printed, player);
        if (printed.Kind == VCardCardKind.Vt && IsVtSpot(card.Zone) && !HasLowerForm5(state, card))
            FireLater5(state, VCardWatchEvents.SpotPlayed, player, card); // a remembered spot: played from the hand, not evolved
        if (EffectTypes.SubtypeOf(printed) == VCardSupportSubtype.Ally && card.Zone.Kind == ZoneKind.AttachedSupport
            && ThisVt(state, card) is { } host)
            Attached5(state, runtime, player, host, card);
    }

    /// <summary>A card was played, a cancelled one too (8.3.4.2): "when a World is played", "when your Opp. plays a Reinforcement".</summary>
    private void PlayEvent5(MatchState state, CardInstance card, VCardCard printed, PlayerId player)
    {
        RaiseWatch5(state, VCardWatchEvents.Play(printed.Kind.ToString()), player, card);
        if (printed.Kind == VCardCardKind.World)
            EndSpotBars5(state, player); // "until they play a World"
        if (EffectTypes.SubtypeOf(printed) is { } subtype)
            RaiseWatch5(state, VCardWatchEvents.Play(subtype.ToString()), player, card);
    }

    /// <summary>
    /// An Ally was attached to a VTuber (8.2.3.3): the ledger keeps which VTuber ("If you attached an Ally to this VT this turn"),
    /// and the attach watchers trigger with the VTuber as "that VT".
    /// </summary>
    /// <param name="ally">[final] The attached Ally: <see cref="VCardWatchEvents.AllyAttached"/> names it as the event's card.</param>
    private void Attached5(MatchState state, IEffectRuntime runtime, PlayerId player, CardInstance host, CardInstance? ally = null)
    {
        BumpTurn(state, player, AttachedToPrefix5 + host.Id.Value);
        AttachBonus6(state, runtime, player, host); // [final6] "+1 PL to this VT when you attach an Ally to a Backstage VT"
        RaiseWatch5(state, VCardWatchEvents.Attach, player, host);
        if (ally is not null)
            RaiseWatch5(state, VCardWatchEvents.AllyAttached, player, ally);
    }

    /// <summary>"If you attached an Ally to this VT this turn": to the VTuber's top card or a lower form under it (4.1.1.3).</summary>
    private bool AttachedToThis5(MatchState state, PlayerId you, CardInstance? source) =>
        ThisVt(state, source) is { } vt
        && new[] { vt.Id }.Concat(ZoneCards(state, StackOf(vt.Zone))).Any(id => TurnCount(state, you, AttachedToPrefix5 + id.Value) > 0);

    /// <summary>The Active World's activated ability, offered to the active player once a turn in their Main Phase (6.2.2.2).</summary>
    private IEnumerable<LegalAction> WorldAbilityOffers5(MatchState state, PlayerId player)
    {
        foreach (var world in ActiveWorld(state))
        {
            if (ValidateWorldAbility5(state, new ActivateAbilityAction { Card = world.Id, AbilityId = WorldAbilityId, Player = player }) is not { Accepted: true })
                continue;
            var printed = _catalogue.Require(world.DefinitionId);
            yield return new LegalAction(new ActivateAbilityAction { Card = world.Id, AbilityId = WorldAbilityId, Player = player },
                $"Use {printed.Name}: \"{printed.Text}\"", printed.Name);
        }
    }

    private ActionResult ValidateWorldAbility5(MatchState state, ActivateAbilityAction action)
    {
        if (action.Player != state.ActivePlayer || state.Phase != PhaseMain)
            return ActionResult.Rejected("Only the active player may use the Active World's ability, in their Main Phase.");
        if (state.Cards.TryGet(action.Card) is not { Zone.Kind: ZoneKind.WorldZone } world
            || ReadingOf(ProgramIdOf(world)).Program?.With(VCardTrigger.WorldAbility).Any() != true)
            return ActionResult.Rejected("The Active World has no ability a player can use.");
        if (TurnCount(state, action.Player, WorldAbilityUsedKey5) > 0)
            return ActionResult.Rejected("Players may use this ability once on their turn.");
        return ActionResult.AcceptedResult;
    }

    /// <summary>The player uses the Active World's ability: it is counted for the turn and resolves as theirs (8.3.3.3).</summary>
    private void UseWorldAbility5(MatchState state, ActivateAbilityAction action, IEffectRuntime runtime)
    {
        var world = state.Cards.Get(action.Card);
        BumpTurn(state, action.Player, WorldAbilityUsedKey5);
        runtime.Log($"{state.Cards.GetDefinition(world.Id).Name}'s ability is used.");
        Enqueue(state, world, VCardTrigger.WorldAbility, action.Player, firstPlayed: false);
        Pump(state, runtime);
    }

    /// <summary>
    /// An event happened (<see cref="VCardWatchEvents"/>): it enters the actor's turn history ("the first time ... each turn"), and
    /// every card on the board - and the Active World - with a <see cref="VCardTrigger.Watch"/> ability for it queues that ability,
    /// the event's card as "that VT". On a World "you" is the active player (8.3.3.3), but "a player ..., that player / their Opp."
    /// names the actor, so a World's ability for any player's event resolves with the actor as its "you".
    /// </summary>
    /// <param name="before">4.6.6: true queues only the "When" abilities, false only the others; null all of them.</param>
    /// <param name="firstPlayed">The event is a card's play and it was its player's first card this turn (Jolt, 8.1).</param>
    /// <param name="rulesStep">Raised by a rules step (7.4.1.3's Unlock): the effects resolve right after that step.</param>
    private void RaiseWatch5(MatchState state, string watched, PlayerId actor, CardInstance? card, bool? before = null,
        bool firstPlayed = false, bool rulesStep = false, ZoneId? leftFrom = null)
    {
        var kind = card is null ? (VCardCardKind?)null : _catalogue.Find(card.DefinitionId)?.Kind;
        if (before != true)
        {
            BumpTurn(state, actor, WatchFact5 + watched);
            if (kind is { } counted)
                BumpTurn(state, actor, $"{WatchFact5}{watched}:{counted}");
            if (watched == VCardWatchEvents.Lock && card is not null)
                BumpTurn(state, actor, LockedCardPrefix5 + card.Id.Value); // "may only be Locked once each turn"
            FireLater5(state, watched, actor, card);
        }

        var queue = Queue(state);
        var start = queue.Count;
        foreach (var owner in state.Players.Select(player => player.Id))
        {
            foreach (var watcher in ActiveWorld(state).Where(_ => owner == state.ActivePlayer).Concat(BoardInOrder(state, owner)).ToList())
            {
                var printedYou = YouOf(state, watcher);
                var world = watcher.Zone.Kind == ZoneKind.WorldZone;
                // A World's line resolves as its printed "you", as the actor ("a player ..., they"), or as the actor's opponent (Other).
                foreach (var mode in world ? new[] { 0, 1, 2 } : [0])
                {
                    var asActor = mode == 1;
                    Enqueue(state, watcher, VCardTrigger.Watch, mode switch { 1 => actor, 2 => OpponentOf(state, actor), _ => printedYou }, firstPlayed, ability =>
                    {
                        if (ability.Watch is not { } watch || watch.Event != watched || (before is { } timed && ability.Before != timed)
                            || (world && (mode == 2) != watch.Other)
                            || (world && !watch.Other && asActor != (watch.Who == VCardSide.Any)))
                            return false;
                        var side = watch.Who switch
                        {
                            VCardSide.You => actor == printedYou,
                            VCardSide.Opponent => actor != printedYou,
                            _ => true,
                        };
                        if (watch.OwnTurn && actor != state.ActivePlayer)
                            return false;
                        if (watch.Event == VCardWatchEvents.ThisMoved && card?.Id != watcher.Id)
                            return false;
                        if (!side || (watch.Kinds is not null && (kind is not { } printed || !watch.Kinds.Contains(printed))))
                            return false;
                        // "The first time ... a VT": the first such event of the actor this turn, counted by the kind it names.
                        if (watch.First && TurnCount(state, actor, watch.Kinds is [var only] ? $"{WatchFact5}{watched}:{only}" : WatchFact5 + watched) > (before == true ? 0 : 1))
                            return false;
                        // "After an adjacent VT evolves" (8.3.5): the event's VTuber is next to this card's own Backstage VTuber.
                        if (watch.NotThis && card?.Id == watcher.Id)
                            return false; // "another VT"
                        if (!WatchWithLock5(watch, card))
                            return false; // [final] "an Ally with Lock"
                        // A VTuber that left the board is judged at the spot it left (8.3.5; the Active Spot is adjacent to nothing).
                        if (watch.Adjacent && leftFrom is { Kind: var leftKind, Owner: var leftOwner, Slot: var leftSlot })
                        {
                            if (leftKind != ZoneKind.Backstage || ThisVt(state, watcher) is not { Zone: { Kind: ZoneKind.Backstage } spot }
                                || spot.Owner != leftOwner || Math.Abs(spot.Slot - leftSlot) != 1)
                                return false;
                        }
                        else if (watch.Adjacent && (card is null || ThisVt(state, watcher) is not { } own || !AdjacentVts(state, own).Any(vt => vt.Id == card.Id)))
                            return false;
                        // "(Max: 3 Crits per turn)": this card's ability triggers at most that often in one turn.
                        if (watch.MaxPerTurn is { } max)
                        {
                            var key = $"{WatchMaxPrefix5}{watcher.Id.Value}";
                            if (PassivesSilenced(state, watcher, ability) || TurnCount(state, printedYou, key) >= max)
                                return false;
                            BumpTurn(state, printedYou, key);
                        }

                        return true;
                    }, subject: card?.Id.Value ?? 0);
                }
            }
        }

        if (leftFrom is { } left)
        {
            for (var index = start; index < queue.Count; index++)
                queue[index].ThatSpot5 ??= SpotKey5(left); // "the board spot of that Revived VT"
        }

        if (rulesStep && start > 0 && queue.Count > start && queue[0].Kind != "ability")
        {
            var raised = queue.GetRange(start, queue.Count - start);
            queue.RemoveRange(start, raised.Count);
            queue.InsertRange(1, raised);
        }
    }

    /// <summary>Turn history key prefix of the triggers of one card's "(Max: N Crits per turn)" ability.</summary>
    private const string WatchMaxPrefix5 = "watch-max:";

    /// <summary>A card with Snap was played from hand and its Snap triggered (4.4.3.1): "Cards with Snap now have an additional effect".</summary>
    private void Snapped5(MatchState state, CardInstance card, VCardCard printed, PlayerId player, bool evolved, bool cancelled, bool first)
    {
        if (!evolved && !cancelled && printed.Kind is VCardCardKind.Vt or VCardCardKind.Mascot
            && EffectTypes.EffectTypeOf(printed) == VCardEffectType.Snap && !SnapBarred(state, card, player, VCardTrigger.OnPlay, printed.Id))
            RaiseWatch5(state, VCardWatchEvents.Snap, player, card, firstPlayed: first);
    }

    /// <summary>A token put on a VTuber by an effect: "After you Decay an Opp's VT", once per VTuber.</summary>
    private void Tokened5(MatchState state, PlayerId player, CardInstance card, string token, int amount = 1)
    {
        Applied5(state, player, token);
        // "If that VT was already Decayed": it had a Decay token before this one (8.1 Decay).
        if (token == VCardTokens.Decay && card.CounterTotal(VCardTokens.Decay) > amount)
            BumpTurn(state, player, AlreadyDecayedPrefix5 + card.Id.Value);
        if (token == VCardTokens.Decay && card.Controller != player)
            RaiseWatch5(state, VCardWatchEvents.Decay, player, card);
        else if (token is VCardTokens.Food or VCardTokens.Bless or VCardTokens.Bolster && card.Controller == player)
            RaiseWatch5(state, VCardWatchEvents.Buff, player, card);
    }

    /// <summary>
    /// An evolution (4.1.1.3b), asked once for its "When" abilities and once for the others: the ledger's "a VT evolved to a PL10 VT
    /// on your Backstage this turn" on the first call, and the evolve watchers on both.
    /// </summary>
    private void Evolved5(MatchState state, PlayerId player, CardInstance evolved, VCardCard printed, bool? before)
    {
        if (before != false && evolved.Zone.Kind == ZoneKind.Backstage)
            BumpTurn(state, player, EvolvedBackstagePrefix5 + printed.PowerLevel);
        RaiseWatch5(state, VCardWatchEvents.Evolve, player, evolved, before);
    }

    /// <summary>
    /// The limit the Active World's rule sets on a player's turn for one fact while its Tide gate holds (8.1 Low Tide: turns 1-3 of
    /// the round, High Tide: 4-6), or null.
    /// </summary>
    private int? WorldCap5(MatchState state, string fact)
    {
        var turnInRound = state.Player(state.ActivePlayer).Resources[TurnsTakenKey] + 1;
        int? cap = null;
        foreach (var world in ActiveWorld(state))
        {
            if (ReadingOf(ProgramIdOf(world)).Program is not { } program)
                continue;
            foreach (var line in program.With(VCardTrigger.Static).SelectMany(ability => ability.Lines))
            {
                var open = line.Gates.All(gate => gate.Kind switch
                {
                    VCardGateKind.LowTide => turnInRound <= 3,
                    VCardGateKind.HighTide => turnInRound >= 4,
                    _ => false,
                });
                foreach (var step in line.Steps.Where(step => open && step is { Kind: VCardInstructionKind.Standing, Token: VCardStanding.Rule } && step.Fact == fact))
                    cap = Math.Min(cap ?? int.MaxValue, step.Amount);
            }
        }

        return cap;
    }

    /// <summary>
    /// How instructions turn out for their "you": +1 for each that plainly helps (PL to your side, a draw, the opponent's deck milled),
    /// -1 for each that plainly harms, 0 for the rest (a choice of any VT spot, both players alike).
    /// </summary>
    private static int Worth5(IEnumerable<VCardInstruction> steps) => steps.Sum(step => step.Kind switch
    {
        VCardInstructionKind.PowerLevel when step.Target is { } target => Math.Sign(step.Amount) * target.Side switch
        {
            VCardSide.You => 1,
            VCardSide.Opponent => -1,
            _ => 0,
        },
        VCardInstructionKind.Draw => step.Side switch
        {
            VCardSide.You => 1,
            VCardSide.Opponent => -1,
            _ => 0,
        },
        VCardInstructionKind.Mill => step.Side == VCardSide.Opponent ? 1 : -1,
        _ => 0,
    });

    /// <summary>Turn history key prefix of a watched event ("the first time ... each turn").</summary>
    private const string WatchFact5 = "event:";

    /// <summary>A card Unlocked: "if your Opp. Unlocked a card ... on their last turn" and "After a VT Unlocks".</summary>
    private void Unlocked5(MatchState state, PlayerId actor, CardInstance card)
    {
        BumpTurn(state, actor, UnlockedFact5);
        if (IsVtSpot(card.Zone))
            RaiseWatch5(state, VCardWatchEvents.Unlock, actor, card, rulesStep: true);
    }

    /// <summary>
    /// "you may Crit:" (4.5.2.7): the flipping player decides whether to flip; a "no" triggers neither the success nor the fail
    /// instructions. The answer is kept in <see cref="VCardPendingEffect.CostStage"/> (the reader admits no cost beside it).
    /// </summary>
    private LineVerdict AskMayCrit5(MatchState state, VCardPendingEffect entry, VCardLine line, IEffectRuntime runtime, PlayerId flipper)
    {
        if (entry.CostStage == 3)
            return LineVerdict.Run;
        if (entry.CostStage == 0)
        {
            entry.CostStage = 1;
            var name = _catalogue.Require(entry.CardId).Name;
            // Best first for the asked player, as every VCard question (the bots answer the first option): "No" first only when
            // the flip can only cost them - a success that harms them, or nothing gained and a failure that harms them.
            var sign = flipper == YouOf(state, state.Cards.Get(new CardInstanceId(entry.Source))) ? 1 : -1;
            var success = sign * Worth5(line.Steps);
            var fail = sign * Worth5(line.OnFail ?? []);
            DecisionOption yes = new("yes", "Yes"), no = new("no", "No");
            Ask(state, entry, runtime, flipper, DecisionKind.YesNo, $"{name}: do you want to Crit for \"{line.Text}\"?",
                success < 0 || (success == 0 && fail < 0) ? [no, yes] : [yes, no], 1, 1);
            return LineVerdict.Wait;
        }

        var answer = TakeAnswer(entry);
        if (answer.Count == 0 || answer[0] != "yes")
            return LineVerdict.Skip;
        entry.CostStage = 3;
        return LineVerdict.Run;
    }
}
