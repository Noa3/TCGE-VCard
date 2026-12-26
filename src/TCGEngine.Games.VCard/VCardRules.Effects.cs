// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// The effect resolution queue (4.6.4) as match state, so a snapshot or a replay resumes in the middle of a
/// resolution - including a question that is still waiting for its answer.
/// </summary>
/// <remarks>
/// <b>Only identities and positions are stored, never a parsed effect.</b> A card's text is immutable and the reader
/// is deterministic, so the program is read again when the entry resumes; storing a parsed copy would be a second
/// version of the card that a snapshot would have to be taught (the same position other card-text modules take for their
/// pending triggers).
/// </remarks>
public sealed partial class VCardEffectContext : IPhaseContext
{
    /// <inheritdoc />
    public string Step => "vcard-effects";

    /// <inheritdoc />
    public bool IsAwaitingInput => Queue.Count > 0 && Queue[0].DecisionId != 0;

    /// <summary>The waiting effects, head first.</summary>
    public List<VCardPendingEffect> Queue { get; set; } = new();

    /// <summary>
    /// This turn's history the conditions read ("the first card you play", "if you played an Ally this turn"), keyed
    /// <c>&lt;player&gt;:&lt;what&gt;</c>. Kept here rather than in the players' resources, which every client shows and
    /// logs as a public number; cleared when a turn starts (6.2.1).
    /// </summary>
    public Dictionary<string, int> Turn { get; set; } = new(StringComparer.Ordinal);

    /// <summary>[rules hook] The Queue of 4.6.4 while it is open (<c>VCardRules.Timing.cs</c>); null otherwise.</summary>
    public VCardTiming? Timing { get; set; }

    /// <summary>The previous turn's history ("If your Opp. evolved a VT last turn"), kept when a turn starts.</summary>
    public Dictionary<string, int> LastTurn { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// [cards3] A window opened while an effect resolves (4.6.3.1: a Reinforcement answers an effect being triggered): the
    /// effect waits, paused, until it is resolved; null otherwise.
    /// </summary>
    public VCardTiming? Interrupt { get; set; }
}

/// <summary>One effect waiting in, or resolving at the head of, the queue.</summary>
public sealed partial class VCardPendingEffect
{
    /// <summary>[v1] A kept line that runs now (VCardRules.Effects.Triggers5.cs FireLater5).</summary>
    public bool FromLater5 { get; set; }

    /// <summary>[v1] The card the trigger named (<see cref="Subject"/> when queued): "the VT that evolved" after a mill moved Subject on.</summary>
    public long EventSubject5 { get; set; }

    /// <summary>[v1] The card an instruction of this line just Unlocked, returned or discarded ("That VT", VCardRules.Effects.Triggers5.cs).</summary>
    public long ThatCard5 { get; set; }

    /// <summary>[v1] The board spot "that spot" names: <c>owner:kind:slot</c>.</summary>
    public string? ThatSpot5 { get; set; }

    /// <summary>What kind of entry: <c>ability</c>, or a system step such as <c>after-combat-cleanup</c>.</summary>
    public string Kind { get; set; } = "ability";

    /// <summary>The card instance whose effect runs.</summary>
    public long Source { get; set; }

    /// <summary>The card identity whose printed program runs (an evolved VTuber runs its PL8's, 4.1.1.3g).</summary>
    public string CardId { get; set; } = string.Empty;

    /// <summary>"You" for this effect (8.3.3): the controller, or the active player for a World.</summary>
    public int Controller { get; set; }

    /// <summary>The ability's index in the program.</summary>
    public int Ability { get; set; }

    /// <summary>The next line to run.</summary>
    public int Line { get; set; }

    /// <summary>When set, only this one line runs (a delayed Grow/Havoc/Aftershock line).</summary>
    public bool SingleLine { get; set; }

    /// <summary>The next instruction within the line.</summary>
    public int Step { get; set; }

    /// <summary>The line's gates and condition were evaluated and held.</summary>
    public bool LineOpen { get; set; }

    /// <summary>The line runs its "On fail" instructions (a failed Crit).</summary>
    public bool Failed { get; set; }

    /// <summary>The last optional instruction was taken ("If you do", 4.5.2.7).</summary>
    public bool Did { get; set; }

    /// <summary>Repetitions of the current instruction already done ("twice", "for each ...").</summary>
    public int Done { get; set; }

    /// <summary>VTubers this effect changed so far - PL or a token, a Bolster's cancel not counted ("If this affected 2 or more VT's").</summary>
    public int Hits { get; set; }

    /// <summary>"Trigger Jolt on a VT you control": the gate this queued line runs as if it held.</summary>
    public string? ForcedGate { get; set; }

    /// <summary>Greed[X] (8.1): how often the paid effect triggers - the cards discarded for it, divided by X.</summary>
    public int Greed { get; set; }

    /// <summary>How often the current instruction runs ("for each ..." with a choice per repetition); 0 until known.</summary>
    public int Repeat { get; set; }

    /// <summary>The current optional instruction was accepted (4.5.2.7), so it is not asked again on resume.</summary>
    public bool Accepted { get; set; }

    /// <summary>Jolt (8.1): this card was the first one its controller played this turn.</summary>
    public bool FirstPlayed { get; set; }

    /// <summary>The open question, or 0.</summary>
    public long DecisionId { get; set; }

    /// <summary>The answer to the open question, once given.</summary>
    public List<string>? Answer { get; set; }

    /// <summary>"it" / "that VT": the card the event or the previous instruction named (a milled card, the Undertowed VT).</summary>
    public long Subject { get; set; }

    /// <summary>
    /// [cards3] The card whose play this effect answers or watches: a Reinforcement's answered item ("cancel its effect",
    /// "a copy of it"), a play Passive's played card ("to cancel theirs", "to cancel the Reinforcement"); 0 otherwise.
    /// </summary>
    public long Answered { get; set; }

    /// <summary>[cards3] The VTuber an Ally was attached to when the effect discarded that Ally ("this VT" after "discard this Ally").</summary>
    public long Host { get; set; }

    /// <summary>[cards3] Waiting for a window opened at its current instruction (the pump stops here, like at a question).</summary>
    public bool Paused { get; set; }

    /// <summary>[cards3] How far the current instruction's effect-event windows got: 0 none, 1 the one before it, 2 it ran, 3 the one after it.</summary>
    public int EventStage { get; set; }

    /// <summary>[cards3] A response stopped the current instruction's event ("stop them from moving").</summary>
    public bool Stopped { get; set; }

    /// <summary>[cards3] <see cref="Hits"/> before the current instruction ran (did it put a token on a VTuber?).</summary>
    public int EventHits { get; set; }

    /// <summary>[cards3] The Ally a "move an Ally" instruction chose, while it asks where it goes.</summary>
    public long MovingAlly { get; set; }

    /// <summary>[cards3] 1 while a window answers this line's Crit (<c>AfterCritWindow</c> reads the coins when it is gone).</summary>
    public int CritStage { get; set; }

    /// <summary>[cards3] A response made the line's Crit be attempted again (Swagger's Helmet).</summary>
    public bool Recrit { get; set; }

    /// <summary>[cards3] The window for this Snap or Echo triggering was offered.</summary>
    public bool TriggerOffered { get; set; }

    /// <summary>[cards3] For a response: the status the event applied and its spot key (a spot status), or null.</summary>
    public string? EventToken { get; set; }

    /// <summary>[cards3] For a response: how many tokens of <see cref="EventToken"/> the event applied.</summary>
    public int EventTokenCount { get; set; }

    public string? EventSpot { get; set; }

    /// <summary>[cards3] For a response: the program and ability of the Snap or Echo that triggered ("copy its effect").</summary>
    public string? EventProgram { get; set; }

    public int EventAbility { get; set; }

    /// <summary>Coins flipped, successes and fails of the last Crit(X) (8.1 Crit).</summary>
    public int CritCoins { get; set; }

    public int Successes { get; set; }

    public int Fails { get; set; }

    /// <summary>The count the last counting instruction produced ("for each Support you discarded", "for each Coin spent").</summary>
    public int Tally { get; set; }

    /// <summary>Revealed or looked-at cards still waiting for their place, top first.</summary>
    public List<long> Revealed { get; set; } = new();

    /// <summary>The player whose deck the revealed cards come from.</summary>
    public int RevealedOwner { get; set; }

    /// <summary>"If you removed a status effect affecting an Opp's VT": set by the removal before it.</summary>
    public bool RemovedOpponentStatus { get; set; }

    /// <summary>The cost of the current line (Fuel, Invoke): 0 not asked, 1 asked yes/no, 2 asked which Ally, 3 paid.</summary>
    public int CostStage { get; set; }

    /// <summary>For "Your Opp. chooses to either X or Y": the chosen alternative (-1 until chosen) and its next instruction.</summary>
    public int Alternative { get; set; } = -1;

    /// <summary>[choices5] The Greed triggers a <see cref="VCardInstructionKind.ChoicePerTrigger"/> has finished.</summary>
    public int Triggers5 { get; set; }

    public int AlternativeStep { get; set; }

    /// <summary>
    /// The keyword head before the current line triggered (its gates held, its cost was paid, its coin was flipped):
    /// the sentences that continue it run (<see cref="VCardLine.Continues"/>).
    /// </summary>
    public bool ScopeOpen { get; set; }

    /// <summary>That head was a Crit: a continuing sentence that does not read the flip runs on a success only.</summary>
    public bool ScopeCrit { get; set; }

    /// <summary>The line and step of the last instruction that ran (for "do the same").</summary>
    public int LastLine { get; set; } = -1;

    public int LastStep { get; set; } = -1;

    /// <summary>[choices5] "choose two": the alternatives picked, in printed order.</summary>
    public List<int> Picked { get; set; } = new();

    /// <summary>[choices5] The VTubers this effect's last swap moved ("1 of them", "both VT's that moved this way").</summary>
    public List<long> Moved { get; set; } = new();

    /// <summary>[choices5] Whether the last condition this effect read held ("Otherwise, ...").</summary>
    public bool ConditionHeld { get; set; }

    /// <summary>[choices5] The VTubers the effect's players chose ("Each player chooses one of their VT's. -2 PL to those VT's.").</summary>
    public List<long> Chosen { get; set; } = new();

    /// <summary>[choices5] The Backstage slot "that spot" names (-1: none chosen).</summary>
    public int ChosenSpot { get; set; } = -1;

    /// <summary>[choices5] The cards whose effects triggered this one (a triggered effect never triggers them again).</summary>
    public List<long> TriggeredBy { get; set; } = new();

    /// <summary>[choices5] "as if your Opp. has 1 Point": the Points Surge reads for this effect (0: the real ones).</summary>
    public int SurgePoints { get; set; }

    /// <summary>[choices5] The cards this effect discarded from a deck, in order ("the card you discarded", "discarded this way").</summary>
    public List<long> Milled { get; set; } = new();

    /// <summary>[final] The status discards this effect made, "{player}:vt:{card}" or "{player}:spot:{active|slot}", raised once it has resolved.</summary>
    public List<string> StatusDiscarded5 { get; set; } = new();

    /// <summary>[choices5] The card this effect searched out last ("that World"); 0: none.</summary>
    public long Found { get; set; }

    /// <summary>[choices5] The World this effect discarded ("the discarded World"); 0: none.</summary>
    public long DiscardedWorld { get; set; }

    /// <summary>[choices5] The spot "the VT on that spot" names after a token was removed from it (<c>owner:active</c>,
    /// <c>owner:backstage:slot</c>).</summary>
    public string? TokenSpot { get; set; }

    /// <summary>[choices5] "Move all Decay tokens on one of your Opp's VT's to one on ...": the VTuber picked first (0: none yet).</summary>
    public long MoveFrom { get; set; }

    /// <summary>[choices5] The pair of VTubers a swap of this effect chose and has not carried out yet (waiting for its move window).</summary>
    public List<long> SwapPair { get; set; } = new();

    /// <summary>[choices5] "swap ... all VT's you control once": the VTubers that took part in a swap of this effect; the player said "done".</summary>
    public List<long> SwappedOnce { get; set; } = new();

    public bool SwapFinished { get; set; }

    /// <summary>[choices5] "each VT you discarded an Ally from", "the VT's those Exalt tokens were removed from" (one entry per token),
    /// "each VT you targeted this way": the VTubers this effect's earlier instruction touched, in order.</summary>
    public List<long> Touched5 { get; set; } = new();

    /// <summary>[choices5] "For each VT you targeted this way, you may Crit": how many of <see cref="Touched5"/> are done.</summary>
    public int TouchedDone5 { get; set; }

    /// <summary>[final7] WIP's retry question about a failed Crit: 0 none, 1 the yes/no question, 2 the VTuber choice for its price.</summary>
    public int CritRetry7 { get; set; }

    /// <summary>[final7] Which Crit flip asked the retry question (the site that has to resume it).</summary>
    public int CritRetrySite7 { get; set; }

    /// <summary>[final7] For a Crit flipped once per VTuber: the card of the VTuber whose Crit asked.</summary>
    public long CritRetryVt7 { get; set; }

    /// <summary>[final7] How the retried Crit came out, kept while the price's VTuber is chosen.</summary>
    public bool CritRetrySuccess7 { get; set; }
}

public sealed partial class VCardRules
{
    // ------------------------------------------------------------------------------------------ data

    /// <summary>The ability id of the Lock turn action (6.2.2.2g) on an <see cref="ActivateAbilityAction"/>.</summary>
    public const string LockAbilityId = "vcard:lock";

    /// <summary>Keyword tags the view carries on a card (client contract, see <see cref="GetCardKeywordsForView"/>).</summary>
    public const string EffectTypeTagPrefix = "vcard:effect:";
    public const string SubtypeTagPrefix = "vcard:subtype:";
    public const string SupportedTag = "vcard:effect-supported";
    public const string RefusedTagPrefix = "vcard:effect-refused:";
    public const string LockedTag = "vcard:locked";

    private const string PlayedThisTurnKey = "played";
    private const string PlayedKindPrefix = "played:";
    private const string EvolvedPrefix = "evolved:";
    private const string DelayedKind = "vcard:effect";

    private static readonly Lazy<VCardEffectTypes> SharedTypes = new(VCardEffectTypes.Load);

    private VCardEffectTypes? _effectTypes;
    private VCardEffectReader? _reader;
    private readonly Dictionary<string, VCardReading> _readings = new(StringComparer.Ordinal);
    private DecisionValidation _lastDecision = DecisionValidation.Ok;

    /// <summary>Set while an evolution moves the lower form away: that card is not "discarded" (4.1.1.3).</summary>
    private bool _evolving;

    /// <summary>Set while setup deals the opening hands (6.1.1.4a): their Erupts wait for the end of setup (8.1).</summary>
    private bool _dealing;

    /// <summary>Set while static effects are summed: a condition that reads a Power Level then reads it without them.</summary>
    private bool _inStatics;

    /// <summary>The printed labels this ruleset reads Effect Types from.</summary>
    public VCardEffectTypes EffectTypes
    {
        get
        {
            if (_effectTypes is null)
            {
                var types = SharedTypes.Value;
                types.RequireMatches(_catalogue);
                _effectTypes = types;
            }

            return _effectTypes;
        }
    }

    /// <summary>The reader's verdict on one card (cached per identity).</summary>
    public VCardReading ReadingOf(string cardId)
    {
        if (_readings.TryGetValue(cardId, out var reading))
            return reading;

        _reader ??= new VCardEffectReader(EffectTypes);
        reading = _reader.Read(_catalogue.Require(cardId));
        _readings[cardId] = reading;
        return reading;
    }

    /// <inheritdoc />
    public DecisionValidation LastDecisionResult => _lastDecision;

    /// <inheritdoc />
    public IPhaseContext? ParsePhaseContext(string json) => JsonSerializer.Deserialize<VCardEffectContext>(json);

    private static VCardEffectContext? Effects(MatchState state) => state.PhaseContext as VCardEffectContext;

    private static bool EffectsPending(MatchState state) => Effects(state) is { Queue.Count: > 0 };

    /// <summary>The identity whose program a card on the board runs: an evolved VTuber keeps its PL8's (4.1.1.3g).</summary>
    /// <remarks>[cards3] A card played as a copy of another (Doppelganger, 4.6.1) runs the copied card's program.</remarks>
    private string ProgramIdOf(CardInstance card)
    {
        if (CopiedId(card) is { } copied)
            return copied;
        var printed = _catalogue.Require(card.DefinitionId);
        var current = printed;
        while (current is { Kind: VCardCardKind.Vt, PowerLevel: > 8, EvolvesFrom: { } lower })
            current = _catalogue.Require(lower);
        return current.Id;
    }

    /// <summary>
    /// Rule 4.4.2.7: only a card that has Lock can be Locked. A VTuber or Mascot by its label (an evolved VTuber by
    /// its PL8's, 4.1.1.3g), an Ally by a "Lock:" section in its text (4.1.3.5b).
    /// </summary>
    private bool HasLock(CardInstance card)
    {
        var printed = _catalogue.Require(ProgramIdOf(card));
        return printed.Kind switch
        {
            VCardCardKind.Vt or VCardCardKind.Mascot => EffectTypes.EffectTypeOf(printed) == VCardEffectType.Lock,
            VCardCardKind.Support => EffectTypes.SubtypeOf(printed) == VCardSupportSubtype.Ally
                                     && printed.Text is { } text && text.Contains("Lock:", StringComparison.Ordinal),
            _ => false,
        };
    }

    /// <summary>The zones that hold cards a player controls on the board (8.3.2.1).</summary>
    private static IEnumerable<ZoneId> BoardZones(PlayerId player)
    {
        yield return ActiveSpot(player);
        for (var slot = 0; slot < BackstageSlots; slot++)
            yield return BackstageSlot(player, slot);
        yield return MascotSpot(player);
        yield return AttachedZone(player);
    }

    private static ZoneId AttachedZone(PlayerId player) => ZoneId.OfSlot(ZoneKind.AttachedSupport, player, ActiveSpotSlot);

    private static bool IsVtSpot(ZoneId zone) => zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage;

    // ------------------------------------------------------------------------------------------ view contract

    /// <inheritdoc />
    /// <remarks>
    /// <para><b>Client contract - what a client reads to present effects:</b></para>
    /// <list type="bullet">
    /// <item><c>CardView.Keywords</c> (this hook): <c>vcard:effect:Snap|Lock|Passive|Echo</c> (the Effect Type the
    /// card triggers by; an evolved VTuber shows its PL8's, 4.1.1.3g), <c>vcard:subtype:Boost|Ally|Reinforcement</c>
    /// for Supports, <c>vcard:effect-supported</c> when the printed effect runs, or
    /// <c>vcard:effect-refused:&lt;reason&gt;</c> (<see cref="VCardRefusal"/> codes) when it does not, and
    /// <c>vcard:locked</c> while the card is Locked.</item>
    /// <item><c>CardView.IsTapped</c>: Locked (4.4.2.3 "rotated 90 degrees"), so a client that rotates tapped cards
    /// already shows it. Unlocked cards with Lock are offered the turn action as an <c>ActivateAbilityAction</c>
    /// with ability id <see cref="LockAbilityId"/> in <c>LegalActions</c>.</item>
    /// <item><c>CardView.Counters</c>: tokens on a VTuber - <see cref="VCardTokens.PowerLevel"/> (signed),
    /// Food, Bless, Bolster, Decay, Exalt, Submerge (<see cref="VCardTokens"/>).</item>
    /// <item><c>PlayerViewEntry.Resources</c>: <c>vcard:mana</c>, <c>vcard:coins</c>, and spot tokens keyed
    /// <c>vcard:burn:active</c> / <c>vcard:burn:backstage:&lt;slot&gt;</c> / <c>vcard:fracture:...</c>
    /// (<see cref="VCardTokens.SpotKey"/>).</item>
    /// <item><c>PlayerView.PendingDecisions</c>: every question an effect asks (target, board spot, yes/no, cards
    /// from hand, deck, discard pile or the revealed cards, a number of Coins, an alternative, top or bottom), with
    /// an English prompt naming the card and quoting the printed instruction.</item>
    /// <item><c>CardView.Power</c>: the Power Level combat would compare, counters, statuses, Allies, Worlds and
    /// passive effects included (<see cref="GetCardStatsForView"/>); it can be negative (4.2.0.3).</item>
    /// </list>
    /// </remarks>
    public IReadOnlyList<string>? GetCardKeywordsForView(MatchState state, CardInstance card)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(card);

        if (_catalogue.Find(card.DefinitionId) is not { } printed)
            return null;

        var programCard = card.Zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage
            ? _catalogue.Require(ProgramIdOf(card))
            : printed;

        var tags = new List<string>();
        if (EffectTypes.EffectTypeOf(programCard) is { } type)
            tags.Add(EffectTypeTagPrefix + type);
        if (EffectTypes.SubtypeOf(programCard) is { } subtype)
            tags.Add(SubtypeTagPrefix + subtype);

        // A card whose printed text is an effect (or still awaits its review) says whether that effect runs; a reviewed
        // flavour text carries no such tag, like every other flavour text.
        if (EffectTypes.TextKindOf(programCard) is VCardTextKind.Rule or VCardTextKind.MaybeRule)
        {
            var reading = ReadingOf(programCard.Id);
            tags.Add(reading.Supported ? SupportedTag : RefusedTagPrefix + reading.Reason);
        }

        if (card.IsTapped)
            tags.Add(LockedTag);
        if (card.IsFaceDown)
            tags.Add(FaceDownTag); // [rules hook] 6.1.1.5a: the owner's view of a face-down VTuber (VCardRules.Setup.cs)
        return tags;
    }

    // ------------------------------------------------------------------------------------------ Lock (6.2.2.2g)

    private IEnumerable<LegalAction> LockOffers(MatchState state, PlayerId player)
    {
        foreach (var zone in ControlledZones(state, player)) // [choices5] 4.4.2.5: Allies on Backstage VTubers too
        {
            foreach (var id in state.Zone(zone).Order)
            {
                var card = state.Cards.Get(id);
                if (card.IsTapped || !HasLock(card) || LockBarred(state, player, card)) // [cards3] a Lock an effect stopped
                    continue;

                var name = state.Cards.GetDefinition(id).Name;
                var supported = ReadingOf(ProgramIdOf(card)).Supported;
                yield return new LegalAction(
                    new ActivateAbilityAction { Card = id, AbilityId = LockAbilityId, Player = player },
                    supported ? $"Lock {name}" : $"Lock {name} (its effect is not supported yet)",
                    name);
            }
        }
    }

    private ActionResult ValidateLock(MatchState state, ActivateAbilityAction action)
    {
        if (!string.Equals(action.AbilityId, LockAbilityId, StringComparison.Ordinal))
            return ActionResult.Rejected($"VCard has no ability '{action.AbilityId}'.");
        if (action.Player != state.ActivePlayer)
            return ActionResult.Rejected("Only the active player may Lock a card (6.2.2.2g).");
        if (state.Phase != PhaseMain)
            return ActionResult.Rejected("Rule 4.4.2.5: cards are Locked in the Main Phase.");
        if (state.Cards.TryGet(action.Card) is not { } card || !ControlledZones(state, action.Player).Contains(card.Zone)) // [choices5]
            return ActionResult.Rejected("Only a card you control on the board can be Locked (4.4.2.5).");
        if (!HasLock(card))
            return ActionResult.Rejected("Rule 4.4.2.7: a card that does not have Lock cannot be Locked.");
        if (card.IsTapped)
            return ActionResult.Rejected("Rule 4.4.2.5: only an Unlocked card can be Locked.");
        if (LockBarred(state, action.Player, card))
            return ActionResult.Rejected("An effect stopped this card's Lock: it cannot be Locked this turn.");
        return ActionResult.AcceptedResult;
    }

    /// <summary>Rule 4.4.2.3-4: the card is rotated (Locked) and its Lock effect triggers.</summary>
    private void ExecuteLock(MatchState state, ActivateAbilityAction action, IEffectRuntime runtime)
    {
        var card = state.Cards.Get(action.Card);
        card.IsTapped = true;
        RecordLock(state, action.Player, card);
        runtime.Log($"{state.Cards.GetDefinition(card.Id).Name} is Locked.");
        RaiseWatch5(state, VCardWatchEvents.Lock, action.Player, card, before: true); // [v1] "When you Lock ..." first (4.6.6.2)
        Enqueue(state, card, VCardTrigger.OnLock, action.Player, firstPlayed: false);
        RaiseWatch5(state, VCardWatchEvents.Lock, action.Player, card, before: false); // [v1] "After you Lock ..." (4.6.6.3)
        Pump(state, runtime);
    }

    // ------------------------------------------------------------------------------------------ triggers

    /// <summary>Queues the abilities of one card with one trigger, when its program is supported.</summary>
    private void Enqueue(MatchState state, CardInstance card, VCardTrigger trigger, PlayerId controller, bool firstPlayed,
        Func<VCardAbility, bool>? filter = null, long subject = 0, string? programId = null, long answered = 0)
    {
        programId ??= ProgramIdOf(card);
        var reading = ReadingOf(programId);
        if (reading.Program is not { } program)
            return;

        for (var index = 0; index < program.Abilities.Count; index++)
        {
            var ability = program.Abilities[index];
            if (ability.Trigger != trigger || (filter is not null && !filter(ability)))
                continue;
            // [cards3] Havoc turn-long restrictions: "Your Opp's Passives do not trigger their effects this turn".
            if (PassivesSilenced(state, card, ability))
                continue;

            Queue(state).Add(new VCardPendingEffect
            {
                Source = card.Id.Value,
                CardId = programId,
                Controller = controller.Value,
                Ability = index,
                FirstPlayed = firstPlayed,
                Subject = subject,
                EventSubject5 = subject, // [v1]
                Answered = answered,
            });
            Queued5(state, card, trigger, controller); // [v1] "The first time you trigger an Erupt each turn"
            BloomQueued5(state, card, trigger, index, controller); // [choices5] "If you triggered a Bloom this turn"
        }
    }

    private static List<VCardPendingEffect> Queue(MatchState state)
    {
        if (state.PhaseContext is not VCardEffectContext context)
        {
            context = new VCardEffectContext();
            state.PhaseContext = context;
        }

        return context.Queue;
    }

    /// <summary>"You" on a card (8.3.3): its controller, or on a World the active player (8.3.3.3).</summary>
    private PlayerId YouOf(MatchState state, CardInstance card) =>
        card.Zone.Kind == ZoneKind.WorldZone ? state.ActivePlayer : card.Controller;

    /// <summary>Every card on the board, in the order 7.4.2.2 resolves them for one player.</summary>
    private IEnumerable<CardInstance> BoardInOrder(MatchState state, PlayerId player)
    {
        foreach (var zone in new[] { MascotSpot(player), ActiveSpot(player) }
                     .Concat(Enumerable.Range(0, BackstageSlots).Select(slot => BackstageSlot(player, slot)))
                     .Concat(AttachmentZones(state, player))) // [rules hook] G14: every spot's attachments (VCardRules.Board.cs)
        {
            foreach (var id in state.Zone(zone).Order)
            {
                // [rules hook] a face-down VTuber has not been played yet: its effects wait for its reveal (6.1.1.6b).
                if (state.Cards.Get(id) is { IsFaceDown: false } card)
                    yield return card;
            }
        }
    }

    private IEnumerable<CardInstance> ActiveWorld(MatchState state) => state.Zone(WorldSpot).Order.Select(state.Cards.Get);

    /// <summary>Called after a card was played from hand and placed: Snap/Echo/Boost and the Passive play triggers.</summary>
    /// <param name="by">[rules hook] The player who played it when that is not the active player (a Reinforcement played
    /// in response, 4.6.4.4) - and who reveals it in the Reveal Phase (6.1.1.6b).</param>
    /// <param name="subject">[rules hook] "that VT" for the card's own effect (a Reinforcement answering a Lock).</param>
    private void OnCardPlayed(MatchState state, CardInstance card, VCardCard printed, IEffectRuntime runtime, bool evolved,
        int fromLevel = 0, PlayerId? by = null, long subject = 0, long answered = 0, bool cancelled = false)
    {
        var player = by ?? state.ActivePlayer;
        RecordPlay5(state, card, printed, player, evolved, cancelled); // [v1] the turn ledger (VCardRules.Effects.Triggers5.cs)
        BumpTurn(state, player, PlayedThisTurnKey);
        BumpTurn(state, player, PlayedKindPrefix + printed.Kind);
        if (EffectTypes.SubtypeOf(printed) is { } subtype)
            BumpTurn(state, player, PlayedKindPrefix + subtype);
        var first = TurnCount(state, player, PlayedThisTurnKey) == 1;

        // [cards3] 8.3.4.2: a cancelled card still counts as played - the history above and the play Passives of both sides
        // below - but its own effect does not trigger and it was discarded when it was cancelled.
        if (cancelled)
        {
            QueuePlayTriggers(state, card, printed, before: true, player);
            QueuePlayTriggers(state, card, printed, before: false, player);
            PlayEvent5(state, card, printed, player); // [v1] a cancelled card still counts as played (8.3.4.2)
            Pump(state, runtime);
            return;
        }

        // An evolution (4.1.1.3b): Bloom (8.1) and the evolve Passives of both sides, the evolved VTuber as subject.
        // [rules hook] 4.6.6.2: the "When" ones resolve before the evolution has finished - its draw of 4.1.1.5b/4.1.1.6b
        // (QueueEvolutionDraw, VCardRules.Setup.cs) - and the others after it.
        if (evolved)
            QueueEvolveTriggers(state, card, printed, before: true);

        // 4.6.6.2: "When" Passives of other cards resolve before the played card's own effect.
        QueuePlayTriggers(state, card, printed, before: true, player);

        // 4.4.3.1 / 4.4.4.1 / 4.1.3.4a: Snap, Echo and Boosts trigger when played from hand. An evolution is played
        // too, but a PL9/PL10 prints flavour text (4.1.1.5c) and keeps its PL8's effect (4.1.1.3g) without
        // playing it again.
        if (!evolved && SnapBarred(state, card, player, VCardTrigger.OnPlay, ProgramIdOf(card)))
            runtime.Log($"{printed.Name}'s Snap does not trigger."); // [cards3] Havoc: "Your Opp. cannot trigger Snaps this turn"
        else if (!evolved)
            Enqueue(state, card, VCardTrigger.OnPlay, player, first, subject: subject, answered: answered);
        else
            QueueEvolutionDraw(state, player, fromLevel, card.Id.Value);
        Snapped5(state, card, printed, player, evolved, cancelled: false, first); // [v1] "Cards with Snap now have an additional effect"

        if (evolved)
            QueueEvolveTriggers(state, card, printed, before: false);

        // 4.6.6.3/4.6.6.4: "After" Passives resolve after it.
        QueuePlayTriggers(state, card, printed, before: false, player);
        Played5(state, runtime, card, printed, player); // [v1] "The first time a player attaches an Ally" (8.2.3.3)

        if (printed.Kind == VCardCardKind.Support && EffectTypes.SubtypeOf(printed) is VCardSupportSubtype.Boost or VCardSupportSubtype.Reinforcement
            && ReadingOf(printed.Id).Supported)
        {
            // 4.1.3.4c: once its effect resolved, a Boost is discarded. A refused Boost stays attached as before,
            // because a refused card still plays as it did (placed, counted, no effect). [rules hook] So is a
            // Reinforcement that resolved from the Queue (4.1.3.6; only a supported one is ever played).
            Queue(state).Add(new VCardPendingEffect { Kind = "discard-boost", Source = card.Id.Value, Controller = player.Value });
        }

        Pump(state, runtime);
    }

    private void QueuePlayTriggers(MatchState state, CardInstance played, VCardCard printed, bool before, PlayerId? by = null)
    {
        foreach (var owner in state.Players.Select(p => p.Id))
        {
            var mine = owner == (by ?? state.ActivePlayer); // [rules hook] the player who played it (a response, a reveal)
            foreach (var card in BoardInOrder(state, owner).Concat(ActiveWorld(state))) // [v1] a World also for the other player
            {
                if (card.Id == played.Id)
                    continue;
                var trigger = mine ? VCardTrigger.YouPlay : VCardTrigger.OpponentPlays;
                // [v1] A World's play head reads only "a player plays a Mascot" (VCardEffectReader.Triggers5.cs): the active player's
                // play, the World's "you" (8.3.3.3).
                // [v1] "When your Opp. plays an Ally" on a World: the other player resolves it (the lead's reading, r1223).
                var world = card.Zone.Kind == ZoneKind.WorldZone;
                if (world && mine && printed.Kind != VCardCardKind.Mascot)
                    continue;
                var subtype = EffectTypes.SubtypeOf(printed);
                Enqueue(state, card, trigger, world ? mine ? by ?? state.ActivePlayer : owner : card.Controller, firstPlayed: false,
                    ability => ability.Before == before && ability.EventKind == printed.Kind
                               && (ability.EventSubtype is null || ability.EventSubtype == subtype),
                    answered: played.Id.Value); // [cards3] "to cancel theirs": the played card
            }
        }
    }

    /// <summary>
    /// An evolution happened: the turn history records its level ("If you evolved a VT to a PL10 VT this turn"),
    /// Bloom (8.1) triggers on the evolved VTuber and Allies attached to it with "When this VT evolves", and the
    /// evolve Passives of both players trigger with the evolved VTuber as "that VT".
    /// </summary>
    private void QueueEvolveTriggers(MatchState state, CardInstance evolved, VCardCard printed, bool? before = null)
    {
        var player = state.ActivePlayer;
        // [rules hook] 4.6.6: an evolution asks its "When" abilities (before = true) and then its "After" ones (false);
        // the turn history counts it once, on the first call.
        if (before != false)
        {
            BumpTurn(state, player, EvolvedPrefix + printed.PowerLevel);
            BumpTurn(state, player, EvolvedAnyFact);
            if (evolved.Zone.Kind == ZoneKind.ActiveSpot)
                BumpTurn(state, player, EvolvedActiveFact);
        }
        var subject = evolved.Id.Value;

        // [rules hook] 4.6.6: with before set, only the "When" (true) or the "After" (false) abilities.
        bool Timed(VCardAbility ability) => before is null || ability.Before == before;

        Enqueue(state, evolved, VCardTrigger.OnEvolve, player, firstPlayed: false, Timed, subject: subject);
        Evolved5(state, player, evolved, printed, before); // [v1] "After a player evolves a VT", "an adjacent VT", the ledger
        EvolvedCard5(state, player, evolved, before); // [choices5] the card that evolved, for "return that card" 
        if (IsVtSpot(evolved.Zone)) // [rules hook] G14: the evolved VTuber's own attachments, Active or Backstage
        {
            foreach (var ally in ZoneCards(state, AttachmentsOf(evolved.Zone)).Select(state.Cards.Get).ToList())
                Enqueue(state, ally, VCardTrigger.OnEvolve, player, firstPlayed: false, Timed, subject: subject);
        }

        // "The first time you evolve a VT [to a PL9 VT] each turn": only while this is that turn's first one. [merge fix] An
        // evolution queues its triggers twice since rules 10 (the "When" ones, then the "After" ones, 4.6.6); a head without
        // "When" is an "After" effect (4.6.6.4) and is queued once, by the second call - the history above counts it once.
        foreach (var card in BoardInOrder(state, player).ToList())
        {
            Enqueue(state, card, VCardTrigger.YouEvolveFirst, card.Controller, firstPlayed: false,
                ability => Timed(ability) && (ability.EventLevel is null
                    ? TurnCount(state, player, EvolvedAnyFact) == 1
                    : ability.EventLevel == printed.PowerLevel && TurnCount(state, player, EvolvedPrefix + printed.PowerLevel) == 1),
                subject: subject);
        }

        foreach (var owner in state.Players.Select(p => p.Id))
        {
            var trigger = owner == player ? VCardTrigger.YouEvolve : VCardTrigger.OpponentEvolves;
            foreach (var card in BoardInOrder(state, owner).ToList())
            {
                Enqueue(state, card, trigger, card.Controller, firstPlayed: false,
                    ability => Timed(ability) && (ability.EventLevel is null || ability.EventLevel == printed.PowerLevel), subject: subject);
            }
        }
    }

    /// <summary>Rule 6.2.1: a new turn starts - this turn's history resets, Grow/Havoc fire, Start-of-Turn Passives.</summary>
    private void OnTurnStarted(MatchState state, IEffectRuntime runtime)
    {
        if (Effects(state) is { } context)
        {
            context.LastTurn = new Dictionary<string, int>(context.Turn, StringComparer.Ordinal);
            context.Turn.Clear();
            // The context stays while it carries last turn's history or an open Queue ([rules hook]).
            if (context.Queue.Count == 0 && context.LastTurn.Count == 0 && context.Timing is null && !context.HoldsLedger5)
                state.PhaseContext = null;
        }

        QueueDelayed(state, PhaseStartOfTurn);
        BeginTurn5(state); // [v1] standing effects that bind this turn (VCardRules.Effects.Triggers5.cs)
        // On a World "you" is the Active Player (8.3.3.3): its start-of-turn effect is every player's.
        foreach (var world in ActiveWorld(state))
            Enqueue(state, world, VCardTrigger.StartOfYourTurn, state.ActivePlayer, firstPlayed: false);
        foreach (var card in BoardInOrder(state, state.ActivePlayer))
            Enqueue(state, card, VCardTrigger.StartOfYourTurn, card.Controller, firstPlayed: false);
        Pump(state, runtime);
    }

    /// <summary>Rule 6.2.3: the End of Turn Phase begins - Aftershock first (8.1), then End-of-Turn Passives.</summary>
    private void OnTurnEndBegins(MatchState state, IEffectRuntime runtime)
    {
        QueueDelayed(state, PhaseTurnEnd);
        foreach (var world in ActiveWorld(state))
            Enqueue(state, world, VCardTrigger.EndOfYourTurn, state.ActivePlayer, firstPlayed: false);
        foreach (var card in BoardInOrder(state, state.ActivePlayer))
            Enqueue(state, card, VCardTrigger.EndOfYourTurn, card.Controller, firstPlayed: false);
        RaiseWatch5(state, VCardWatchEvents.TurnEnd, state.ActivePlayer, null); // [v1] "At the end of your Opp's turn"
        Pump(state, runtime);
    }

    /// <summary>Rule 8.3.14.3: unspent Mana is lost at the end of the turn it was Generated on.</summary>
    private static void OnTurnEnded(MatchState state)
    {
        EndTurn5(state); // [v1] the finished turn's facts are kept as its player's last turn
        foreach (var player in state.Players)
            player.Resources.Set(VCardTokens.Mana, 0);
    }

    /// <summary>
    /// Rule 7.4: the After Combat Phase. It begins with the player who won combat (7.4.0.1); the four After Combat
    /// Procedures alternate step by step between the players in that order (7.4.1.1 discard the Active VTuber and
    /// everything attached to it, 7.4.1.2 move a Backstage VTuber up, 7.4.1.3 Unlock, 7.4.1.4 discard down to seven);
    /// then each player's After Combat Effects Phase runs in the order of 7.4.2.2 (Debuffs - Decay -, the Active
    /// World, the Active Mascot, the Active VTuber, the Backstage left to right, Allies after their VTuber, then Echo
    /// effects), the winner first (7.4.2.1, 7.4.2.4); at its end Food and Coins are discarded (8.1 Feed, Coin Pile).
    /// </summary>
    /// <remarks>
    /// A complete tie (7.3.1.8b) first discards every Ally, Buff and Status Effect from both Active VTuber, and the
    /// procedures then skip 7.4.1.1. Every step is a queue entry, so a question in one (which Backstage VTuber moves
    /// up, which cards go to the discard) pauses the phase where the rule asks it, and a snapshot resumes there.
    /// </remarks>
    private void OnAfterCombat(MatchState state, PlayerId? winner, IEffectRuntime runtime)
    {
        RecordCombat5(state, winner); // [v1] "If you lost the previous combat"
        var order = state.TurnOrder.ToList();
        if (winner is { } first && order.Remove(first))
            order.Insert(0, first);

        var completeTie = winner is null;
        if (completeTie)
        {
            foreach (var player in order)
                CompleteTieCleanup(state, player, runtime);
        }

        // "If this is on your Backstage when you win combat": the winner's effects, before the After Combat steps.
        if (winner is { } won)
        {
            foreach (var card in BoardInOrder(state, won).ToList())
                Enqueue(state, card, VCardTrigger.YouWinCombat, card.Controller, firstPlayed: false);
        }

        var queue = Queue(state);
        foreach (var step in new[] { "ac-discard-active", "ac-move-up", "ac-unlock", "ac-hand-limit" })
        {
            if (completeTie && step == "ac-discard-active")
                continue;
            foreach (var player in order)
                queue.Add(new VCardPendingEffect { Kind = step, Controller = player.Value });
        }

        foreach (var player in order)
            queue.Add(new VCardPendingEffect { Kind = "ac-effects", Controller = player.Value });

        queue.Add(new VCardPendingEffect { Kind = "after-combat-cleanup" });
        Pump(state, runtime);
    }

    /// <summary>Rule 7.3.1.8b: on a complete tie, Allies, Buffs and Status Effects leave the Active VTubers.</summary>
    private void CompleteTieCleanup(MatchState state, PlayerId player, IEffectRuntime runtime)
    {
        foreach (var id in state.Zone(AttachedZone(player)).Order.ToList())
            runtime.MoveCard(id, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(id).Owner));

        if (ActiveInstance(state, player) is { } active)
        {
            if (active.CounterTotal(VCardTokens.Bolster) > 0)
                RaiseWatch5(state, VCardWatchEvents.BolsterDiscarded, active.Controller, active); // [v1]
            if (active.CounterTotal(VCardTokens.Food) > 0)
                RaiseWatch5(state, VCardWatchEvents.FoodDiscarded, active.Controller, active); // [v1] "After you discard Food"
            active.Counters.RemoveAll(counter => counter.Type is VCardTokens.Food or VCardTokens.Bless or VCardTokens.Bolster
                || VCardTokens.VtStatuses.Contains(counter.Type));
        }
    }

    /// <summary>One After Combat step for one player. True when finished, false while it waits for an answer.</summary>
    private bool AfterCombatStep(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime)
    {
        var player = new PlayerId(entry.Controller);
        switch (entry.Kind)
        {
            case "ac-discard-active":
                if (!AllyReturned5(state, entry, runtime, player)) // [choices5] "return an attached Ally to your hand instead"
                    return false;
                // 7.4.1.1: the Active VTuber and all attached Allies (and with them every token and counter on it).
                foreach (var id in state.Zone(AttachedZone(player)).Order.ToList())
                    runtime.MoveCard(id, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(id).Owner));
                foreach (var id in state.Zone(ActiveSpot(player)).Order.ToList())
                    runtime.MoveCard(id, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(id).Owner));
                return true;

            case "ac-move-up":
            {
                // 7.4.1.2 (and 1.1.0.5): a Backstage VTuber moves into an empty Active Spot; the player picks which.
                if (state.Zone(ActiveSpot(player)).Count > 0)
                    return true;
                var backstage = Enumerable.Range(0, BackstageSlots)
                    .SelectMany(slot => state.Zone(BackstageSlot(player, slot)).Order).Select(state.Cards.Get)
                    .OrderByDescending(card => BackstagePowerLevelOf(state, ActiveMascot(state, player), card))
                    .ThenBy(card => card.Zone.Slot)
                    .ToList();
                if (backstage.Count == 0)
                    return true;

                void MoveUp(CardInstance card) => MoveVt(state, runtime, card, ActiveSpot(player));

                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry);
                    MoveUp(backstage.FirstOrDefault(card => answer.Contains($"card:{card.Id.Value}")) ?? backstage[0]);
                    return true;
                }

                if (backstage.Count == 1)
                {
                    MoveUp(backstage[0]);
                    return true;
                }

                var options = backstage.Select(card => new DecisionOption($"card:{card.Id.Value}", CardLabel(state, card), card.Id)).ToList();
                Ask(state, entry, runtime, player, DecisionKind.ChooseTarget,
                    "After combat: choose the Backstage VT that moves to your Active Spot (7.4.1.2).", options, 1, 1);
                return false;
            }

            case "ac-unlock":
                // 7.4.1.3 and 4.4.2.6: the player's Locked cards Unlock.
                foreach (var card in BoardInOrder(state, player).ToList())
                {
                    var was = card.IsTapped;
                    card.IsTapped = false;
                    if (was)
                        Unlocked5(state, player, card); // [v1] "After a VT Unlocks"
                }
                return true;

            case "ac-hand-limit":
            {
                // 7.4.1.4: more than seven cards in hand - the player discards down to seven.
                var hand = state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.Select(state.Cards.Get).ToList();
                var excess = hand.Count - HandLimit;
                if (excess <= 0)
                    return true;

                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry);
                    var chosen = hand.Where(card => answer.Contains($"card:{card.Id.Value}")).Take(excess).ToList();
                    foreach (var card in chosen.Concat(hand.Except(chosen).Take(excess - chosen.Count)))
                        runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Graveyard, card.Owner));
                    return true;
                }

                var options = hand.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList();
                var prompt = excess == 1
                    ? "After combat: choose a card to discard down to 7 cards in hand (7.4.1.4)."
                    : $"After combat: choose {excess} cards to discard down to 7 cards in hand (7.4.1.4).";
                Ask(state, entry, runtime, player, DecisionKind.ChooseCard, prompt, options, excess, excess);
                return false;
            }

            case "ac-effects":
            {
                // 7.4.2.2: Debuffs first - Decay lowers Power Level by one per token after combat (8.1 Decay).
                foreach (var zone in VtuberZones(player))
                {
                    foreach (var id in state.Zone(zone).Order)
                    {
                        var card = state.Cards.Get(id);
                        var decay = card.CounterTotal(VCardTokens.Decay);
                        if (decay > 0)
                            AddPowerLevel(card, -decay);
                    }
                }

                // Then the Active World ("you" on a World is the player whose phase it is, read as the active
                // player of 8.3.3.3), the Active Mascot, the Active VTuber, the Backstage left to right with Allies
                // after their VTuber (7.4.2.3), then Echo effects (4.4.4.2) - inserted right behind this entry.
                var effects = new List<VCardPendingEffect>();
                var before = Queue(state).Count;
                foreach (var world in ActiveWorld(state))
                    Enqueue(state, world, VCardTrigger.AfterCombat, player, firstPlayed: false);
                foreach (var card in BoardInOrder(state, player))
                {
                    Enqueue(state, card, VCardTrigger.AfterCombat, card.Controller, firstPlayed: false);
                    StoreCoinsStep5(state, card); // [choices5] "you may store up to 3 coins after combat"
                }

                foreach (var card in BoardInOrder(state, player))
                    Enqueue(state, card, VCardTrigger.EndOfAfterCombat, card.Controller, firstPlayed: false);
                var queue = Queue(state);
                effects.AddRange(queue.Skip(before));
                queue.RemoveRange(before, queue.Count - before);
                queue.InsertRange(1, effects);
                return true;
            }

            default:
                return true;
        }
    }

    /// <summary>Rule 7.4.1.4: the hand size a player discards down to after combat.</summary>
    public const int HandLimit = 7;

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// A card that leaves the board loses what was on it: tokens (8.1: Food, Bless, Bolster, Decay, Exalt and Submerge
    /// "get discarded as well" when the VTuber is discarded), Power Level counters (7.4.1.1), the Locked state, and
    /// the empty-deck reduction of 8.2.10.1, which applies to VTubers in play. Without this a card shuffled back by
    /// the empty-deck rule would return carrying the tokens of its earlier life.
    /// </para>
    /// <para>
    /// It is also where two card events are seen, whoever moved the card: a card drawn from its owner's deck (Erupt,
    /// 8.1; searching is drawing, 8.2.1.3) and a card arriving in its owner's discard pile ("When this VT is
    /// discarded from anywhere"). The lower form an evolution moves away is not discarded (4.1.1.3), so it raises
    /// nothing.
    /// </para>
    /// </remarks>
    /// <inheritdoc />
    /// <remarks>
    /// 8.1 Erupt: "triggers when the card with Erupt is drawn from your deck". A draw does not pass through
    /// <see cref="OnCardZoneChanged"/> (Core moves a drawn card itself and reports it here); a search, which is drawing
    /// as well (8.2.1.3), moves the card and arrives there. Either way the effect is queued and resolves after the
    /// action that drew it.
    /// </remarks>
    public void OnCardDrawn(MatchState state, PlayerId player, CardInstanceId card, IEffectRuntime runtime)
    {
        // The opening hand: its Erupts trigger at the end of setup (see Setup), for the cards still in hand then.
        if (_dealing)
            return;
        if (state.Cards.TryGet(card) is { } instance)
        {
            RevealDrawn5(state, runtime, instance); // [v1] "Your Opp. reveals cards they draw until after combat"
            Enqueue(state, instance, VCardTrigger.OnDraw, instance.Owner, firstPlayed: false, programId: instance.DefinitionId);
        }
    }

    public void OnCardZoneChanged(MatchState state, CardInstanceId card, ZoneId from, ZoneId to, IEffectRuntime runtime)
    {
        if (state.Cards.TryGet(card) is not { } instance)
            return;

        if (from.Kind == ZoneKind.Library && to.Kind == ZoneKind.Hand)
        {
            RevealDrawn5(state, runtime, instance); // [v1] a search is drawing too (8.2.1.3)
            Enqueue(state, instance, VCardTrigger.OnDraw, instance.Owner, firstPlayed: false, programId: instance.DefinitionId);
        }

        if (to.Kind == ZoneKind.Graveyard && from.Kind != ZoneKind.Graveyard && !_evolving)
        {
            var programId = IsBoardZone(from) ? ProgramIdOf(instance) : instance.DefinitionId;
            Enqueue(state, instance, VCardTrigger.ThisDiscarded, instance.Owner, firstPlayed: false, programId: programId);
            if (from.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage)
                BuffsDiscarded5(state, instance); // [v1] 8.1 Bolster / 7.4.1.1: a discarded VTuber's Buffs are discarded with it
        }

        // [rules hook] An opening-hand card that leaves the hand has no Erupt waiting for the Reveal Phase any more (8.1).
        if (from.Kind == ZoneKind.Hand)
            instance.Tags.Remove(SetupDrawnTag);

        CountDiscard9(state, instance, from, to); // [final9] "the first time each turn a player discards a card from their hand or deck"
        Moved5(state, instance, from, to); // [v1] "an Opp's card is discarded", "when this VT moves to a new spot"
        FollowHost(state, instance, from, to, runtime); // [rules hook] G14: attached cards go where their VTuber goes

        if (!IsBoardZone(from) || IsBoardZone(to))
            return;

        instance.Counters.Clear();
        instance.StatModifiers.Clear();
        instance.IsTapped = false;
        instance.IsFaceDown = false; // [rules hook] face down only on the board (6.1.1.5a)
        instance.Tags.RemoveWhere(tag => tag.StartsWith(CopyTagPrefix, StringComparison.Ordinal)); // [cards3] a copy only while it is played
    }

    private static bool IsBoardZone(ZoneId zone) =>
        zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage or ZoneKind.MascotSlot or ZoneKind.AttachedSupport
            or ZoneKind.WorldZone;

    /// <summary>Moves a VTuber between board spots (8.2.2.2): Exalt costs one Power Level per token on a move (8.1).</summary>
    private static void MoveVt(MatchState state, IEffectRuntime runtime, CardInstance card, ZoneId to)
    {
        // A move inside the board keeps everything on the card; MoveCard would not clear it (board to board), but the
        // counters are carried explicitly so the rule does not depend on that.
        var counters = card.Counters.Select(counter => counter.Clone()).ToList();
        var modifiers = card.StatModifiers.ToList();
        var locked = card.IsTapped;
        runtime.MoveCard(card.Id, to);
        if (card.Counters.Count == 0 && counters.Count > 0)
            card.Counters.AddRange(counters);
        if (card.StatModifiers.Count == 0 && modifiers.Count > 0)
            card.StatModifiers.AddRange(modifiers);
        card.IsTapped = locked;

        var exalt = card.CounterTotal(VCardTokens.Exalt);
        if (exalt > 0)
            AddPowerLevel(card, -exalt);
    }

    private void QueueDelayed(MatchState state, string step)
    {
        var player = state.Player(state.ActivePlayer);

        // [cards3] "Generate(1) at the start of your next turn": the Mana arrives now, and "When you Generate" watches it.
        foreach (var later in player.Delayed
                     .Where(entry => entry.Kind == GenerateLaterKind && entry.Step == step && int.Parse(entry.Detail) < state.TurnNumber)
                     .ToList())
        {
            player.Delayed.Remove(later);
            player.Resources.Add(VCardTokens.Mana, later.Amount);
            BumpTurn(state, player.Id, "generate");
            foreach (var watcher in BoardInOrder(state, player.Id).ToList())
                Enqueue(state, watcher, VCardTrigger.YouGenerate, player.Id, firstPlayed: false);
        }

        var due = player.Delayed
            .Where(entry => entry.Kind == DelayedKind && entry.Step == step
                            && int.Parse(entry.Detail.Split('|')[4]) < state.TurnNumber)
            .ToList();
        foreach (var entry in due)
        {
            player.Delayed.Remove(entry);
            var parts = entry.Detail.Split('|');
            Queue(state).Add(new VCardPendingEffect
            {
                Source = long.Parse(parts[0]),
                CardId = parts[1],
                Controller = int.Parse(parts[3]),
                Ability = int.Parse(parts[2]),
                Line = entry.Amount,
                SingleLine = true,
            });
        }
    }

    // ------------------------------------------------------------------------------------------ the pump

    /// <summary>
    /// Resolves queued effects head first until the queue is empty or a question waits for its answer (4.6.4.7:
    /// the Queue resolves in order; a waiting question blocks every other action, MatchEngine enforces that).
    /// </summary>
    private void Pump(MatchState state, IEffectRuntime runtime)
    {
        // [rules hook] A rules step that runs inside the pump (a reveal plays its VTuber, discarding three begins the Turn
        // End) calls helpers that pump; the pump already running takes their entries over instead of nesting.
        if (_pumping)
            return;
        _pumping = true;
        try
        {
            PumpQueue(state, runtime);
        }
        finally
        {
            _pumping = false;
        }
    }

    private bool _pumping;

    private void PumpQueue(MatchState state, IEffectRuntime runtime)
    {
        var guard = 0;
        while (Effects(state) is { Queue.Count: > 0 } context)
        {
            if (++guard > 10_000)
                throw new InvalidOperationException("The VCard effect queue did not settle after 10,000 steps.");

            var head = context.Queue[0];
            if (head.DecisionId != 0 && head.Answer is null)
                return;
            if (head.Paused)
                return; // [cards3] a window waits at this instruction (OpenEffectWindow)

            if (AdvanceResolving5(state, head, runtime)) // [final] the resolving effect (VCardRules.Effects.Final5.cs)
            {
                context.Queue.Remove(head);
                if (head.Revealed.Count > 0)
                    head.Revealed.Clear(); // what nobody placed stays where it was: on top, in order
            }
            else if (head.DecisionId != 0 && head.Answer is null)
            {
                return;
            }
        }

        // The queue is empty; the context stays only while it carries this or last turn's history (or an open Queue,
        // rules hook).
        if (Effects(state) is { Turn.Count: 0, LastTurn.Count: 0, Timing: null, HoldsLedger5: false })
            state.PhaseContext = null;
    }

    /// <summary>This turn's count of one fact for one player (see <see cref="VCardEffectContext.Turn"/>).</summary>
    private static int TurnCount(MatchState state, PlayerId player, string key) =>
        Effects(state) is { } context && context.Turn.TryGetValue($"{player.Value}:{key}", out var count) ? count : 0;

    private static void BumpTurn(MatchState state, PlayerId player, string key)
    {
        Queue(state); // creates the context when there is none
        var turn = Effects(state)!.Turn;
        var name = $"{player.Value}:{key}";
        turn[name] = turn.GetValueOrDefault(name) + 1;
    }

    /// <summary>Runs one entry as far as it goes. True when it is finished, false when it waits for an answer.</summary>
    private bool Advance(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime)
    {
        // [rules hook] Setup, Reveal, 1.1.0.5, the evolution's draw, discard three: VCardRules.Setup.cs.
        if (IsRulesStep(entry))
            return AdvanceRulesStep(state, entry, runtime);

        switch (entry.Kind)
        {
            case "discard-boost":
            {
                // [cards3] Doppelganger played as a copy of an Ally stays attached as that Ally.
                var id = new CardInstanceId(entry.Source);
                if (state.Cards.TryGet(id) is { } boost && boost.Zone.Kind == ZoneKind.AttachedSupport
                    && !(CopiedId(boost) is { } copy && EffectTypes.SubtypeOf(_catalogue.Require(copy)) == VCardSupportSubtype.Ally))
                    runtime.MoveCard(id, ZoneId.Of(ZoneKind.Graveyard, boost.Owner));
                return true;
            }

            case "ac-discard-active" or "ac-move-up" or "ac-unlock" or "ac-hand-limit" or "ac-effects":
                return AfterCombatStep(state, entry, runtime);

            case "after-combat-cleanup":
                foreach (var player in state.Players)
                {
                    foreach (var zone in VtuberZones(player.Id))
                    {
                        foreach (var id in state.Zone(zone).Order)
                            state.Cards.Get(id).Counters.RemoveAll(counter => counter.Type == VCardTokens.Food);
                    }

                    player.Resources.Set(VCardTokens.Coins, KeptCoins5(state, player)); // [v1] "Store 1 Coin for after combat"; [choices5] "store up to 3"
                }

                return true;
        }

        var reading = ReadingOf(entry.CardId);
        if (reading.Program is not { } program || entry.Ability >= program.Abilities.Count)
            return true;

        var lines = program.Abilities[entry.Ability].Lines;

        // [cards3] Havoc: "Your Opp's Passives do not trigger their effects this turn" binds the ones queued before it resolved
        // too (the start-of-turn Passives of the turn it fires on): checked again when the effect starts.
        if (entry is { Line: 0, Step: 0, LineOpen: false, SingleLine: false } && entry.Source != 0
            && state.Cards.TryGet(new CardInstanceId(entry.Source)) is { } passiveSource
            && PassivesSilenced(state, passiveSource, program.Abilities[entry.Ability]))
            return true;

        // [cards3] "After your Opp. triggers a Snap or an Echo": the other player may answer as the effect starts to resolve.
        if (!entry.TriggerOffered && entry is { Line: 0, Step: 0, LineOpen: false, SingleLine: false })
        {
            entry.TriggerOffered = true;
            if (IsSnapOrEchoTrigger(entry, program.Abilities[entry.Ability])
                && OpenEffectWindow(state, entry, new VCardQueueItem
                {
                    Kind = EventSnapOrEcho, Card = entry.Source, Player = entry.Controller, ProgramId = entry.CardId, Ability = entry.Ability,
                }))
                return false;
        }

        while (entry.Line < lines.Count)
        {
            var line = lines[entry.Line];
            if (!entry.LineOpen)
            {
                var verdict = OpenLine(state, entry, line, runtime);
                if (verdict == LineVerdict.Wait)
                    return false;
                if (verdict == LineVerdict.Skip)
                {
                    NextLine(entry);
                    if (entry.SingleLine && !ContinuesAt(lines, entry.Line))
                        return true;
                    continue;
                }

                entry.LineOpen = true;
                entry.Failed = verdict == LineVerdict.RunFail;
            }

            var steps = entry.Failed ? line.OnFail ?? [] : line.Steps;
            while (entry.Step < steps.Count)
            {
                var outcome = RunStep(state, entry, steps[entry.Step], runtime, lines);
                if (outcome == StepOutcome.Waiting)
                    return false;

                entry.LastLine = entry.Line;
                entry.LastStep = entry.Step;
                if (outcome == StepOutcome.Stop)
                {
                    // 4.5.2.2: the part before a comma is a condition for the part after; it did not happen. An optional
                    // chain ("you may discard your Mascot and 1 card from your hand") that stopped part-way was not done:
                    // the "If you do" after it reads that.
                    if (steps.Any(candidate => candidate.Optional))
                        entry.Did = false;
                    entry.Step = steps.Count;
                    break;
                }

                entry.Step++;
                entry.Done = 0;
                entry.Repeat = 0;
                entry.Accepted = false;
                entry.Alternative = -1;
                entry.AlternativeStep = 0;
                entry.EventStage = 0;
            }

            NextLine(entry);
            if (entry.SingleLine && !ContinuesAt(lines, entry.Line))
                return true;
        }

        return true;
    }

    /// <summary>A delayed line takes the sentences that continue it along (<see cref="VCardLine.Continues"/>).</summary>
    private static bool ContinuesAt(IReadOnlyList<VCardLine> lines, int index) => index < lines.Count && lines[index].Continues;

    /// <summary>"If both fail", "For each fail/success": a sentence after a Crit that reads that coin flip.</summary>
    private static bool ReadsTheFlip(VCardLine line) =>
        line.Condition is { Kind: VCardConditionKind.AllFailed }
        || line.Steps.Concat(line.OnFail ?? []).Any(step => step.Count is { Kind: VCardCountKind.Successes or VCardCountKind.Fails
            or VCardCountKind.FlipAtLeast or VCardCountKind.FlipBelow }); // [choices5] "If both succeed", "Otherwise"

    private static void NextLine(VCardPendingEffect entry)
    {
        entry.Line++;
        entry.Step = 0;
        entry.Done = 0;
        entry.Repeat = 0;
        entry.Accepted = false;
        entry.LineOpen = false;
        entry.Failed = false;
        entry.CostStage = 0;
        entry.Alternative = -1;
        entry.AlternativeStep = 0;
        entry.EventStage = 0;
    }

    private enum LineVerdict
    {
        Skip,
        Run,
        RunFail,
        Wait,
    }

    /// <summary>
    /// Evaluates a line's gates, costs and condition. Skip: the line does not trigger. Run: its instructions run.
    /// RunFail: its "On fail" instructions run (a failed Crit). Wait: a cost question is open.
    /// </summary>
    private LineVerdict OpenLine(MatchState state, VCardPendingEffect entry, VCardLine line, IEffectRuntime runtime)
    {
        var you = new PlayerId(entry.Controller);

        // [final7] Back from the Active World's retry question about this line's Crit (WIP): the first flip is remembered
        // on the entry, so the answer is taken before the gates, costs and conditions are read again.
        if (entry.CritRetrySite7 == CritRetryGate7 && entry.CritRetry7 != 0)
        {
            var retryGate = line.Gates.First(gate => gate.Kind == VCardGateKind.Crit);
            var retryCrit = retryGate.Count is null ? Math.Max(1, retryGate.Amount) : entry.CritCoins;
            var retryFlipper = retryGate.Who == VCardSide.Opponent ? OpponentOf(state, you) : you;
            if (ResumeRetry7(state, entry, runtime, retryFlipper,
                    () =>
                    {
                        if (SeparateCrits7(line))
                            return FlipOneAgain7(state, entry, line, runtime, retryFlipper);
                        FlipCrit7(state, entry, line, runtime, retryFlipper, retryCrit);
                        return entry.Successes > 0;
                    }, out _))
                return LineVerdict.Wait;
            return FinishCrit7(state, entry, line, runtime, retryFlipper, retryCrit);
        }

        // [cards3] Back from a window after this line's Crit (Swagger's Helmet): the coins are read or flipped again.
        if (entry.CritStage == 1)
            return AfterCritWindow(state, entry, line, runtime, you);

        var source = state.Cards.TryGet(new CardInstanceId(entry.Source));
        var crit = 0;
        var flipper = you;

        if (line.Continues)
        {
            // The sentence belongs to the keyword head before it: no cost and no coin of its own.
            if (!entry.ScopeOpen || (entry.ScopeCrit && !ReadsTheFlip(line) && entry.Successes == 0))
                return LineVerdict.Skip;
        }
        else
        {
            entry.ScopeOpen = false;
            entry.ScopeCrit = false;
        }

        VCardGate? delay = null; // [cards3] a delayed line settled now and scheduled below
        foreach (var gate in line.Gates)
        {
            switch (gate.Kind)
            {
                case VCardGateKind.Grow or VCardGateKind.Havoc or VCardGateKind.Aftershock or VCardGateKind.Later when !entry.SingleLine
                    && gate.Later?.Until is not (EndOfHavocTurn5 or HavocTurn5): // [v1] Later; a Havoc's "this turn" is kept when the Havoc fires
                {
                    // 8.1 Grow/Havoc/Aftershock: the line is scheduled, it does not resolve now. [cards3] A cost before the
                    // keyword ("You may Invoke(1): Havoc: ...") is paid now and a condition before it ("If ..., Havoc: ...")
                    // read now; such a line is scheduled once both hold (below), and runs later without them.
                    if (line.ConditionFirst || line.Gates.Any(IsCostGate))
                    {
                        delay = gate;
                        break;
                    }

                    ScheduleDelayed(state, entry, gate, you);
                    return LineVerdict.Skip;
                }

                case VCardGateKind.Grow or VCardGateKind.Havoc or VCardGateKind.Aftershock:
                    break;

                case VCardGateKind.Crit:
                    crit = Math.Max(1, gate.Amount);
                    flipper = gate.Who == VCardSide.Opponent ? OpponentOf(state, you) : you; // [cards3] "they Crit"
                    break;

                case VCardGateKind.Fuel or VCardGateKind.Invoke or VCardGateKind.Greed:
                    break; // costs are paid below, once the free gates and the condition hold

                default:
                    if (!string.Equals(entry.ForcedGate, gate.Kind.ToString(), StringComparison.Ordinal) && !GateHolds(state, gate, you, source, entry))
                        return LineVerdict.Skip;
                    break;
            }
        }

        // [cards3] A delayed line that fires now was paid, and its early condition read, when it was scheduled.
        var firing = entry.SingleLine && line.Gates.Any(gate => gate.Kind is VCardGateKind.Grow or VCardGateKind.Havoc or VCardGateKind.Aftershock
            or VCardGateKind.Later); // [v1] a kept line was paid when it was kept
        if (WaitsForEndOfHavocTurn5(state, entry, line, you))
            return LineVerdict.Skip; // [v1] "Havoc: If your Opp. does not play a Mascot this turn, ...": judged at that turn's end
        var readCondition = delay is not null ? line.ConditionFirst : !(firing && line.ConditionFirst);
        if (readCondition && line.Condition is { } condition
            && !(entry.ConditionHeld = ConditionHolds(state, condition, you, source, entry))) // [choices5] read by "Otherwise"
        {
            // [v1] A keyword head that is no cost, coin or delay held: the sentences continuing it are effects of their own
            // (4.5.2.3) - "Unity(2): +1 PL to this VT if A. +1 PL to this VT if B." - and run though this sentence's condition failed.
            if (!line.Continues && line.Gates.Count > 0 && line.Gates.All(gate => gate.Kind is not (VCardGateKind.Crit or VCardGateKind.Fuel
                    or VCardGateKind.Invoke or VCardGateKind.Greed or VCardGateKind.Grow or VCardGateKind.Havoc or VCardGateKind.Aftershock)))
                (entry.ScopeOpen, entry.ScopeCrit) = (true, false);
            return LineVerdict.Skip;
        }

        // 8.1 Fuel and Invoke[X]: the effect triggers by paying - asked, because paying is the player's decision.
        foreach (var gate in line.Gates.Where(gate => IsCostGate(gate) && !firing))
        {
            var paid = gate.Kind switch
            {
                VCardGateKind.Fuel => PayFuel(state, entry, line, runtime, you, source),
                VCardGateKind.Greed => PayGreed(state, entry, line, runtime, you, gate.Amount),
                _ => PayInvoke(state, entry, line, runtime, you, source, gate.Amount),
            };
            if (paid is not LineVerdict.Run)
                return paid;
        }

        // [v1] "you may Crit:": the flipping player is asked before anything triggers (VCardRules.Effects.Triggers5.cs).
        if (crit > 0 && line.Gates.Any(gate => gate is { Kind: VCardGateKind.Crit, May: true })
            && AskMayCrit5(state, entry, line, runtime, flipper) is var mayCrit and not LineVerdict.Run)
            return mayCrit;

        // [cards3] Paid and its early condition read: the delayed line is scheduled now (it triggers on that later turn).
        if (delay is { } delayGate)
        {
            if (delayGate.Kind == VCardGateKind.Later)
                LaterPaid5(state, line, you); // [v1] its Invoke triggered now, when it was paid
            ScheduleDelayed(state, entry, delayGate, you);
            return LineVerdict.Skip;
        }

        // Every gate held and every cost is paid: the keywords triggered ("If you triggered Chain this turn").
        foreach (var gate in line.Gates)
        {
            BumpTurn(state, you, VCardEffectReader.TriggerKey(gate.Kind.ToString()));
            KeywordTriggered5(state, gate, you, source); // [v1] "when you trigger an Invoke", the VT whose Fuel triggered
            var watched = gate.Kind switch
            {
                VCardGateKind.Chain => VCardTrigger.YouChain,
                VCardGateKind.Aftershock when entry.SingleLine => VCardTrigger.YouAftershock,
                _ => (VCardTrigger?)null,
            };
            if (watched is { } trigger)
            {
                // "When you activate a Chain, +1 PL to that VT": the VTuber with the Chain is "that VT".
                var subject = ThisVt(state, source)?.Id.Value ?? 0;
                foreach (var watcher in BoardInOrder(state, you).ToList())
                    Enqueue(state, watcher, trigger, you, firstPlayed: false, subject: subject);
            }
        }

        // The sentences continuing this head may run.
        entry.ScopeOpen = !line.Continues || entry.ScopeOpen;
        entry.ScopeCrit = line.Continues ? entry.ScopeCrit : crit > 0;

        if (crit == 0)
            return LineVerdict.Run;

        // [choices5] "For each ..., Crit": the count, read now (after the costs); none counted, the line does not trigger.
        if (CountedCritCoins(state, entry, line, you) is { } counted)
        {
            if (counted == 0)
                return LineVerdict.Skip;
            crit = counted;
        }

        // 8.1 Crit: the flipping player flips (Crit(X): X coins); [cards3] a window may answer the flip (TossCrit).
        return TossCrit(state, entry, line, runtime, flipper, crit);
    }

    /// <summary>The Allies attached to a VTuber (4.1.3.5a); in this module Supports attach to the Active VTuber.</summary>
    private List<CardInstance> AlliesOn(MatchState state, CardInstance? vt)
    {
        if (vt is null || !IsVtSpot(vt.Zone)) // [rules hook] G14: the VTuber's own attachment zone (VCardRules.Board.cs)
            return [];
        return ZoneCards(state, AttachmentsOf(vt.Zone)).Select(state.Cards.Get)
            .Where(card => EffectTypes.SubtypeOf(_catalogue.Require(ProgramIdOf(card))) == VCardSupportSubtype.Ally) // [cards3] a copy of an Ally is one
            .ToList();
    }

    /// <summary>8.1 Fuel: discard an Ally attached to the VTuber with Fuel; without one it cannot trigger.</summary>
    private LineVerdict PayFuel(MatchState state, VCardPendingEffect entry, VCardLine line, IEffectRuntime runtime, PlayerId you,
        CardInstance? source)
    {
        if (entry.CostStage == 3)
            return LineVerdict.Run;

        var allies = AlliesOn(state, ThisVt(state, source));
        var name = _catalogue.Require(entry.CardId).Name;
        if (allies.Count == 0)
            return LineVerdict.Skip;

        if (entry.CostStage == 0)
        {
            entry.CostStage = 1;
            Ask(state, entry, runtime, you, DecisionKind.YesNo,
                $"{name}: discard an attached Ally to trigger \"{line.Text}\"?",
                [new DecisionOption("yes", "Yes"), new DecisionOption("no", "No")], 1, 1);
            return LineVerdict.Wait;
        }

        if (entry.CostStage == 1)
        {
            var answer = TakeAnswer(entry);
            if (answer.Count == 0 || answer[0] != "yes")
                return LineVerdict.Skip;
            if (allies.Count > 1)
            {
                entry.CostStage = 2;
                Ask(state, entry, runtime, you, DecisionKind.ChooseCard, $"{name}: choose the Ally to discard for Fuel.",
                    allies.Select(ally => new DecisionOption($"card:{ally.Id.Value}", state.Cards.GetDefinition(ally.Id).Name, ally.Id)).ToList(),
                    1, 1);
                return LineVerdict.Wait;
            }

            runtime.MoveCard(allies[0].Id, ZoneId.Of(ZoneKind.Graveyard, allies[0].Owner));
            entry.CostStage = 3;
            BumpTurn(state, you, "fuel");
            return LineVerdict.Run;
        }

        var chosen = TakeAnswer(entry);
        var ally = allies.FirstOrDefault(candidate => chosen.Contains($"card:{candidate.Id.Value}")) ?? allies[0];
        runtime.MoveCard(ally.Id, ZoneId.Of(ZoneKind.Graveyard, ally.Owner));
        entry.CostStage = 3;
        BumpTurn(state, you, "fuel");
        return LineVerdict.Run;
    }

    /// <summary>
    /// 8.1 Invoke[X] and 8.3.14: spend X Mana. A Blessed VTuber pays one less per Bless token, never below 1, and
    /// discards only the tokens it used; a VTuber on a Fractured spot pays one more per Fracture token.
    /// </summary>
    private LineVerdict PayInvoke(MatchState state, VCardPendingEffect entry, VCardLine line, IEffectRuntime runtime, PlayerId you,
        CardInstance? source, int amount)
    {
        if (entry.CostStage == 3)
            return LineVerdict.Run;

        var vt = ThisVt(state, source);
        var bless = vt?.CounterTotal(VCardTokens.Bless) ?? 0;
        var fracture = vt is { Zone.Owner: { } owner } && IsVtSpot(vt.Zone)
            ? state.Player(owner).Resources[VCardTokens.SpotKey(VCardTokens.Fracture, vt.Zone)]
            : 0;

        // 8.1 Fracture raises the cost by one per token; Bless lowers what is then due, never below 1 Mana.
        var due = amount + fracture;
        var used = Math.Min(bless, Math.Max(0, due - 1));
        var cost = due - used;
        var pool = state.Player(you).Resources;
        if (pool[VCardTokens.Mana] < cost)
            return LineVerdict.Skip;

        var name = _catalogue.Require(entry.CardId).Name;
        if (entry.CostStage == 0)
        {
            entry.CostStage = 1;
            Ask(state, entry, runtime, you, DecisionKind.YesNo, $"{name}: spend {cost} Mana to trigger \"{line.Text}\"?",
                [new DecisionOption("yes", "Yes"), new DecisionOption("no", "No")], 1, 1);
            return LineVerdict.Wait;
        }

        var answer = TakeAnswer(entry);
        if (answer.Count == 0 || answer[0] != "yes")
            return LineVerdict.Skip;

        pool.Add(VCardTokens.Mana, -cost);
        if (used > 0 && vt is not null)
        {
            var token = vt.Counters.First(counter => counter.Type == VCardTokens.Bless);
            token.Add(-used);
            vt.Counters.RemoveAll(counter => counter.Type == VCardTokens.Bless && counter.Amount <= 0);
        }

        entry.CostStage = 3;
        BumpTurn(state, you, "invoke");
        return LineVerdict.Run;
    }

    private PlayerId OpponentOf(MatchState state, PlayerId player) =>
        state.Players.Select(p => p.Id).First(id => id != player);

    private bool GateHolds(MatchState state, VCardGate gate, PlayerId you, CardInstance? source, VCardPendingEffect entry)
    {
        var turnInRound = state.Player(state.ActivePlayer).Resources[TurnsTakenKey] + 1;
        switch (gate.Kind)
        {
            case VCardGateKind.Jolt:
                return entry.FirstPlayed;
            case VCardGateKind.LowTide:
                return turnInRound <= 3;
            case VCardGateKind.HighTide:
                return turnInRound >= 4;
            case VCardGateKind.Positive:
                return source is { Zone.Kind: ZoneKind.ActiveSpot };
            case VCardGateKind.Negative:
            case VCardGateKind.Coastline:
                return source is { Zone.Kind: ZoneKind.Backstage };
            case VCardGateKind.Chain:
                return source is { Zone.Kind: ZoneKind.Backstage } && AdjacentVts(state, source)
                    .Any(other => string.Equals(_catalogue.Require(other.DefinitionId).Element,
                        _catalogue.Require(source.DefinitionId).Element, StringComparison.Ordinal));
            case VCardGateKind.Circuit:
            {
                var active = state.Zone(ActiveSpot(you)).Order.Select(state.Cards.Get).FirstOrDefault();
                var hasPositive = active is not null && PrintsKeyword(active, "Positive:");
                var hasNegative = Enumerable.Range(0, BackstageSlots)
                    .SelectMany(slot => state.Zone(BackstageSlot(you, slot)).Order)
                    .Any(id => PrintsKeyword(state.Cards.Get(id), "Negative:"));
                return hasPositive && hasNegative;
            }

            case VCardGateKind.Calamity:
                return IsChaos(state, BackstageSlot(you, 0)) && IsChaos(state, BackstageSlot(you, BackstageSlots - 1));
            case VCardGateKind.AshSelf:
                return state.Zone(ZoneId.Of(ZoneKind.Graveyard, you)).Count >= gate.Amount;
            case VCardGateKind.AshOpponent:
                return state.Zone(ZoneId.Of(ZoneKind.Graveyard, OpponentOf(state, you))).Count >= gate.Amount;
            case VCardGateKind.Unity:
                // 8.1 Unity[X]: "at least X unique cards with Unity"; "Multiple copies of the same card with a Unity Effect
                // only satisfy a single Unity condition". A card is its identity (definition id): two cards that share a
                // name but differ in set or Power Level are different cards (an evolved VTuber keeps its PL8's Unity,
                // 4.1.1.3g, and is its own card).
                return BoardInOrder(state, you)
                    .Where(card => PrintsKeyword(card, "Unity"))
                    .Select(card => card.DefinitionId)
                    .Distinct(StringComparer.Ordinal)
                    .Count() >= gate.Amount;
            case VCardGateKind.Later: // [v1] a kept line that runs now: its event happened
                return true;
            default:
                return GateHoldsChoices5(state, gate, you); // [choices5] Surge
        }
    }

    /// <summary>
    /// Whether a card prints a keyword as a keyword - its head ("Low Tide:", "Positive:", "Unity(2):") - and not
    /// merely names it: a card reading "for each Water VT with Tide" mentions Tide without having it.
    /// </summary>
    private bool PrintsKeyword(CardInstance card, string keyword) =>
        _catalogue.Require(ProgramIdOf(card)).Text is { } text && KeywordHead(keyword).IsMatch(text);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, System.Text.RegularExpressions.Regex> KeywordHeads =
        new(StringComparer.Ordinal);

    private static System.Text.RegularExpressions.Regex KeywordHead(string keyword) => KeywordHeads.GetOrAdd(keyword, word =>
    {
        var name = word.TrimEnd(':').Trim();
        var pattern = name.Equals("Tide", StringComparison.OrdinalIgnoreCase)
            ? @"\b(?:Low|High) Tide\s*:"
            : $@"\b{System.Text.RegularExpressions.Regex.Escape(name)}\s*(?:[\(\[]\s*\d+\s*[\)\]])?\s*:";
        return new System.Text.RegularExpressions.Regex(pattern,
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    });

    private bool IsChaos(MatchState state, ZoneId spot) =>
        state.Zone(spot).Order.Select(id => _catalogue.Require(state.Cards.Get(id).DefinitionId))
            .Any(card => string.Equals(card.Element, "Chaos", StringComparison.Ordinal));

    /// <summary>Rule 8.3.5: only Backstage VTubers are adjacent, the ones in the neighbouring spots.</summary>
    private static IEnumerable<CardInstance> AdjacentVts(MatchState state, CardInstance card)
    {
        if (card.Zone.Kind != ZoneKind.Backstage || card.Zone.Owner is not { } owner)
            yield break;
        foreach (var slot in new[] { card.Zone.Slot - 1, card.Zone.Slot + 1 })
        {
            if (slot < 0 || slot >= BackstageSlots)
                continue;
            foreach (var id in state.Zone(BackstageSlot(owner, slot)).Order)
                yield return state.Cards.Get(id);
        }
    }

    private bool ConditionHolds(MatchState state, VCardCondition condition, PlayerId you, CardInstance? source, VCardPendingEffect entry)
    {
        if (condition.And is { } also && !ConditionHolds(state, also, you, source, entry))
            return false; // [v1] two conditions joined by "and"
        var world = ActiveWorld(state).Select(card => _catalogue.Require(card.DefinitionId)).FirstOrDefault();
        var opponent = OpponentOf(state, you);
        switch (condition.Kind)
        {
            case VCardConditionKind.ActiveWorldIs:
                return world is not null && WorldElementIs(world, condition.Value);
            case VCardConditionKind.ActiveWorldIsNot:
                return world is null || !WorldElementIs(world, condition.Value);
            case VCardConditionKind.MascotPaired:
            {
                // [cards3] PairedWith: a Corrupted VTuber is the one the Mascot is Paired with (8.1 Corrupt).
                return VtuberZones(you).SelectMany(zone => state.Zone(zone).Order).Any(id => PairedWith(state, you, state.Cards.Get(id)));
            }

            case VCardConditionKind.ThisIsActive:
                return source is { Zone.Kind: ZoneKind.ActiveSpot };
            case VCardConditionKind.ThisAllyOnActive: // [cards3]
                return source is { Zone.Kind: ZoneKind.AttachedSupport } && HostOf(state, source) is { Zone.Kind: ZoneKind.ActiveSpot };
            case VCardConditionKind.ThisIsBackstage:
                return source is { Zone.Kind: ZoneKind.Backstage };
            case VCardConditionKind.OpponentHandAtLeast:
                return state.Zone(ZoneId.Of(ZoneKind.Hand, opponent)).Count >= condition.Amount;
            case VCardConditionKind.OwnHandMoreThan:
                return state.Zone(ZoneId.Of(ZoneKind.Hand, you)).Count > condition.Amount;
            case VCardConditionKind.OwnHandLessThan:
                return state.Zone(ZoneId.Of(ZoneKind.Hand, you)).Count < condition.Amount;
            case VCardConditionKind.ControlsAtLeastOfLevel:
            {
                var level = int.Parse(condition.Value!);
                return VtuberZones(you).SelectMany(zone => state.Zone(zone).Order)
                    .Count(id => _catalogue.Require(state.Cards.Get(id).DefinitionId).PowerLevel == level) >= condition.Amount;
            }

            case VCardConditionKind.PlayedKindThisTurn:
            {
                var key = condition.Subtype is { } subtype ? PlayedKindPrefix + subtype : PlayedKindPrefix + condition.CardKind;
                return TurnCount(state, you, key) >= Math.Max(1, condition.Amount); // [cards3] "another": Amount 2
            }

            case VCardConditionKind.FewerPointsThanOpponent:
                return _scoreSystem.ScoreOf(state, you) < _scoreSystem.ScoreOf(state, opponent);
            case VCardConditionKind.OpponentBackstageCount:
                return Enumerable.Range(0, BackstageSlots).Count(slot => state.Zone(BackstageSlot(opponent, slot)).Count > 0)
                       == condition.Amount;
            case VCardConditionKind.YouDid:
                return entry.Did;
            case VCardConditionKind.ThisLevelAtLeast:
            {
                var vt = ThisVt(state, source);
                return vt is not null && LevelOf(state, vt) >= condition.Amount;
            }

            case VCardConditionKind.SubjectIs:
                return state.Cards.TryGet(new CardInstanceId(entry.Subject)) is { } subject
                       && Matches(_catalogue.Require(subject.DefinitionId), condition.Filter!, entry, state);
            case VCardConditionKind.CombinedBoardHigher:
                return BoardLevel(state, you) > BoardLevel(state, opponent);
            case VCardConditionKind.EvolvedToLevelThisTurn:
                return TurnCount(state, you, EvolvedPrefix + condition.Amount) > 0;
            case VCardConditionKind.RemovedOpponentStatus:
                return entry.RemovedOpponentStatus;
            case VCardConditionKind.AlliesAttachedAtLeast:
                return AlliesOn(state, ThisVt(state, source)).Count >= condition.Amount;
            case VCardConditionKind.BackstageFull:
                return Enumerable.Range(0, BackstageSlots).All(slot => state.Zone(BackstageSlot(you, slot)).Count > 0);
            case VCardConditionKind.AllFailed:
                return entry.CritCoins > 0 && entry.Fails == entry.CritCoins;
            case VCardConditionKind.Exists:
            {
                var target = condition.Target!;
                var matching = target.Place == VCardPlace.Subject
                    ? state.Cards.TryGet(new CardInstanceId(entry.Subject)) is { } named && IsVtSpot(named.Zone)
                      && TargetMatches(state, target, named, ThisVt(state, source))
                        ? 1
                        : 0
                    : StaticTargets(state, target, you, source).Count;
                return matching >= Math.Max(1, condition.Amount);
            }

            case VCardConditionKind.PointsAtMost:
                return _scoreSystem.ScoreOf(state, you) <= condition.Amount;
            case VCardConditionKind.PlayedKindFewerThan:
            {
                var key = condition.Subtype is { } subtype ? PlayedKindPrefix + subtype : PlayedKindPrefix + condition.CardKind;
                return TurnCount(state, you, key) < condition.Amount;
            }

            default:
                return MoreConditionHolds(state, condition, you, source, entry);
        }
    }

    /// <summary>A VTuber's Power Level as combat counts it (the Active one with its side's bonuses).</summary>
    private int LevelOf(MatchState state, CardInstance vt) => vt.Zone switch
    {
        { Kind: ZoneKind.ActiveSpot, Owner: { } owner } => PowerLevelOf(state, owner).Total,
        { Kind: ZoneKind.Backstage, Owner: { } owner } => BackstagePowerLevelOf(state, ActiveMascot(state, owner), vt),
        _ => 0,
    };

    /// <summary>"The combined PL of your board": the Active VTuber's total and every Backstage VTuber's level.</summary>
    private int BoardLevel(MatchState state, PlayerId player) =>
        PowerLevelOf(state, player).Total + BackstagePowerLevels(state, player).Sum();

    /// <summary>Whether the Active World is of an Element; nine Worlds print "Neutral" in the Element field.</summary>
    private static bool WorldElementIs(VCardCard world, string? value) =>
        string.Equals(value, VCardDeckValidator.NeutralElement, StringComparison.OrdinalIgnoreCase)
            ? world.Element is null || string.Equals(world.Element, VCardDeckValidator.NeutralElement, StringComparison.OrdinalIgnoreCase)
            : string.Equals(world.Element, value, StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------------------------------------ instructions

    private enum StepOutcome
    {
        Done,
        Stop,
        Waiting,
    }

    /// <summary>
    /// Instructions whose own question already lets the player take none ("you may draw 1", "discard any Supports",
    /// "spend any number of Coins"): "may" adds no yes/no before them, and taking none is not a refusal that stops
    /// what the comma ties to it.
    /// </summary>
    private static bool AsksItsOwnNone(VCardInstruction step) =>
        step.Kind is VCardInstructionKind.RevealedToHand or VCardInstructionKind.RevealedDiscard
        || step is { Kind: VCardInstructionKind.SpendCoins, Any: true }
        || step.Kind == VCardInstructionKind.EachPlayer // [choices5] each player is asked for themselves
        || step.Kind is VCardInstructionKind.MillUpTo or VCardInstructionKind.SwapEachOnce // [choices5] the question includes none / "done"
        || step.Kind == VCardInstructionKind.RevealedPlaceAndOrder // [choices5] "on top, in the order revealed" is one of its answers
        || step.Kind == VCardInstructionKind.OrCrit // [choices5] "nothing" is one of its answers
        || step.Kind is VCardInstructionKind.RemoveExaltUpTo or VCardInstructionKind.DiscardAlliesUpTo // [choices5] "up to": none is an answer
        || step.Kind is VCardInstructionKind.DiscardTheirsOrDrawMine or VCardInstructionKind.EvolveWithFound
            or VCardInstructionKind.StoreCoinsUpTo; // [choices5] none is one of its answers

    private StepOutcome RunStep(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        IReadOnlyList<VCardLine> lines)
    {
        PlCompared5(state); // [v1] the step before this one is resolved: "gained/lost PL this turn"
        Compared8(state); // [final8] Chat: the step before this one may have moved a Pairing; Doki's True Form: its Food may be gone
        var you = new PlayerId(entry.Controller);
        if (step.Mirror)
            you = OpponentOf(state, you); // [cards3] "Your Opp. may ...": the opponent resolves it as "you"
        var name = _catalogue.Require(entry.CardId).Name;
        var asked = step.Chooser == VCardSide.Opponent ? OpponentOf(state, you) : you;

        // 4.5.2.7: "may" - ask first; a refusal is "not done", and what the comma ties to it does not happen.
        if (step.Optional && !entry.Accepted && !AsksItsOwnNone(step))
        {
            if (entry.DecisionId == 0)
            {
                if (!CanRun(state, entry, step, you))
                {
                    entry.Did = false;
                    return StepOutcome.Stop;
                }

                return Ask(state, entry, runtime, asked, DecisionKind.YesNo,
                    $"{name}: use the effect \"{step.Text}\"?",
                    DeclineFirst(step) || DeclineFirst5(step) // [choices5] best-first: "No" where yes costs the asked player; [v1]
                        ? [new DecisionOption("no", "No"), new DecisionOption("yes", "Yes")]
                        : [new DecisionOption("yes", "Yes"), new DecisionOption("no", "No")], 1, 1);
            }

            var answer = TakeAnswer(entry);
            if (answer.Count == 0 || answer[0] != "yes")
            {
                entry.Did = false;
                return StepOutcome.Stop;
            }

            entry.Accepted = true;
        }

        if (SearchAttempt6(state, entry, step, runtime, you) is { } searchCrit) // [final6] "When your Opp. attempts to search their deck"
            return searchCrit;

        // "for each ...": a choice per repetition for a targeted instruction, a multiplied amount otherwise.
        var effective = step;
        if (step.Count is { } count && entry.Repeat == 0 && entry.DecisionId == 0)
        {
            var n = CountValue(state, entry, count, you);
            if (n <= 0)
            {
                if (step.Optional)
                    entry.Did = false;
                return StepOutcome.Done; // nothing to do is not a failed condition
            }

            entry.Repeat = RepeatsPerChoice(step) ? n : 1;
        }

        if (step.Count is not null && !RepeatsPerChoice(step))
            effective = step with { Amount = step.Amount * Math.Max(1, CountValue(state, entry, step.Count, you)) };

        var outerResolver = ResolveStepAs5(you); // [final] a mirrored step is resolved by the opponent
        var outcome = Perform(state, entry, effective, runtime, you, name, lines);
        StepResolved5(outerResolver);
        if (outcome == StepOutcome.Waiting)
            return outcome;

        var times = step.Count is not null && RepeatsPerChoice(step) ? Math.Max(1, entry.Repeat) : step.Times;
        if (outcome == StepOutcome.Done && times > ++entry.Done)
        {
            entry.EventStage = 0; // [cards3] each repetition is an event of its own
            return RunStep(state, entry, step with { Optional = false }, runtime, lines);
        }
        if (step.Optional)
            entry.Did = outcome == StepOutcome.Done;
        return outcome;
    }

    /// <summary>A "for each" on an instruction that chooses targets repeats the choice; on a fixed target it multiplies.</summary>
    private static bool RepeatsPerChoice(VCardInstruction step) =>
        (step.Kind is VCardInstructionKind.PowerLevel or VCardInstructionKind.Token
         && step.Target is { All: false } target && target.Place is not (VCardPlace.This or VCardPlace.Active or VCardPlace.Subject)
         && step.Count is not { Kind: VCardCountKind.OpponentPoints }) // [choices5] Surge's X is one number: "-X PL to a VT"
        || step.Kind is VCardInstructionKind.RemoveOwnStatus or VCardInstructionKind.EachPlayer // [choices5] one per repetition (Greed)
            or VCardInstructionKind.ShuffleFromDiscard; // [choices5] "For every 3 Coins spent, ... put 1 Mascot from your discard pile into your deck"

    /// <summary>The value of a "for each ..." clause right now.</summary>
    private int CountValue(MatchState state, VCardPendingEffect entry, VCardCount count, PlayerId you)
    {
        var owner = count.Side == VCardSide.Opponent ? OpponentOf(state, you) : you;
        var raw = count.Kind switch
        {
            VCardCountKind.Successes => entry.Successes,
            VCardCountKind.Fails => entry.Fails,
            VCardCountKind.Tally => entry.Tally,
            VCardCountKind.BoardVts => StaticTargets(state, count.Vts!, you, state.Cards.TryGet(new CardInstanceId(entry.Source))).Count,
            VCardCountKind.DiscardPile => state.Zone(ZoneId.Of(ZoneKind.Graveyard, owner)).Order
                .Count(id => Matches(_catalogue.Require(state.Cards.Get(id).DefinitionId), count.Cards!)),
            VCardCountKind.Burns => VtuberZones(owner).Sum(spot => state.Player(owner).Resources[VCardTokens.SpotKey(VCardTokens.Burn, spot)]),
            VCardCountKind.Hits => entry.Hits,
            VCardCountKind.GreedTimes => entry.Greed,
            VCardCountKind.TurnFact => TurnFacts(count.LastTurn ? Effects(state)?.LastTurn : Effects(state)?.Turn, owner, count.Fact!),
            VCardCountKind.Tokens => OwnVts(state, owner).Sum(vt => vt.CounterTotal(count.Fact!)),
            VCardCountKind.Ledger => LedgerCount5(state, count.Fact!, you), // [v1]
            _ => CountChoices5(state, entry, count, you), // [choices5]
        };
        return count.Max > 0 ? Math.Min(raw / Math.Max(1, count.Per), count.Max) : raw / Math.Max(1, count.Per); // [v1] "(Max: +3 PL)"
    }

    /// <summary>Whether an optional instruction could do anything at all (asking about an impossible one is noise).</summary>
    private bool CanRun(MatchState state, VCardPendingEffect entry, VCardInstruction step, PlayerId you) => step.Kind switch
    {
        VCardInstructionKind.PowerLevel or VCardInstructionKind.Token => Candidates(state, entry, step, you).Count > 0,
        VCardInstructionKind.TriggerKeyword => KeywordCandidates(state, entry, step, you).Count > 0,
        VCardInstructionKind.DiscardFromHand => HandCandidates(state, entry, step, step.Side == VCardSide.Opponent ? OpponentOf(state, you) : you).Count >= step.Amount,
        VCardInstructionKind.Search => SearchCandidates(state, you, step.Filter!, entry).Count > 0,
        VCardInstructionKind.SearchDiscard => DiscardCandidates(state, you, step.Filter!, entry).Count > 0,
        VCardInstructionKind.Repeat => RepeatPossible(state, entry, you),
        VCardInstructionKind.Swap => MovableCount6(state, you) >= 2, // [final6] an anchored Active VT does not swap
        VCardInstructionKind.SwapWithThis => ThisVt(state, state.Cards.TryGet(new CardInstanceId(entry.Source))) is { } swapping && !Anchored6(state, swapping)
                                             && OwnVts(state, you).Count >= 2,
        VCardInstructionKind.DiscardWorld => state.Zone(WorldSpot).Count > 0,
        VCardInstructionKind.DiscardVt or VCardInstructionKind.ReturnToDeck => Candidates(state, entry, step, you).Count >= step.Target!.Count,
        VCardInstructionKind.DiscardAlly => (step.Fact == VCardFinal6.SameVtAlly ? SameVtAllies6(state, entry) : OtherAllies(state, entry, you)).Count > 0, // [final6]
        VCardInstructionKind.SpendCoins => state.Player(you).Resources[VCardTokens.Coins] >= (step.Any ? 1 : step.Amount),
        VCardInstructionKind.DiscardAttachedAlly => AttachedAllies(state, step.Side == VCardSide.Opponent ? OpponentOf(state, you) : you).Count > 0,
        VCardInstructionKind.DiscardMascot => state.Zone(MascotSpot(step.Side == VCardSide.Opponent ? OpponentOf(state, you) : you)).Count > 0,
        VCardInstructionKind.RevealTop => true,
        _ => CanRunChoices5(state, entry, step, you), // [choices5]
    };

    private StepOutcome Perform(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name, IReadOnlyList<VCardLine> lines)
    {
        var opponent = OpponentOf(state, you);
        switch (step.Kind)
        {
            case VCardInstructionKind.Draw:
                _quietDraw5 = step.Fact == DrawAgainFact5; // [v1] "draw again" raises no draw event
                foreach (var player in Sides(step.Side, you, opponent))
                    DrawCards(state, runtime, player, step.Amount); // [cards3] a Havoc draw cap binds every draw
                _quietDraw5 = false;
                return StepOutcome.Done;

            case VCardInstructionKind.Restrict:
                return Restrict(state, step, runtime, you, name); // [cards3] VCardRules.Effects.Restrictions.cs

            case VCardInstructionKind.Corrupt:
                return CorruptMascot(state, entry, step, runtime, you, name); // [cards3]

            case VCardInstructionKind.MoveAlly:
                return MoveAlly(state, entry, step, runtime, you, name); // [cards3] VCardRules.Effects.Restrictions.cs

            case VCardInstructionKind.Mill:
            {
                var owner = step.Side == VCardSide.Opponent ? opponent : you;
                var start = entry.HeldOutcome9 != 0 ? entry.HeldDone9 : 0; // [final9] back from the World's discard question: the cards before it are done
                entry.HeldDone9 = 0;
                for (var i = start; i < step.Amount; i++)
                {
                    var library = ZoneId.Of(ZoneKind.Library, owner);
                    if (state.Zone(library).IsEmpty && !HandleEmptyLibrary(state, runtime, owner))
                        return StepOutcome.Stop;
                    var top = state.Zone(library).Top();
                    if (!DrawsInstead9(state, you, top) && HoldDiscard9(state, entry, [state.Cards.Get(top)])) // [final9] the draw replaces first
                    {
                        entry.HeldDone9 = i;
                        return StepOutcome.Waiting;
                    }

                    if (DrawnInstead5(state, runtime, you, top))
                        continue; // [v1] "The next time your Opp. discards a card from your deck, draw that card instead"
                    if (!Discard9(state, entry, runtime, state.Cards.Get(top)))
                        continue; // [final9] returned to the deck instead (shuffled): not discarded, not "the card that went"
                    if (owner != you)
                        BumpTurn(state, you, MilledOpponentFact5); // [v1] "If you discarded a card from your Opp's deck this turn"
                    DiscardedFromOpp5(state, you, top); // [v1]
                    entry.Subject = top.Value; // "If it's a Support, ..." reads the card that went
                    entry.Milled.Add(top.Value); // [choices5] "the card you discarded"
                }

                return StepOutcome.Done;
            }

            case VCardInstructionKind.Generate:
                // 8.1 Generate[X], 8.3.14.2: Mana for the player who triggered it.
                state.Player(you).Resources.Add(VCardTokens.Mana, step.Amount);
                BumpTurn(state, you, "generate");
                foreach (var watcher in BoardInOrder(state, you).ToList())
                    Enqueue(state, watcher, VCardTrigger.YouGenerate, you, firstPlayed: false);
                return StepOutcome.Done;

            case VCardInstructionKind.CoinPile:
                // 8.1 Coin Pile: one Coin per trigger.
                state.Player(you).Resources.Add(VCardTokens.Coins, step.Amount);
                return StepOutcome.Done;

            case VCardInstructionKind.SpendCoins:
                return SpendCoins(state, entry, step, runtime, you, name);

            case VCardInstructionKind.DiscardWorld:
            {
                var world = state.Zone(WorldSpot).Order.ToList();
                if (world.Count == 0)
                    return StepOutcome.Stop;
                BumpTurn(state, you, WorldDiscardedFact5); // [v1] "If you discarded the Active World this turn"
                entry.DiscardedWorld = world[0].Value; // [choices5] "the discarded World"
                foreach (var id in world)
                    runtime.MoveCard(id, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(id).Owner));
                return StepOutcome.Done;
            }

            case VCardInstructionKind.MoveMascotToDeck or VCardInstructionKind.DiscardMascot:
            {
                var owner = step.Side == VCardSide.Opponent ? opponent : you;
                // [v1] "both players return their Mascot to their deck": each player's Active Mascot.
                var mascots = (step.Side == VCardSide.Both ? [you, opponent] : new[] { owner }).SelectMany(each => state.Zone(MascotSpot(each)).Order).ToList();
                if (mascots.Count == 0)
                    return StepOutcome.Stop; // 4.5.1.3: no valid target, nothing resolves after it.
                foreach (var id in mascots)
                {
                    if (step.Kind == VCardInstructionKind.MoveMascotToDeck)
                    {
                        // 8.2.11.2: a card returned to the deck; the deck is shuffled afterwards (8.3.6).
                        runtime.MoveCard(id, ZoneId.Of(ZoneKind.Library, state.Cards.Get(id).Owner));
                        runtime.Shuffle(ZoneId.Of(ZoneKind.Library, state.Cards.Get(id).Owner));
                    }
                    else
                    {
                        runtime.MoveCard(id, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(id).Owner));
                    }
                }

                return StepOutcome.Done;
            }

            case VCardInstructionKind.DiscardFromHand:
                return DiscardFromHand(state, entry, step, runtime, step.Side == VCardSide.Opponent ? opponent : you, name);

            case VCardInstructionKind.Search:
                return SearchDeck(state, entry, step, runtime, you, name);

            case VCardInstructionKind.SearchDiscard:
                return SearchDiscardPile(state, entry, step, runtime, you, you, name);

            case VCardInstructionKind.Repeat:
                return RepeatForOpponent(state, entry, runtime, you, name, lines);

            case VCardInstructionKind.PowerLevel:
                return Targeted(state, entry, step, runtime, you, name);

            case VCardInstructionKind.Token:
                return TokenWithWindow(state, entry, step, runtime, you, name); // [cards3] Buff and status windows

            case VCardInstructionKind.SpotStatus:
                return SpotStatusWithWindow(state, entry, step, runtime, you, opponent, name); // [cards3]

            case VCardInstructionKind.Swap or VCardInstructionKind.SwapWithThis:
                return SwapWithWindows(state, entry, step, runtime, you, name); // [cards3] the move windows

            case VCardInstructionKind.Undertow when step.Target is not null:
                return UndertowTargeted(state, entry, step, runtime, you, name); // [choices5] "Undertow that VT"

            case VCardInstructionKind.Undertow:
            {
                var candidates = ControlledZones(state, opponent).SelectMany(zone => state.Zone(zone).Order).Select(state.Cards.Get) // [choices5]
                    .Where(card => !card.IsTapped && !card.IsFaceDown && HasLock(card)).ToList(); // [rules hook] 6.1.1.6e
                return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, chosen =>
                {
                    // 8.1 Undertow: forced into a Locked state; it does not trigger Lock effects, but "When you
                    // Undertow an Opp's VT" does, with that card as "that VT" - only when it is a VTuber (a Mascot or
                    // an Ally with Lock can be Undertowed too, and every such text names a VT).
                    foreach (var card in chosen)
                    {
                        if (CancelledByBolster(state, runtime, card, you, step.Text))
                            continue;
                        card.IsTapped = true;
                        if (!IsVtSpot(card.Zone))
                            continue;
                        foreach (var watcher in BoardInOrder(state, you).ToList())
                            Enqueue(state, watcher, VCardTrigger.YouUndertow, you, firstPlayed: false, subject: card.Id.Value);
                    }
                });
            }

            case VCardInstructionKind.Unlock:
            {
                var candidates = ControlledZones(state, you).SelectMany(zone => state.Zone(zone).Order).Select(state.Cards.Get) // [choices5]
                    .Where(card => card.IsTapped && (step.Target?.Place != VCardPlace.This || card.Id.Value == entry.Source)) // [v1] "Unlock this Mascot"
                    .Where(card => step.Fact != VtOnlyFact5 || _catalogue.Find(card.DefinitionId)?.Kind == VCardCardKind.Vt) // [v1] "a VT"
                    .Where(card => !(step.Target is { Other: true } && card.Id.Value == entry.Source)).ToList(); // [choices5] not itself (a clarification)
                return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, chosen =>
                {
                    foreach (var card in chosen)
                    {
                        card.IsTapped = false;
                        entry.ThatCard5 = card.Id.Value; // [v1] "That VT cannot be Locked this turn"
                        Unlocked5(state, you, card); // [v1] the turn ledger and "After a VT Unlocks"
                    }
                });
            }

            case VCardInstructionKind.UnlockAllies:
            {
                var self = ThisVt(state, state.Cards.TryGet(new CardInstanceId(entry.Source)));
                var candidates = OwnVts(state, you).Where(vt => self is null || vt.Id != self.Id)
                    .SelectMany(vt => AlliesOn(state, vt)).Where(ally => ally.IsTapped).ToList();
                return ChooseCards(state, entry, runtime, you, candidates, step.Amount, false, name, step.Text, chosen =>
                {
                    foreach (var ally in chosen)
                    {
                        ally.IsTapped = false;
                        Unlocked5(state, you, ally); // [v1]
                    }
                });
            }

            case VCardInstructionKind.DiscardAlly:
            {
                var candidates = step.Fact == VCardFinal6.SameVtAlly ? SameVtAllies6(state, entry) : OtherAllies(state, entry, you); // [final6]
                return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, chosen =>
                {
                    foreach (var ally in chosen)
                        runtime.MoveCard(ally.Id, ZoneId.Of(ZoneKind.Graveyard, ally.Owner));
                });
            }

            case VCardInstructionKind.DiscardVt:
            {
                var candidates = Candidates(state, entry, step, you);
                return ChooseCards(state, entry, runtime, you, candidates, step.Target!.Count, step.Target.UpTo, name, step.Text, chosen =>
                {
                    foreach (var vt in chosen.Where(vt => !CancelledByBolster(state, runtime, vt, you, step.Text)))
                    {
                        That5(entry, vt); // [v1] "You cannot play a VT in that spot this turn"
                        DiscardFromBoard(state, runtime, vt);
                    }
                });
            }

            case VCardInstructionKind.ReturnToDeck:
            {
                var candidates = Candidates(state, entry, step, you);
                return ChooseCards(state, entry, runtime, you, candidates, step.Target!.Count, step.Target.UpTo, name, step.Text, chosen =>
                {
                    foreach (var vt in chosen.Where(vt => !CancelledByBolster(state, runtime, vt, you, step.Text)))
                    {
                        // 8.2.11.2: attached cards are discarded; the card goes into its owner's deck, shuffled (8.3.6).
                        if (vt.Zone is { Kind: ZoneKind.ActiveSpot, Owner: { } owner })
                        {
                            foreach (var attached in state.Zone(AttachedZone(owner)).Order.ToList())
                                runtime.MoveCard(attached, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(attached).Owner));
                        }

                        runtime.MoveCard(vt.Id, ZoneId.Of(ZoneKind.Library, vt.Owner));
                        runtime.Shuffle(ZoneId.Of(ZoneKind.Library, vt.Owner));
                    }
                });
            }

            case VCardInstructionKind.RemoveStatus:
                return RemoveStatus(state, entry, runtime, you, opponent, name, step.Text);

            case VCardInstructionKind.CritEach:
            {
                // One coin per VTuber; each failure is hit (Bolster still cancels the opponent's effect, 8.1).
                var targets = Candidates(state, entry, step with { Kind = VCardInstructionKind.PowerLevel }, you);
                if (targets.Count == 0)
                    return StepOutcome.Stop;
                foreach (var vt in targets.Skip(CritsDone7(entry, CritRetryEach7, targets)))
                {
                    // One throw per VTuber, each shown under the card's name.
                    if (CritFor7(state, entry, runtime, you, CritRetryEach7, vt, name, step.Text) is not { } success)
                        return StepOutcome.Waiting;
                    if (success || CancelledByBolster(state, runtime, vt, you, step.Text))
                        continue;
                    AddPowerLevel(vt, step.Amount);
                }

                return StepOutcome.Done;
            }

            case VCardInstructionKind.Choice:
                return Choose(state, entry, step, runtime, you, name, lines);

            case VCardInstructionKind.RevealTop:
                return RevealTopWithWindow(state, entry, step, runtime, you, opponent, name, lines); // [cards3] the reveal window

            case VCardInstructionKind.RevealedToHand or VCardInstructionKind.RevealedDiscard or VCardInstructionKind.RevealedToBottom
                or VCardInstructionKind.RevealedToTop or VCardInstructionKind.RevealedShuffle or VCardInstructionKind.RevealedToTopOrBottom
                or VCardInstructionKind.RevealedDiscardOrTop:
                return PlaceRevealed(state, entry, step, runtime, you, opponent, name);

            case VCardInstructionKind.DiscardDownTo:
                return DiscardDownTo(state, entry, step, runtime, step.Side == VCardSide.Opponent ? opponent : you, name);

            case VCardInstructionKind.DiscardAttachedAlly:
                return DiscardAttachedAlly(state, entry, step, runtime, you, name);

            case VCardInstructionKind.RemoveAllTokens:
                return RemoveAllTokens(state, step, you);

            case VCardInstructionKind.Revive:
                return ReviveVts(state, entry, step, runtime, you, name);

            case VCardInstructionKind.TriggerKeyword:
                return TriggerKeyword(state, entry, step, runtime, you, name);

            case VCardInstructionKind.ShuffleFromDiscard:
            {
                var pile = DiscardCandidates(state, you, step.Filter!, entry);
                return ChooseCards(state, entry, runtime, you, pile, 1, false, name, step.Text, chosen =>
                {
                    foreach (var card in chosen)
                        runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Library, card.Owner));
                    runtime.Shuffle(ZoneId.Of(ZoneKind.Library, you)); // 8.3.6
                });
            }

            case VCardInstructionKind.FlipForChosen8:
                return PerformFinal8(state, entry, step, runtime, name); // [final8] VCardRules.Effects.Final8.cs

            default:
                return PerformCards3(state, entry, step, runtime, you, name); // [cards3] VCardRules.Effects.Cards3.cs
        }
    }

    private static IEnumerable<PlayerId> Sides(VCardSide side, PlayerId you, PlayerId opponent) => side switch
    {
        VCardSide.Opponent => [opponent],
        VCardSide.Both => [you, opponent],
        _ => [you],
    };

    private List<CardInstance> OwnVts(MatchState state, PlayerId player) =>
        VtuberZones(player).SelectMany(zone => state.Zone(zone).Order).Select(state.Cards.Get).ToList();

    /// <summary>"another VT you control" with an Ally: Allies on a VTuber other than the source.</summary>
    private List<CardInstance> OtherAllies(MatchState state, VCardPendingEffect entry, PlayerId you)
    {
        var self = ThisVt(state, state.Cards.TryGet(new CardInstanceId(entry.Source)));
        return OwnVts(state, you).Where(vt => self is null || vt.Id != self.Id).SelectMany(vt => AlliesOn(state, vt)).ToList();
    }

    /// <summary>A VTuber leaves the board for its owner's discard pile; an Active one takes its attached cards along.</summary>
    private static void DiscardFromBoard(MatchState state, IEffectRuntime runtime, CardInstance vt)
    {
        if (vt.Zone is { Kind: ZoneKind.ActiveSpot, Owner: { } owner })
        {
            foreach (var attached in state.Zone(AttachedZone(owner)).Order.ToList())
                runtime.MoveCard(attached, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(attached).Owner));
        }

        runtime.MoveCard(vt.Id, ZoneId.Of(ZoneKind.Graveyard, vt.Owner));
    }

    /// <summary>The VTuber a source card means by "this VT": itself, or for an Ally the VTuber it is attached to.</summary>
    private static CardInstance? ThisVt(MatchState state, CardInstance? source)
    {
        if (source is null)
            return null;
        if (IsVtSpot(source.Zone))
            return source;
        if (source.Zone.Kind == ZoneKind.AttachedSupport)
            return HostOf(state, source); // [rules hook] G14: the VTuber it is attached to (VCardRules.Board.cs)
        return null;
    }

    /// <summary>8.2.7: a status token on the VTuber, or a Burn or Fracture on the spot it stands on.</summary>
    private static bool HasStatus(MatchState state, CardInstance vt) =>
        VCardTokens.VtStatuses.Any(token => vt.CounterTotal(token) > 0)
        || (vt.Zone.Owner is { } owner && IsVtSpot(vt.Zone)
            && VCardTokens.SpotStatuses.Any(token => state.Player(owner).Resources[VCardTokens.SpotKey(token, vt.Zone)] > 0));

    /// <summary>Whether a VTuber matches the filters of a target phrase (level, element, keyword, status).</summary>
    private bool TargetMatches(MatchState state, VCardTarget target, CardInstance vt, CardInstance? self)
    {
        var card = _catalogue.Require(vt.DefinitionId);
        if (target.Level is { } level && card.PowerLevel != level)
            return false;
        if (target.Levels is { } levels && (card.PowerLevel is not { } printed || !levels.Contains(printed)))
            return false;
        if (target.Element is { } element && !string.Equals(card.Element, element, StringComparison.OrdinalIgnoreCase))
            return false;
        if (target.NotElement is { } not && string.Equals(card.Element, not, StringComparison.OrdinalIgnoreCase))
            return false;
        if (target.DifferentElement && self is not null
            && string.Equals(card.Element, _catalogue.Require(self.DefinitionId).Element, StringComparison.OrdinalIgnoreCase))
            return false;
        if (target.Keyword is { } keyword && !PrintsKeyword(vt, keyword))
            return false;
        if (target.Name is { } named && !string.Equals(card.Name, named, StringComparison.OrdinalIgnoreCase)) // [choices5] "Shylily's VT"
            return false;
        if (target.NotAdjacent && self is not null && AdjacentVts(state, self).Any(near => near.Id == vt.Id)) // [choices5] 8.3.5.1: not itself
            return false;
        if (target.WithStatus && !HasStatus(state, vt))
            return false;
        if (target.States is { } states && !states.All(required => HasState(state, vt, required)))
            return false;
        if (target.AlliesMin is { } fewest && AlliesOn(state, vt).Count < fewest)
            return false;
        if (target.AlliesMax is { } most && AlliesOn(state, vt).Count > most)
            return false;
        if (target.MinPower is { } power && LevelOf(state, vt) < power)
            return false;
        if (target.MaxPower is { } highest && LevelOf(state, vt) > highest)
            return false;
        return true;
    }

    /// <summary>Whether a VTuber is in a state a target phrase names ("Unlocked", "evolved", "with Food", "Fractured").</summary>
    private bool HasState(MatchState state, CardInstance vt, VCardVtState required)
    {
        int SpotToken(string token) =>
            vt.Zone.Owner is { } owner && IsVtSpot(vt.Zone) ? state.Player(owner).Resources[VCardTokens.SpotKey(token, vt.Zone)] : 0;

        return required switch
        {
            // 4.4.2.7: a card that does not have Lock is not considered Unlocked.
            VCardVtState.Unlocked => !vt.IsTapped && HasLock(vt),
            VCardVtState.Locked => vt.IsTapped,
            VCardVtState.Evolved => _catalogue.Require(vt.DefinitionId).PowerLevel > 8,
            VCardVtState.Decayed => vt.CounterTotal(VCardTokens.Decay) > 0,
            VCardVtState.Submerged => vt.CounterTotal(VCardTokens.Submerge) > 0,
            VCardVtState.Exalted => vt.CounterTotal(VCardTokens.Exalt) > 0,
            VCardVtState.Blessed => vt.CounterTotal(VCardTokens.Bless) > 0,
            VCardVtState.Bolstered => vt.CounterTotal(VCardTokens.Bolster) > 0,
            VCardVtState.Fed => vt.CounterTotal(VCardTokens.Food) > 0,
            // 8.2.6: Food, Bless and Bolster are the Buffs.
            VCardVtState.Buffed => vt.CounterTotal(VCardTokens.Food) + vt.CounterTotal(VCardTokens.Bless) + vt.CounterTotal(VCardTokens.Bolster) > 0,
            VCardVtState.Fractured => SpotToken(VCardTokens.Fracture) > 0,
            VCardVtState.Burned => SpotToken(VCardTokens.Burn) > 0,
            _ => HasStateChoices5(state, vt, required), // [choices5]
        };
    }

    /// <summary>
    /// The VTubers a target phrase can name right now, best first for the resolving player: their own for a
    /// bonus, the opponent's for a penalty, the Active VTuber before the Backstage (the first option is what a
    /// player who does not choose would get, and what the stock bot picks).
    /// </summary>
    private List<CardInstance> Candidates(MatchState state, VCardPendingEffect entry, VCardInstruction step, PlayerId you)
    {
        var target = step.Target!;
        var opponent = OpponentOf(state, you);
        var source = state.Cards.TryGet(new CardInstanceId(entry.Source));
        // [cards3] "discard this Ally ... If you do, -1 PL to this VT": the VTuber it was attached to (VCardPendingEffect.Host).
        var self = ThisVt(state, source)
                   ?? (entry.Host != 0 && state.Cards.TryGet(new CardInstanceId(entry.Host)) is { } host && IsVtSpot(host.Zone) ? host : null);

        IEnumerable<CardInstance> pool;
        switch (target.Place)
        {
            case VCardPlace.This:
                pool = self is null ? [] : [self];
                break;
            case VCardPlace.Adjacent:
                pool = self is null ? [] : AdjacentVts(state, self).ToList();
                break;
            case VCardPlace.Subject:
                pool = state.Cards.TryGet(new CardInstanceId(entry.Subject)) is { } subject && IsVtSpot(subject.Zone) ? [subject] : [];
                break;
            case VCardPlace.Moved or VCardPlace.SubjectAdjacent or VCardPlace.Chosen or VCardPlace.SpotAdjacent or VCardPlace.SpotOccupant:
                pool = Choices5Pool(state, entry, target); // [choices5]
                break;
            default:
            {
                var beneficial = Beneficial(step);
                var players = target.Side switch
                {
                    VCardSide.You => new[] { you },
                    VCardSide.Opponent => new[] { opponent },
                    _ => beneficial ? new[] { you, opponent } : new[] { opponent, you },
                };
                pool = players.SelectMany(player => target.Place switch
                {
                    VCardPlace.Active => [ActiveSpot(player)],
                    VCardPlace.Backstage => Enumerable.Range(0, BackstageSlots).Select(slot => BackstageSlot(player, slot)),
                    _ => VtuberZones(player),
                }).SelectMany(zone => state.Zone(zone).Order).Select(state.Cards.Get);

                // Discarding or returning one of your own VTubers: the weakest first; everything else best-first above.
                if (step.Kind is VCardInstructionKind.DiscardVt)
                    pool = pool.OrderBy(vt => LevelOf(state, vt)).ToList();
                break;
            }
        }

        var list = pool.Where(card => !target.Other || self is null || card.Id != self.Id)
            .Where(card => !target.NotSubject || card.Id.Value != entry.Subject)
            .Where(card => TargetMatches(state, target, card, self))
            .Where(card => !HidesFrom(card, you, target)) // [rules hook] 6.1.1.6e: VCardRules.Setup.cs
            .ToList();

        if (step.Kind == VCardInstructionKind.Token && step.Token is { } token)
            list = list.Where(card => TokenAllowed(card, token, you, self, ownStatus: target.Side == VCardSide.You)
                && !BuffBarred5(state, card, token)).ToList(); // [v1] "Submerged ... cannot have Buffs applied"
        return BoostOnly6(state, entry, step, Filtered5(state, entry, step, list, you), you); // [v1] "that moved this turn", "with no adjacent VT's", "of the new element"; [final6] "it must be this VT"
    }

    private static bool Beneficial(VCardInstruction step) =>
        step.Kind == VCardInstructionKind.PowerLevel ? step.Amount > 0
        : step.Token is VCardTokens.Food or VCardTokens.Bless or VCardTokens.Bolster;

    /// <summary>8.2.6.1, 8.2.7.1, 8.2.7.4 and the stacking rules of 8.1 decide where a token may go.</summary>
    /// <remarks>
    /// <paramref name="ownStatus"/>: the card itself names a VTuber its player controls for a Status Effect ("players
    /// Submerge a VT they control"); a card's effect takes precedence over the rule (1.1.0.1), so 8.2.7.1 yields.
    /// </remarks>
    private static bool TokenAllowed(CardInstance card, string token, PlayerId you, CardInstance? self, bool ownStatus = false)
    {
        var isBuff = token is VCardTokens.Food or VCardTokens.Bless or VCardTokens.Bolster;
        if (isBuff && card.Controller != you)
            return false; // 8.2.6.1: Buffs only on a VTuber you control.
        if (token == VCardTokens.Food && self is not null && card.Id == self.Id)
            return false; // 8.1 Feed: a VTuber with Feed applies Food to others only.
        if (token == VCardTokens.Bolster && card.CounterTotal(VCardTokens.Bolster) > 0)
            return false; // 8.1 Bolster: does not stack.
        if (VCardTokens.VtStatuses.Contains(token))
        {
            if (card.Controller == you && !ownStatus)
                return false; // 8.2.7.1: Status Effects only on an Opponent's VTuber.
            if (VCardTokens.VtStatuses.Any(other => other != token && card.CounterTotal(other) > 0))
                return false; // 8.2.7.4: a different Status Effect cannot be added.
            if (token == VCardTokens.Submerge && card.CounterTotal(VCardTokens.Submerge) > 0)
                return false; // 8.1 Submerge: does not stack.
        }

        return true;
    }

    /// <summary>8.1 Bolster: the next time the opponent affects this VTuber, that effect is cancelled and the token goes.</summary>
    private bool CancelledByBolster(MatchState state, IEffectRuntime runtime, CardInstance card, PlayerId you, string text)
    {
        if (card.Controller == you || card.CounterTotal(VCardTokens.Bolster) == 0)
            return false;
        card.Counters.RemoveAll(counter => counter.Type == VCardTokens.Bolster);
        runtime.Log($"Bolster cancels \"{text}\" on {state.Cards.GetDefinition(card.Id).Name}.");
        RaiseWatch5(state, VCardWatchEvents.BolsterBlocks, card.Controller, card); // [v1] "When your Bolster blocks an effect"
        RaiseWatch5(state, VCardWatchEvents.BolsterDiscarded, card.Controller, card); // [v1] "When a Bolster token is discarded from a VT you control"
        return true;
    }

    private StepOutcome Targeted(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var target = step.Target!;
        var candidates = Candidates(state, entry, step, you);
        var chooser = step.Chooser == VCardSide.Opponent ? OpponentOf(state, you) : you;

        void Apply(IReadOnlyList<CardInstance> chosen)
        {
            foreach (var card in chosen)
            {
                if (CancelledByBolster(state, runtime, card, you, step.Text))
                    continue;

                if (step.Kind == VCardInstructionKind.PowerLevel)
                    AddPowerLevel(card, step.Amount);
                else
                {
                    AddToken(card, step.Token!, step.Amount);
                    if (step.Fact == VCardFinal8.FoodMark)
                        FoodMarked8(state, entry, card, step.Amount); // [final8] Doki's True Form: this card's Food
                    RecordToken(state, you, card, step.Token!);
                    Tokened5(state, you, card, step.Token!, step.Amount); // [v1] "After you Decay an Opp's VT"
                }

                entry.Subject = card.Id.Value;
                entry.Hits++;

                // 8.1 Submerge: a Submerged VTuber "may not have Allies attached to them" - the ones it has go.
                if (step.Token == VCardTokens.Submerge)
                {
                    foreach (var ally in AlliesOn(state, card))
                        runtime.MoveCard(ally.Id, ZoneId.Of(ZoneKind.Graveyard, ally.Owner));
                }
            }
        }

        if (target.All || target.Place is VCardPlace.This or VCardPlace.Subject)
        {
            if (candidates.Count == 0)
                return StepOutcome.Stop;
            if (target.All)
                Apply(candidates);
            else
                Targeting5(state, entry, chooser, Apply)(candidates); // [v1] "this VT" / "that VT" names one VT
            return StepOutcome.Done;
        }

        return ChooseCards(state, entry, runtime, chooser, candidates, target.Count, target.UpTo, name, step.Text, Apply);
    }

    /// <summary>A Power Level change is a counter on the VTuber (7.2.0.2 "PL Counters"): it stays until the card leaves.</summary>
    private static void AddPowerLevel(CardInstance card, int delta)
    {
        var counter = card.Counters.FirstOrDefault(c => c.Type == VCardTokens.PowerLevel);
        if (counter is null)
            card.Counters.Add(new Counter(VCardTokens.PowerLevel, delta));
        else
            counter.Add(delta);
        card.Counters.RemoveAll(c => c.Type == VCardTokens.PowerLevel && c.Amount == 0);
    }

    private static void AddToken(CardInstance card, string token, int amount)
    {
        var counter = card.Counters.FirstOrDefault(c => c.Type == token);
        if (counter is null)
            card.Counters.Add(new Counter(token, amount));
        else
            counter.Add(amount);
    }

    /// <summary>
    /// Chooses <paramref name="count"/> cards among the candidates: automatically when there is no choice, through
    /// a question otherwise. Fewer candidates than required: the instruction cannot happen (4.5.1.3, 1.1.0.3).
    /// </summary>
    private StepOutcome ChooseCards(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId chooser,
        IReadOnlyList<CardInstance> candidates, int count, bool upTo, string name, string instruction,
        Action<IReadOnlyList<CardInstance>> apply)
    {
        apply = Targeting5(state, entry, chooser, apply); // [v1] "targets" (VCardRules.Effects.Triggers5.cs)
        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = answer.Select(id => candidates.FirstOrDefault(card => $"card:{card.Id.Value}" == id))
                .Where(card => card is not null).Select(card => card!).ToList();
            if (chosen.Count == 0)
                return upTo ? StepOutcome.Done : StepOutcome.Stop;
            apply(chosen);
            return StepOutcome.Done;
        }

        if (candidates.Count == 0)
            return upTo ? StepOutcome.Done : StepOutcome.Stop;
        if (!upTo && candidates.Count < count)
            return StepOutcome.Stop;
        if (!upTo && candidates.Count == count)
        {
            apply(candidates);
            return StepOutcome.Done;
        }

        var options = candidates.Select(card => new DecisionOption($"card:{card.Id.Value}",
            CardLabel(state, card), card.Id)).ToList();
        var max = Math.Min(count, candidates.Count);
        var prompt = upTo
            ? $"{name}: choose up to {max} targets for \"{instruction}\"."
            : max == 1
                ? $"{name}: choose the target for \"{instruction}\"."
                : $"{name}: choose {max} targets for \"{instruction}\".";
        return Ask(state, entry, runtime, chooser, DecisionKind.ChooseTarget, prompt, options, upTo ? 0 : max, max);
    }

    private string CardLabel(MatchState state, CardInstance card)
    {
        var name = state.Cards.GetDefinition(card.Id).Name;
        return card.Zone.Kind switch
        {
            ZoneKind.ActiveSpot => $"{name} (Active Spot)",
            ZoneKind.Backstage => $"{name} (Backstage Spot {card.Zone.Slot + 1})",
            _ => name,
        };
    }

    private List<CardInstance> HandCandidates(MatchState state, VCardPendingEffect entry, VCardInstruction step, PlayerId discarder) =>
        state.Zone(ZoneId.Of(ZoneKind.Hand, discarder)).Order.Select(state.Cards.Get)
            .Where(card => step.Filter is null || Matches(_catalogue.Require(card.DefinitionId), step.Filter, entry, state))
            .ToList();

    private StepOutcome DiscardFromHand(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId discarder, string name)
    {
        var hand = HandCandidates(state, entry, step, discarder);

        void Discard(IReadOnlyList<CardInstance> chosen)
        {
            foreach (var card in chosen)
            {
                if (Discard9(state, entry, runtime, card)) // [final9] a card returned to the deck is not the one that went
                    entry.Subject = card.Id.Value; // "a Support of the same subtype" reads the card that went
            }
        }

        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = answer.Select(id => hand.FirstOrDefault(card => $"card:{card.Id.Value}" == id))
                .Where(card => card is not null).Select(card => card!).ToList();
            if (HoldDiscard9(state, entry, chosen, answer)) // [final9] the World's discard question first
                return StepOutcome.Waiting;
            Discard(chosen);
            return chosen.Count == step.Amount ? StepOutcome.Done : StepOutcome.Stop; // a card returned instead still paid it
        }

        // 1.1.0.3: "Discard 2 cards ..." with fewer cards in hand does not trigger.
        if (hand.Count < step.Amount)
            return StepOutcome.Stop;
        if (hand.Count == step.Amount)
        {
            if (HoldDiscard9(state, entry, hand)) // [final9]
                return StepOutcome.Waiting;
            Discard(hand);
            return StepOutcome.Done;
        }

        var options = hand.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList();
        var what = step.Filter is null ? "card" : "card";
        var prompt = step.Amount == 1
            ? $"{name}: choose a {what} to discard from your hand."
            : $"{name}: choose {step.Amount} cards to discard from your hand.";
        return Ask(state, entry, runtime, discarder, DecisionKind.ChooseCard, prompt, options, step.Amount, step.Amount);
    }

    private List<CardInstance> SearchCandidates(MatchState state, PlayerId player, VCardCardFilter filter, VCardPendingEffect? entry = null) =>
        state.Zone(ZoneId.Of(ZoneKind.Library, player)).Order.Select(state.Cards.Get)
            .Where(card => Matches(_catalogue.Require(card.DefinitionId), filter, entry, state)).ToList();

    private List<CardInstance> DiscardCandidates(MatchState state, PlayerId player, VCardCardFilter filter, VCardPendingEffect? entry = null) =>
        state.Zone(ZoneId.Of(ZoneKind.Graveyard, player)).Order.Select(state.Cards.Get)
            .Where(card => Matches(_catalogue.Require(card.DefinitionId), filter, entry, state)).ToList();

    /// <summary>
    /// Whether a card matches a search filter. A subtype narrows only the Supports ("an Ally or Mascot" takes every
    /// Mascot and the Allies); "of the same subtype" compares with the card the effect discarded before.
    /// </summary>
    private bool Matches(VCardCard card, VCardCardFilter filter, VCardPendingEffect? entry = null, MatchState? state = null)
    {
        if (!filter.Kinds.Contains(card.Kind))
            return false;
        if (filter.Level is not null && card.PowerLevel != filter.Level)
            return false;
        if (filter.Element is not null && !string.Equals(card.Element, filter.Element, StringComparison.OrdinalIgnoreCase))
            return false;
        if (card.Kind == VCardCardKind.Support && filter.Subtype is { } subtype && EffectTypes.SubtypeOf(card) != subtype)
            return false;
        if (filter.EvolvesFromBackstage)
        {
            // Its lower form must stand on the searching player's Backstage.
            if (entry is null || state is null || card.EvolvesFrom is not { } lower)
                return false;
            var searcher = new PlayerId(entry.Controller);
            if (!Enumerable.Range(0, BackstageSlots).SelectMany(slot => state.Zone(BackstageSlot(searcher, slot)).Order)
                    .Any(id => string.Equals(state.Cards.GetDefinition(id).Id, lower, StringComparison.Ordinal)))
                return false;
        }

        if (filter.SameSubtypeAsSubject)
        {
            if (entry is null || state?.Cards.TryGet(new CardInstanceId(entry.Subject)) is not { } subject)
                return false;
            if (EffectTypes.SubtypeOf(_catalogue.Require(subject.DefinitionId)) != EffectTypes.SubtypeOf(card))
                return false;
        }

        // [cards3] "a Support from your hand of the same subtype" as the card whose play the effect answers.
        if (filter.SameSubtypeAsAnswered)
        {
            if (entry is null || state?.Cards.TryGet(new CardInstanceId(entry.Answered)) is not { } answered)
                return false;
            if (EffectTypes.SubtypeOf(_catalogue.Require(answered.DefinitionId)) != EffectTypes.SubtypeOf(card))
                return false;
        }

        return MatchesChoices5(card, filter, entry, state); // [choices5]
    }

    /// <summary>
    /// Rule 8.2.1: look through the deck, draw one card that meets the condition (it is revealed, 8.2.1.4, and it
    /// counts as drawing, 8.2.1.3), then shuffle (8.2.1.5). No valid card: nothing is drawn (8.2.1.2).
    /// </summary>
    private StepOutcome SearchDeck(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId player, string name)
    {
        var candidates = SearchCandidates(state, player, step.Filter!, entry);
        var library = ZoneId.Of(ZoneKind.Library, player);

        void Take(CardInstance card)
        {
            runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Hand, player));
            entry.Found = card.Id.Value; // [choices5] "that World", "a Support of the same subtype"
            RaiseWatch5(state, VCardWatchEvents.YouDraw, player, null); // [v1] a search is drawing (8.2.1.3)
            runtime.Log($"{state.Player(player).DisplayName} reveals {state.Cards.GetDefinition(card.Id).Name} from their deck.");
        }

        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = candidates.FirstOrDefault(card => answer.Contains($"card:{card.Id.Value}"));
            if (chosen is not null)
                Take(chosen);
            runtime.Shuffle(library);
            return chosen is null ? StepOutcome.Stop : StepOutcome.Done;
        }

        if (candidates.Count == 0)
        {
            runtime.Shuffle(library);
            return StepOutcome.Stop;
        }

        var distinct = candidates.GroupBy(card => card.DefinitionId, StringComparer.Ordinal).Select(group => group.First()).ToList();
        if (distinct.Count == 1)
        {
            Take(distinct[0]);
            runtime.Shuffle(library);
            return StepOutcome.Done;
        }

        var options = distinct.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList();
        return Ask(state, entry, runtime, player, DecisionKind.ChooseCard, $"{name}: choose a card to take from your deck.", options, 1, 1);
    }

    /// <summary>"search your discard pile for a Support": the card goes to its owner's hand, revealed (8.2.1.4).</summary>
    private StepOutcome SearchDiscardPile(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId owner, PlayerId chooser, string name)
    {
        var candidates = DiscardCandidates(state, owner, step.Filter!, entry)
            .OrderBy(card => card.Id.Value == entry.Subject ? 1 : 0) // the card the cost just discarded, last
            .ToList();

        void Take(CardInstance card)
        {
            runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Hand, owner));
            entry.ThatCard5 = card.Id.Value; // [choices5] "The taken card cannot be played until after combat"
            runtime.Log($"{state.Player(owner).DisplayName} takes {state.Cards.GetDefinition(card.Id).Name} from their discard pile.");
        }

        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = candidates.FirstOrDefault(card => answer.Contains($"card:{card.Id.Value}"));
            if (chosen is null)
                return StepOutcome.Stop;
            Take(chosen);
            return StepOutcome.Done;
        }

        if (candidates.Count == 0)
            return StepOutcome.Stop;
        var distinct = candidates.GroupBy(card => card.DefinitionId, StringComparer.Ordinal).Select(group => group.First()).ToList();
        if (distinct.Count == 1)
        {
            Take(distinct[0]);
            return StepOutcome.Done;
        }

        var options = distinct.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList();
        return Ask(state, entry, runtime, chooser, DecisionKind.ChooseCard, $"{name}: choose a card to take from the discard pile.", options, 1, 1);
    }

    /// <summary>The instruction "do the same" repeats: the last search of a discard pile before it.</summary>
    private VCardInstruction? RepeatedInstruction(VCardPendingEffect entry, IReadOnlyList<VCardLine> lines)
    {
        for (var line = Math.Min(entry.Line, lines.Count - 1); line >= 0; line--)
        {
            var steps = lines[line].Steps;
            var limit = line == entry.Line ? entry.Step - 1 : steps.Count - 1;
            for (var step = limit; step >= 0; step--)
            {
                if (steps[step].Kind == VCardInstructionKind.SearchDiscard)
                    return steps[step];
            }
        }

        return null;
    }

    private bool RepeatPossible(MatchState state, VCardPendingEffect entry, PlayerId you)
    {
        var reading = ReadingOf(entry.CardId);
        if (reading.Program is not { } program || RepeatedInstruction(entry, program.Abilities[entry.Ability].Lines) is not { } repeated)
            return false;
        return DiscardCandidates(state, OpponentOf(state, you), repeated.Filter!, entry).Count > 0;
    }

    /// <summary>"your Opp. may do the same with their discard pile": the opponent searches their own pile; they were asked.</summary>
    private StepOutcome RepeatForOpponent(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId you, string name,
        IReadOnlyList<VCardLine> lines)
    {
        if (RepeatedInstruction(entry, lines) is not { } repeated)
            return StepOutcome.Stop;
        var opponent = OpponentOf(state, you);
        return SearchDiscardPile(state, entry, repeated, runtime, opponent, opponent, name);
    }

    /// <summary>Burn or Fracture "any VT spot": an Opponent's board spot only (8.2.7.1), one status kind per spot (8.2.7.5).</summary>
    private StepOutcome SpotStatus(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, PlayerId opponent, string name)
    {
        var token = step.Token!;
        var pool = state.Player(opponent).Resources;
        var spots = VtuberZones(opponent)
            .Where(spot => !step.Occupied || state.Zone(spot).Count > 0) // "any spot a VT is on"
            .Where(spot => VCardTokens.SpotStatuses.All(other => other == token || pool[VCardTokens.SpotKey(other, spot)] == 0))
            .Where(spot => token != VCardTokens.Burn || pool[VCardTokens.SpotKey(token, spot)] == 0) // 8.1 Burn: no stacking.
            .ToList();

        void Apply(ZoneId spot)
        {
            pool.Add(VCardTokens.SpotKey(token, spot), 1);
            Applied5(state, you, token); // [v1] "For each unique status effect you applied this turn"
            entry.EventSpot = VCardTokens.SpotKey(token, spot); // [cards3] the spot a status window names
        }

        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = spots.FirstOrDefault(spot => answer.Contains(SpotOptionId(spot)));
            if (chosen == default)
                return StepOutcome.Stop;
            Apply(chosen);
            return StepOutcome.Done;
        }

        if (spots.Count == 0)
            return StepOutcome.Stop;
        if (spots.Count == 1)
        {
            Apply(spots[0]);
            return StepOutcome.Done;
        }

        // The occupied spots first: a status on an empty spot waits for a VTuber, one under a VTuber works now.
        var ordered = spots.OrderBy(spot => state.Zone(spot).Count > 0 ? 0 : 1).ThenBy(spot => spot.Kind == ZoneKind.ActiveSpot ? 0 : 1)
            .ThenBy(spot => spot.Slot).ToList();
        var options = ordered.Select(spot => new DecisionOption(SpotOptionId(spot), SpotLabel(state, spot))).ToList();
        return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose a board spot for \"{step.Text}\".", options, 1, 1);
    }

    private static string SpotOptionId(ZoneId spot) =>
        spot.Kind == ZoneKind.ActiveSpot ? "spot:active" : $"spot:backstage:{spot.Slot}";

    private string SpotLabel(MatchState state, ZoneId spot)
    {
        var occupant = state.Zone(spot).Order.Select(id => state.Cards.GetDefinition(id).Name).FirstOrDefault();
        if (spot.Kind == ZoneKind.ActiveSpot)
            return occupant is null ? "Opponent's Active Spot (empty)" : $"Opponent's Active Spot ({occupant})";
        return occupant is null ? $"Opponent's Backstage Spot {spot.Slot + 1} (empty)" : $"Opponent's Backstage Spot {spot.Slot + 1} ({occupant})";
    }

    /// <summary>Rule 8.2.2.1/8.2.2.3: swapping two VTubers moves both; Exalt costs one PL per token on a move (8.1).</summary>
    private StepOutcome SwapVts(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var vts = entry.DecisionId == 0 ? Movable6(state, runtime, OwnVts(state, you)) : OwnVts(state, you).Where(vt => !Anchored6(state, vt)).ToList(); // [final6]
        return ChooseCards(state, entry, runtime, you, vts, 2, false, name, step.Text, chosen =>
        {
            if (chosen.Count != 2)
                return;
            var (first, second) = (chosen[0], chosen[1]);
            var (firstSpot, secondSpot) = (first.Zone, second.Zone);
            MoveVt(state, runtime, first, secondSpot);
            MoveVt(state, runtime, second, firstSpot);
            entry.Moved = [first.Id.Value, second.Id.Value]; // [choices5] "1 of them", "both VT's that moved this way"
        });
    }

    /// <summary>
    /// "remove a status effect" (8.2.7.7: one token): the resolving player picks one, theirs first (they hurt), then
    /// the opponent's. Removing one from an opponent's VTuber or spot is remembered for "If you removed ...".
    /// </summary>
    private StepOutcome RemoveStatus(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId you, PlayerId opponent,
        string name, string text)
    {
        var options = new List<(string Id, string Label, Action Remove, bool Opponents)>();
        foreach (var player in new[] { you, opponent })
        {
            foreach (var vt in OwnVts(state, player))
            {
                foreach (var token in VCardTokens.VtStatuses.Where(token => vt.CounterTotal(token) > 0))
                {
                    var card = vt;
                    options.Add(($"status:{card.Id.Value}:{token}", $"{CardLabel(state, card)}: {token["vcard:".Length..]}",
                        () => AddToken(card, token, -1), player == opponent));
                }
            }

            foreach (var spot in VtuberZones(player))
            {
                foreach (var token in VCardTokens.SpotStatuses.Where(token => state.Player(player).Resources[VCardTokens.SpotKey(token, spot)] > 0))
                {
                    var (owner, place, key) = (player, spot, VCardTokens.SpotKey(token, spot));
                    var label = spot.Kind == ZoneKind.ActiveSpot
                        ? $"{state.Player(owner).DisplayName}'s Active Spot: {token["vcard:".Length..]}"
                        : $"{state.Player(owner).DisplayName}'s Backstage Spot {spot.Slot + 1}: {token["vcard:".Length..]}";
                    options.Add(($"spot:{owner.Value}:{key}", label, () => state.Player(owner).Resources.Add(key, -1), player == opponent));
                }
            }
        }

        void Apply(string id)
        {
            var option = options.First(candidate => candidate.Id == id);
            option.Remove();
            foreach (var vt in state.Cards.All().Where(card => IsVtSpot(card.Zone)))
                vt.Counters.RemoveAll(counter => VCardTokens.VtStatuses.Contains(counter.Type) && counter.Amount <= 0);
            if (option.Opponents)
                entry.RemovedOpponentStatus = true;
            BumpTurn(state, you, "removed-status");
            StatusOptionDiscarded5(state, you, id); // [final]
        }

        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = options.Select(option => option.Id).FirstOrDefault(answer.Contains);
            if (chosen is null)
                return StepOutcome.Stop;
            Apply(chosen);
            return StepOutcome.Done;
        }

        if (options.Count == 0)
            return StepOutcome.Stop;
        if (options.Count == 1)
        {
            Apply(options[0].Id);
            return StepOutcome.Done;
        }

        return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose the status effect for \"{text}\".",
            options.Select(option => new DecisionOption(option.Id, option.Label)).ToList(), 1, 1);
    }

    /// <summary>
    /// Spends Coins (8.1 Coin Pile: "When a Player triggers an Effect with Coins, that Player discards the Coins that
    /// were spent"): an exact number, or up to a number the player picks. The spent number is the tally the "for
    /// each Coin spent" after it reads, and spending any is what "If you do" asks.
    /// </summary>
    private StepOutcome SpendCoins(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var pool = state.Player(you).Resources;
        var available = pool[VCardTokens.Coins];

        void Spend(int coins)
        {
            pool.Add(VCardTokens.Coins, -coins);
            entry.Tally = coins;
            if (coins > 0)
            {
                BumpTurn(state, you, "spent-coins");
                RaiseWatch5(state, VCardWatchEvents.SpendCoins, you, null); // [v1] "This Mascot Unlocks when you spend Coins"
            }
        }

        if (!step.Any)
        {
            if (available < step.Amount)
            {
                entry.Tally = 0;
                return StepOutcome.Stop;
            }

            Spend(step.Amount);
            return StepOutcome.Done;
        }

        var max = Math.Min(available, step.Amount);
        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = answer.Select(id => int.TryParse(id.StartsWith("coins:", StringComparison.Ordinal) ? id[6..] : id, out var n) ? n : 0)
                .FirstOrDefault();
            Spend(Math.Clamp(chosen, 0, max));
            entry.Did = entry.Tally > 0;
            return StepOutcome.Done;
        }

        if (max <= 0)
        {
            entry.Tally = 0;
            entry.Did = false;
            return StepOutcome.Done;
        }

        // Most first: the stock answer (the first option) spends everything the instruction allows.
        var options = Enumerable.Range(0, max + 1).Reverse()
            .Select(n => new DecisionOption($"coins:{n}", n == 1 ? "1 Coin" : $"{n} Coins", Amount: n)).ToList();
        return Ask(state, entry, runtime, you, DecisionKind.ChooseAmount, $"{name}: how many Coins do you spend for \"{step.Text}\"?",
            options, 1, 1);
    }

    /// <summary>
    /// The printed words of one alternative. "Discard the top card of their deck and 1 card from their hand" runs as two
    /// instructions of which the second carries the whole clause; the part it contains is not said twice.
    /// </summary>
    private static string AlternativeText(IReadOnlyList<VCardInstruction> alternative) =>
        string.Join(", ", alternative.Select(instruction => instruction.Text)
            .Where((text, index) => !alternative.Where((other, at) => at != index && other.Text.Length > text.Length).Any(other => other.Text.Contains(text, StringComparison.OrdinalIgnoreCase))));

    /// <summary>"Your Opp. chooses to either X or Y": the opponent picks; the picked alternative runs, they choose its targets.</summary>
    private StepOutcome Choose(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you,
        string name, IReadOnlyList<VCardLine> lines)
    {
        var alternatives = step.Alternatives!;
        var chooser = step.Chooser == VCardSide.Opponent ? OpponentOf(state, you) : you;
        if (entry.Alternative < 0)
        {
            if (entry.DecisionId == 0)
            {
                // In quotation marks: it is the card's own wording, not a sentence of this program.
                var options = alternatives.Select((alternative, index) => new DecisionOption($"choice:{index}", $"\"{AlternativeText(alternative)}\"")).ToList();
                return Ask(state, entry, runtime, chooser, DecisionKind.ChooseOne, $"{name}: choose one for \"{step.Text}\".", options, 1, 1);
            }

            var answer = TakeAnswer(entry);
            entry.Alternative = answer.Count > 0 && answer[0].StartsWith("choice:", StringComparison.Ordinal)
                                && int.TryParse(answer[0][7..], out var picked) && picked >= 0 && picked < alternatives.Count ? picked : 0;
            entry.AlternativeStep = 0;
            runtime.Log($"{state.Player(chooser).DisplayName} chooses: {AlternativeText(alternatives[entry.Alternative])}.");
        }

        var chosen = alternatives[entry.Alternative];
        while (entry.AlternativeStep < chosen.Count)
        {
            var inner = CountedAlternative(state, entry, chosen[entry.AlternativeStep] with { Chooser = step.Chooser }, you); // [choices5] Surge's X
            var outcome = Perform(state, entry, inner, runtime, you, name, lines);
            if (outcome == StepOutcome.Waiting)
                return outcome;
            entry.AlternativeStep++;
            entry.Done = 0;
            entry.EventStage = 0;
            if (outcome == StepOutcome.Stop)
                break;
        }

        return StepOutcome.Done;
    }

    /// <summary>
    /// "Reveal the top 3 cards of your deck" (8.3.13: shown to the opponent) or "Look at the top 3 cards" (only the
    /// resolving player sees them). The cards stay on top of the deck, in order, until the instructions after it
    /// place them; whatever nobody places stays there.
    /// </summary>
    private StepOutcome RevealTop(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you,
        PlayerId opponent, string name, IReadOnlyList<VCardLine> lines)
    {
        var owner = step.Side == VCardSide.Opponent ? opponent : you;
        var library = ZoneId.Of(ZoneKind.Library, owner);

        // The looking player has seen the cards (the question below); they stay on top in their order.
        if (entry.DecisionId != 0)
        {
            TakeAnswer(entry);
            return StepOutcome.Done;
        }

        // 8.2.10.1: an empty deck that must be interacted with costs every VTuber one Power Level, then the discard pile
        // becomes the deck.
        if (state.Zone(library).IsEmpty && !HandleEmptyLibrary(state, runtime, owner))
            return StepOutcome.Stop;

        entry.Revealed = state.Zone(library).Order.Take(step.Amount).Select(id => id.Value).ToList();
        entry.RevealedOwner = owner.Value;
        var names = entry.Revealed.Select(id => state.Cards.GetDefinition(new CardInstanceId(id)).Name).ToList();
        var looker = step.Private && step.Chooser == VCardSide.Opponent ? opponent : you; // [choices5] "Your Opp. looks at ..."
        var whose = owner == looker ? "their" : $"{state.Player(owner).DisplayName}'s";
        if (step.Private)
            runtime.Log($"{state.Player(looker).DisplayName} looks at the top {names.Count} card(s) of {whose} deck.");
        else
            runtime.Log($"{state.Player(you).DisplayName} reveals the top {names.Count} card(s) of {whose} deck: {string.Join(", ", names)}.");
        if (names.Count == 0)
            return StepOutcome.Stop;

        // "Look at the top card of your Opp's deck." with nothing placing it: the looking player alone must see the
        // card, and the view hides a deck - so the cards are shown in a question only that player receives (Core
        // filters PlayerView.PendingDecisions by player). A placing instruction after it asks with the cards as
        // options anyway.
        if (step.Private && !PlacementFollows(entry, lines))
        {
            var seen = string.Join(", ", names);
            var prompt = owner == looker
                ? $"{name}: you look at the top of your deck: {seen}."
                : $"{name}: you look at the top of {state.Player(owner).DisplayName}'s deck: {seen}.";
            return Ask(state, entry, runtime, looker, DecisionKind.ChooseOne, prompt, [new DecisionOption("ok", "OK")], 1, 1);
        }

        return StepOutcome.Done;
    }

    /// <summary>Whether an instruction after the current one places the revealed or looked-at cards.</summary>
    private static bool PlacementFollows(VCardPendingEffect entry, IReadOnlyList<VCardLine> lines)
    {
        static bool Places(VCardInstruction step) =>
            step.Kind is VCardInstructionKind.RevealedToHand or VCardInstructionKind.RevealedDiscard or VCardInstructionKind.RevealedToBottom
                or VCardInstructionKind.RevealedToTop or VCardInstructionKind.RevealedShuffle or VCardInstructionKind.RevealedToTopOrBottom
                or VCardInstructionKind.RevealedDiscardOrTop
            || (step.Alternatives?.Any(alternative => alternative.Any(Places)) ?? false);

        for (var index = entry.Line; index < lines.Count; index++)
        {
            var steps = lines[index].Steps.Concat(lines[index].OnFail ?? []);
            if (steps.Skip(index == entry.Line ? entry.Step + 1 : 0).Any(Places))
                return true;
        }

        return false;
    }

    /// <summary>The revealed cards still on top of their deck and waiting for a place, in order.</summary>
    private List<CardInstance> WaitingRevealed(MatchState state, VCardPendingEffect entry)
    {
        var library = ZoneId.Of(ZoneKind.Library, new PlayerId(entry.RevealedOwner));
        entry.Revealed.RemoveAll(id => state.Cards.TryGet(new CardInstanceId(id)) is not { } card || card.Zone != library);
        return entry.Revealed.Select(id => state.Cards.Get(new CardInstanceId(id))).ToList();
    }

    /// <summary>Puts revealed cards where the instruction says: hand, discard pile, bottom, back on top, shuffled in.</summary>
    private StepOutcome PlaceRevealed(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, PlayerId opponent, string name)
    {
        var owner = new PlayerId(entry.RevealedOwner);
        var library = ZoneId.Of(ZoneKind.Library, owner);
        var waiting = WaitingRevealed(state, entry);
        var chooser = step.Chooser == VCardSide.Opponent ? opponent : you;
        var matching = step.Filter is null ? waiting : waiting.Where(card => Matches(_catalogue.Require(card.DefinitionId), step.Filter)).ToList();
        matching = OrderRevealedFor(state, matching, chooser, owner, step); // [choices5] the opponent places the player's cards

        // [final9] True when the World's discard question holds the discard (before any card is placed; the instruction runs again to here).
        bool Place(IReadOnlyList<CardInstance> cards, IReadOnlyList<string>? replay = null)
        {
            if (step.Kind == VCardInstructionKind.RevealedDiscard
                && HoldDiscard9(state, entry, cards.Skip(DrawsInsteadCount9(state, you, owner)).ToList(), replay))
                return true;
            foreach (var card in cards)
            {
                entry.Revealed.Remove(card.Id.Value);
                switch (step.Kind)
                {
                    case VCardInstructionKind.RevealedToHand:
                        runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Hand, owner));
                        break;
                    case VCardInstructionKind.RevealedDiscard:
                        if (!DrawnInstead5(state, runtime, you, card.Id) // [v1] the lead's reading: a revealed card of the deck counts
                            && !Discard9(state, entry, runtime, card))
                            break; // [final9] returned to the deck instead: not discarded, not counted
                        DiscardedFromOpp5(state, you, card.Id); // [v1]
                        entry.Tally++;
                        entry.Subject = card.Id.Value;
                        break;
                    case VCardInstructionKind.RevealedToBottom:
                        state.Zone(library).Remove(card.Id);
                        state.Zone(library).InsertAtBottom(card.Id);
                        break;
                }
            }

            return false;
        }

        switch (step.Kind)
        {
            case VCardInstructionKind.RevealedToTop:
                entry.Revealed.Clear(); // they are on top already, in their order
                return StepOutcome.Done;

            case VCardInstructionKind.RevealedShuffle:
                entry.Revealed.Clear();
                runtime.Shuffle(library);
                return StepOutcome.Done;

            case VCardInstructionKind.RevealedToTopOrBottom or VCardInstructionKind.RevealedDiscardOrTop:
            {
                var discardOption = step.Kind == VCardInstructionKind.RevealedDiscardOrTop;
                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry);
                    var card = waiting.FirstOrDefault();
                    if (card is not null && answer.Contains("discard") && !DrawsInstead9(state, you, card.Id)
                        && HoldDiscard9(state, entry, [card], answer)) // [final9] the World's discard question before the card leaves the revealed ones
                        return StepOutcome.Waiting;
                    if (card is not null)
                    {
                        entry.Revealed.Remove(card.Id.Value);
                        if (answer.Contains("bottom"))
                        {
                            state.Zone(library).Remove(card.Id);
                            state.Zone(library).InsertAtBottom(card.Id);
                        }
                        else if (answer.Contains("discard"))
                        {
                            if (DrawnInstead5(state, runtime, you, card.Id) // [v1]
                                || Discard9(state, entry, runtime, card)) // [final9] or returned to the deck instead
                                DiscardedFromOpp5(state, you, card.Id); // [v1]
                        }
                    }

                    waiting = WaitingRevealed(state, entry);
                }

                if (waiting.Count == 0)
                    return StepOutcome.Done;

                var next = waiting[0];
                var label = state.Cards.GetDefinition(next.Id).Name;
                DecisionOption[] options = discardOption
                    ? [new DecisionOption("top", "Put it back on top"), new DecisionOption("discard", "Discard it")]
                    : [new DecisionOption("top", "Top of the deck"), new DecisionOption("bottom", "Bottom of the deck")];
                return Ask(state, entry, runtime, chooser, DecisionKind.ChooseOne, $"{name}: {label} - \"{step.Text}\".", options, 1, 1);
            }
        }

        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = matching.Where(card => answer.Contains($"card:{card.Id.Value}")).ToList();
            return Place(chosen, answer) ? StepOutcome.Waiting : StepOutcome.Done;
        }

        if (step.Kind == VCardInstructionKind.RevealedDiscard)
            entry.Tally = 0;

        if (step.Rest)
            return Place(matching) ? StepOutcome.Waiting : StepOutcome.Done;

        var self = step.Optional || step.Any;
        var count = step.Any ? matching.Count : Math.Min(step.Amount, matching.Count);
        if (matching.Count == 0)
            return self ? StepOutcome.Done : StepOutcome.Stop;
        if (!self && matching.Count <= count)
            return Place(matching) ? StepOutcome.Waiting : StepOutcome.Done;

        var verb = step.Kind switch
        {
            VCardInstructionKind.RevealedToHand => "take into the hand",
            VCardInstructionKind.RevealedDiscard => "discard",
            _ => "put on the bottom of the deck",
        };
        var prompt = self
            ? $"{name}: choose up to {count} of the revealed cards to {verb} (\"{step.Text}\")."
            : count == 1
                ? $"{name}: choose the revealed card to {verb} (\"{step.Text}\")."
                : $"{name}: choose {count} of the revealed cards to {verb} (\"{step.Text}\").";
        var choices = matching.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList();
        return Ask(state, entry, runtime, chooser, DecisionKind.ChooseCard, prompt, choices, self ? 0 : count, count);
    }

    // ------------------------------------------------------------------------------------------ questions

    private StepOutcome Ask(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId chooser, DecisionKind kind,
        string prompt, IReadOnlyList<DecisionOption> options, int min, int max)
    {
        var id = runtime.NewDecisionId();
        entry.DecisionId = id.Value;
        entry.Answer = null;
        state.AddPendingDecision(new DecisionRequest(id, chooser, kind, prompt, options, min, max, abilityId: "vcard:effect"));
        return StepOutcome.Waiting;
    }

    private static List<string> TakeAnswer(VCardPendingEffect entry)
    {
        var answer = entry.Answer ?? [];
        entry.Answer = null;
        entry.DecisionId = 0;
        return answer;
    }

    private ActionResult ValidateAnswer(MatchState state, ApplyDecisionAction answer)
    {
        if (Effects(state) is not { Queue.Count: > 0 } context || context.Queue[0].DecisionId != answer.Request.Id.Value)
            return ActionResult.Rejected("No VCard effect is waiting for this answer.");

        // The question the rules asked, not the copy the action carries: an answer is checked against the options
        // that were offered and the player who was asked.
        if (state.FindPendingDecision(answer.Request.Id) is not { } asked)
            return ActionResult.Rejected("No VCard effect is waiting for this answer.");
        if (answer.Player != asked.Player)
            return ActionResult.Rejected("Only the player who was asked may answer.");
        var known = asked.Options.Select(option => option.Id).ToHashSet(StringComparer.Ordinal);
        if (answer.Answer.SelectedOptionIds.Any(id => !known.Contains(id)))
            return ActionResult.Rejected("The answer names an option the question did not offer.");
        return ActionResult.AcceptedResult;
    }

    private void ExecuteAnswer(MatchState state, ApplyDecisionAction answer, IEffectRuntime runtime)
    {
        var validation = ValidateAnswer(state, answer);
        if (!validation.Accepted)
        {
            _lastDecision = DecisionValidation.Fail(validation.Error ?? "The answer was refused.");
            return;
        }

        var shape = DecisionValidator.Validate(state.FindPendingDecision(answer.Request.Id) ?? answer.Request, answer.Answer);
        if (!shape.Success)
        {
            _lastDecision = shape;
            return;
        }

        _lastDecision = DecisionValidation.Ok;
        var head = Effects(state)!.Queue[0];
        head.Answer = answer.Answer.SelectedOptionIds.ToList();

        // MatchEngine removes the answered request after Execute; a follow-up question asked while resuming must
        // not be confused with it, so the old one goes now.
        state.RemovePendingDecision(answer.Request.Id);
        Pump(state, runtime);
    }
}

public sealed partial class VCardRules
{
    // ------------------------------------------------------------------------------------------ Power Level terms

    private CardInstance? ActiveInstance(MatchState state, PlayerId player) =>
        state.Zone(ActiveSpot(player)).Order.Select(state.Cards.Get).FirstOrDefault();

    /// <summary>PL counters (7.2.0.2) and Food tokens (8.1 Feed: +1 PL each).</summary>
    private static int CounterLevel(CardInstance? card) =>
        card is null ? 0 : card.CounterTotal(VCardTokens.PowerLevel) + card.CounterTotal(VCardTokens.Food);

    /// <summary>8.1 Burn: a VTuber on a Burned spot has -2 PL while it stays there.</summary>
    private static int StatusLevel(MatchState state, CardInstance? card)
    {
        if (card is null || !IsVtSpot(card.Zone) || card.Zone.Owner is not { } owner)
            return 0;
        return state.Player(owner).Resources[VCardTokens.SpotKey(VCardTokens.Burn, card.Zone)] > 0 ? -2 : 0;
    }

    /// <summary>The static Power Level effects that apply to one VTuber, by where they come from.</summary>
    private readonly record struct StaticShare(int Allies, int Worlds, int Passives)
    {
        public int Total => Allies + Worlds + Passives;
    }

    /// <summary>
    /// Every conditional-ongoing Power Level effect (4.4.1.5) that applies to one VTuber right now: printed "+N PL"
    /// of Allies (4.1.3.5), of the Active World (4.1.4.3: it affects both players) and of Passive VTubers and Mascots
    /// on either side, each with its keyword gates and "While/If" condition read against the board.
    /// </summary>
    /// <remarks>
    /// <b>No effect reads another one.</b> A static whose condition reads a Power Level ("If this VT has at least 15
    /// PL") reads it without the static effects, otherwise two such cards would define each other's value. The rules
    /// do not order static effects; reading conditions on the level before them is the one order without a loop.
    /// </remarks>
    private StaticShare StaticBonus(MatchState state, CardInstance? vt)
    {
        if (vt is null || !IsVtSpot(vt.Zone) || _inStatics)
            return default;

        _inStatics = true;
        try
        {
            var (allies, worlds, passives) = (0, 0, 0);
            var sources = state.Players.SelectMany(player => BoardInOrder(state, player.Id)).Concat(ActiveWorld(state)).ToList();
            foreach (var source in sources)
            {
                var programId = source.Zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage or ZoneKind.AttachedSupport
                ? ProgramIdOf(source) // [cards3] an attached copy runs the copied Ally's static effects
                : source.DefinitionId;
                if (ReadingOf(programId).Program is not { } program)
                    continue;

                var you = YouOf(state, source);
                var probe = new VCardPendingEffect { Source = source.Id.Value, CardId = programId, Controller = you.Value };
                foreach (var line in program.With(VCardTrigger.Static).SelectMany(ability => ability.Lines))
                {
                    if (!line.Gates.All(gate => GateHolds(state, gate, you, source, probe)))
                        continue;
                    if (line.Condition is { } condition && !ConditionHolds(state, condition, you, source, probe))
                        continue;

                    foreach (var step in line.Steps.Where(step => step.Kind == VCardInstructionKind.PowerLevel && step.Target is not null))
                    {
                        if (!StaticTargets(state, step.Target!, you, source).Any(target => target.Id == vt.Id))
                            continue;
                        var amount = step.Amount * (step.Count is { } count ? CountValue(state, probe, count, you) : 1);
                        switch (source.Zone.Kind)
                        {
                            case ZoneKind.AttachedSupport: allies += amount; break;
                            case ZoneKind.WorldZone: worlds += amount; break;
                            default: passives += amount; break;
                        }
                    }
                }
            }

            return new StaticShare(allies, worlds, passives);
        }
        finally
        {
            _inStatics = false;
        }
    }

    /// <summary>The VTubers a fixed target phrase names for a source ("this VT", "your Active VT", "all VT's ...").</summary>
    private List<CardInstance> StaticTargets(MatchState state, VCardTarget target, PlayerId you, CardInstance? source)
    {
        var self = ThisVt(state, source);
        IEnumerable<CardInstance> pool;
        switch (target.Place)
        {
            case VCardPlace.This:
                pool = self is null ? [] : [self];
                break;
            case VCardPlace.Adjacent:
                pool = self is null ? [] : AdjacentVts(state, self).ToList();
                break;
            default:
            {
                var opponent = OpponentOf(state, you);
                var players = target.Side switch
                {
                    VCardSide.You => new[] { you },
                    VCardSide.Opponent => new[] { opponent },
                    _ => new[] { you, opponent },
                };
                pool = players.SelectMany(player => target.Place switch
                {
                    VCardPlace.Active => [ActiveSpot(player)],
                    VCardPlace.Backstage => Enumerable.Range(0, BackstageSlots).Select(slot => BackstageSlot(player, slot)),
                    _ => VtuberZones(player),
                }).SelectMany(zone => state.Zone(zone).Order).Select(state.Cards.Get).ToList();
                break;
            }
        }

        return pool.Where(card => !target.Other || self is null || card.Id != self.Id)
            .Where(card => TargetMatches(state, target, card, self))
            .Where(card => !HidesFrom(card, you, target)) // [rules hook] 6.1.1.6e: VCardRules.Setup.cs
            .ToList();
    }

    /// <summary>The printed bonus of the supported Allies attached to this side's Active VTuber (4.1.3.5).</summary>
    private int AllyBonus(MatchState state, PlayerId player) => StaticBonus(state, ActiveInstance(state, player)).Allies;

    /// <summary>The Active World's static effects for one VTuber (4.1.4.3: it affects both players).</summary>
    private int WorldBonus(MatchState state, CardInstance? vt) => StaticBonus(state, vt).Worlds;

    /// <summary>Passive VTubers' and Mascots' static effects for one VTuber (4.4.1.5).</summary>
    private int PassiveBonus(MatchState state, CardInstance? vt) => StaticBonus(state, vt).Passives;
}
