// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;
using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>The event a Reinforcement answers (4.1.3.6a: "All Reinforcements have a condition to trigger their Effect").</summary>
public enum VCardReinforcementEvent
{
    /// <summary>"When/After your Opp. plays a &lt;kind&gt;" (also "two Boosts / a second Ally in the same turn").</summary>
    Plays,

    /// <summary>"When/After your Opp. Locks a VT or Ally" (6.2.2.2g).</summary>
    Locks,

    /// <summary>[cards3] "When your Opp. attempts to move or swap the position of a VT they control" - before the move.</summary>
    MovesOrSwaps,

    /// <summary>[cards3] "After your Opp. swaps the position of VT's they control" - after the swap.</summary>
    Swaps,

    /// <summary>[cards3] "When your Opp. applies a status effect" - the status is there to be moved.</summary>
    AppliesStatus,

    /// <summary>[cards3] "After your Opp. Buffs a VT they control".</summary>
    Buffs,

    /// <summary>[cards3] "After your Opp. reveals 1 or more cards from their deck" - while the revealed cards wait for a place.</summary>
    Reveals,

    /// <summary>[cards3] "After your Opp. triggers a Snap or an Echo" - before that effect resolves.</summary>
    TriggersSnapOrEcho,

    /// <summary>[cards3] "After your Opp. Crits" - their coins are flipped and not yet read.</summary>
    Crits,
}

/// <summary>
/// The printed head of a Reinforcement: which event of the opponent's it answers, and whether it resolves before that
/// event finishes ("When", 4.6.6.2) or after it ("After", 4.6.6.3; the default of 4.6.6.4).
/// </summary>
/// <param name="Event">What the opponent did.</param>
/// <param name="Before">4.6.6.2: a "When" Reinforcement resolves before the event it answers.</param>
/// <param name="Kind">For <see cref="VCardReinforcementEvent.Plays"/>: the card kind played, or null for any.</param>
/// <param name="Subtype">For a Support named by its subtype ("a Boost"): only that subtype.</param>
/// <param name="Count">"two Boosts in the same turn", "a second Ally": the play of that number this turn; 1 otherwise.</param>
/// <param name="Rest">The effect after the head, for the reader.</param>
/// <param name="WithEffectType">"plays a card with a Passive": only a card that has that Effect Type (round 4, cards3).</param>
/// <param name="VtOnly">"attempts to Lock a VT they control": a Lock of a VTuber only, not of an Ally (round 4, cards3).</param>
/// <remarks>
/// <b>This is the timing layer's vocabulary, not the effect reader's.</b> The reader reads what a Reinforcement does
/// (the rest of the sentence, with its ordinary vocabulary); this record says when it may be played. [cards3] Besides the
/// Turn Actions it reads the effect events 4.6.3.1 lets a Reinforcement answer ("or Effect being triggered"): a move or
/// swap, a status applied, a Buff, a reveal, a triggered Snap or Echo, a Crit - a window opened while that effect
/// resolves (VCardRules.Effects.Cards3.cs, OpenEffectWindow). A head naming another event is not read here, and the card
/// stays refused with that sentence as the reason.
/// </remarks>
public sealed record VCardReinforcementHead(
    VCardReinforcementEvent Event,
    bool Before,
    VCardCardKind? Kind,
    VCardSupportSubtype? Subtype,
    int Count,
    string Rest,
    VCardEffectType? WithEffectType = null,
    bool VtOnly = false)
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    // The comma after the head is sometimes missing in print ("When your Opp. plays a Reinforcement you may ...").
    private static readonly Regex PlaysHead = new(
        @"^(?<when>When|After) your Opp\. plays (?:a|an) (?<what>Mascot|Ally|Boost|Support|World|Reinforcement|VT)(?:,\s*|\s+(?=you\b))(?<rest>.+)$",
        Options);

    private static readonly Regex PlaysCountHead = new(
        @"^(?<when>When|After) your Opp\. plays (?:two (?<many>Boosts|Allies|Supports|Mascots|Worlds|Reinforcements|VT's)|a second (?<what>Boost|Ally|Support|Mascot|World|Reinforcement|VT)) in the same turn,\s*(?<rest>.+)$",
        Options);

    private static readonly Regex LocksHead = new(@"^(?<when>When|After) your Opp\. Locks a VT or Ally,\s*(?<rest>.+)$", Options);

    // Round 4 (cards3): "When your Opp. attempts to Lock a VT they control, ..." (Green Gang) - the Lock turn action of a VTuber.
    private static readonly Regex AttemptsLockHead = new(@"^(?<when>When|After) your Opp\. attempts to Lock a VT they control,\s*(?<rest>.+)$", Options);

    // Round 4 (cards3): "After your Opp. plays a card with a Passive, ..." (Energy Feedback) - any card kind with that Effect Type.
    private static readonly Regex PlaysWithTypeHead = new(
        @"^(?<when>When|After) your Opp\. plays a card with (?:a|an) (?<type>Passive|Snap|Lock|Echo),\s*(?<rest>.+)$", Options);

    /// <summary>[cards3] The effect events a Reinforcement may answer while an effect resolves (4.6.3.1), by their printed head.</summary>
    private static readonly (Regex Head, VCardReinforcementEvent Event)[] EffectHeads =
    [
        (new Regex(@"^(?<when>When|After) your Opp\. attempts to move or swap the position of a VT they control,\s*(?<rest>.+)$", Options),
            VCardReinforcementEvent.MovesOrSwaps),
        (new Regex(@"^(?<when>When|After) your Opp\. swaps the position of VT['\u2019]s they control,\s*(?<rest>.+)$", Options), VCardReinforcementEvent.Swaps),
        (new Regex(@"^(?<when>When|After) your Opp\. applies a status effect,\s*(?<rest>.+)$", Options), VCardReinforcementEvent.AppliesStatus),
        (new Regex(@"^(?<when>When|After) your Opp\. Buffs a VT they control,\s*(?<rest>.+)$", Options), VCardReinforcementEvent.Buffs),
        (new Regex(@"^(?<when>When|After) your Opp\. reveals (?:1|one) or more cards from their deck,\s*(?<rest>.+)$", Options),
            VCardReinforcementEvent.Reveals),
        (new Regex(@"^(?<when>When|After) your Opp\. triggers a Snap or an Echo,\s*(?<rest>.+)$", Options), VCardReinforcementEvent.TriggersSnapOrEcho),
        (new Regex(@"^(?<when>When|After) your Opp\. Crits,\s*(?<rest>.+)$", Options), VCardReinforcementEvent.Crits),
    ];

    /// <summary>
    /// The head names the VTuber of its event, so "that VT" in the rest has an antecedent: a VTuber played, or a VTuber
    /// or Ally Locked.
    /// </summary>
    /// <remarks>[v1] Lead decision (r1223): after an Ally is Locked, "that VT" is the VTuber the Ally is attached to - the Lock item's
    /// subject (LockWithQueue) - so a Lock of a VT or an Ally names a VTuber either way.</remarks>
    public bool NamesVt => Event == VCardReinforcementEvent.Locks || Kind == VCardCardKind.Vt;

    /// <summary>Reads the head of a Reinforcement's first sentence, or null when it names no event the rules watch.</summary>
    public static VCardReinforcementHead? Read(string sentence)
    {
        ArgumentNullException.ThrowIfNull(sentence);
        var text = sentence.Trim().TrimEnd('.');

        if (LocksHead.Match(text) is { Success: true } locks)
            return new VCardReinforcementHead(VCardReinforcementEvent.Locks, IsWhen(locks), null, null, 1, locks.Groups["rest"].Value);

        foreach (var (regex, effectEvent) in EffectHeads)
        {
            if (regex.Match(text) is { Success: true } effect)
                return new VCardReinforcementHead(effectEvent, IsWhen(effect), null, null, 1, effect.Groups["rest"].Value);
        }

        if (AttemptsLockHead.Match(text) is { Success: true } attempt)
            return new VCardReinforcementHead(VCardReinforcementEvent.Locks, IsWhen(attempt), VCardCardKind.Vt, null, 1,
                attempt.Groups["rest"].Value, VtOnly: true);

        if (PlaysWithTypeHead.Match(text) is { Success: true } typed)
            return new VCardReinforcementHead(VCardReinforcementEvent.Plays, IsWhen(typed), null, null, 1, typed.Groups["rest"].Value,
                Enum.Parse<VCardEffectType>(typed.Groups["type"].Value, ignoreCase: true));

        if (PlaysCountHead.Match(text) is { Success: true } counted)
        {
            var word = counted.Groups["many"].Success ? Singular(counted.Groups["many"].Value) : counted.Groups["what"].Value;
            var (kind, subtype) = KindOf(word);
            return new VCardReinforcementHead(VCardReinforcementEvent.Plays, IsWhen(counted), kind, subtype, 2, counted.Groups["rest"].Value);
        }

        if (PlaysHead.Match(text) is { Success: true } plays)
        {
            var (kind, subtype) = KindOf(plays.Groups["what"].Value);
            return new VCardReinforcementHead(VCardReinforcementEvent.Plays, IsWhen(plays), kind, subtype, 1, plays.Groups["rest"].Value);
        }

        return null;
    }

    /// <summary>The head of a card's printed text (its first sentence), or null.</summary>
    public static VCardReinforcementHead? OfCard(VCardCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return card.Text is { } text && VCardEffectReader.Sentences(text) is [var first, ..] ? Read(first) : null;
    }

    private static bool IsWhen(Match match) => string.Equals(match.Groups["when"].Value, "When", StringComparison.OrdinalIgnoreCase);

    private static string Singular(string word) => word.ToLowerInvariant() switch
    {
        "allies" => "Ally",
        "vt's" => "VT",
        var other => other.TrimEnd('s', 'S'),
    };

    private static (VCardCardKind? Kind, VCardSupportSubtype? Subtype) KindOf(string word) => word.ToLowerInvariant() switch
    {
        "mascot" => (VCardCardKind.Mascot, null),
        "world" => (VCardCardKind.World, null),
        "vt" => (VCardCardKind.Vt, null),
        "support" => (VCardCardKind.Support, null),
        "ally" => (VCardCardKind.Support, VCardSupportSubtype.Ally),
        "boost" => (VCardCardKind.Support, VCardSupportSubtype.Boost),
        "reinforcement" => (VCardCardKind.Support, VCardSupportSubtype.Reinforcement),
        _ => (null, null),
    };
}

/// <summary>
/// The Queue of 4.6.4 while it is open: what was played or done, bottom first, who holds priority, and whether it is
/// resolving. Kept in the effect context (<see cref="VCardEffectContext.Timing"/>), so a snapshot taken while a player
/// considers a response restores the open Queue.
/// </summary>
public sealed class VCardTiming
{
    /// <summary>The items, bottom first; the top (last) resolves first (4.6.4.7).</summary>
    public List<VCardQueueItem> Items { get; set; } = new();

    /// <summary>The seat holding priority in the Queue (4.6.4.3).</summary>
    public int Priority { get; set; }

    /// <summary>That seat has taken an action since it received priority (4.6.4.5 / 4.6.4.6).</summary>
    public bool Acted { get; set; }

    /// <summary>Priority was passed without an action: the items resolve, top down (4.6.4.6-7).</summary>
    public bool Resolving { get; set; }

    /// <summary>[cards3] A window opened while an effect resolves: a response stopped the event it answers ("stop them from moving").</summary>
    public bool Stopped { get; set; }

    /// <summary>[cards3] A response made the Crit it answers be attempted again ("they must attempt that Crit again").</summary>
    public bool Recrit { get; set; }
}

/// <summary>One card played or action taken on the Queue; its effects are held until it resolves.</summary>
public sealed class VCardQueueItem
{
    /// <summary><c>play</c>, <c>reinforcement</c>, <c>lock</c> or <c>discard-three</c>.</summary>
    public string Kind { get; set; } = "play";

    /// <summary>The card played or Locked (0 for the discard-three turn action).</summary>
    public long Card { get; set; }

    /// <summary>The seat that played it or took the action.</summary>
    public int Player { get; set; }

    /// <summary>For a play: it was an evolution (4.1.1.3b), from this printed level.</summary>
    public bool Evolved { get; set; }

    public int FromLevel { get; set; }

    /// <summary>Which play of its subtype (or kind) this turn it is, for "two Boosts in the same turn".</summary>
    public int Ordinal { get; set; } = 1;

    /// <summary>"that VT" for a Reinforcement answering it: the VTuber played or Locked.</summary>
    public long Subject { get; set; }

    /// <summary>
    /// [cards3] For a Reinforcement: the card of the item it answers - "it"/"its" in its effect (Reaper's "cancel its effect",
    /// Doppelganger's "a copy of it").
    /// </summary>
    public long Answered { get; set; }

    /// <summary>
    /// [cards3] Cancelled (8.3.4): the card was discarded without triggering its effect; when the item resolves it still
    /// counts as played (8.2.3.4, 8.3.4.2) - and a cancelled Lock ("that VT does not Lock") does nothing at all.
    /// </summary>
    public bool Cancelled { get; set; }

    /// <summary>[cards3] An effect event (<c>event:...</c>): the revealed cards still waiting on top of their owner's deck.</summary>
    public List<long> Revealed { get; set; } = new();

    /// <summary>[cards3] The owner of <see cref="Revealed"/>.</summary>
    public int RevealedOwner { get; set; }

    /// <summary>[cards3] A status event: the token applied, and for a spot status the spot key (<see cref="VCardTokens.SpotKey"/>).</summary>
    public string? Token { get; set; }

    /// <summary>[cards3] How many tokens of <see cref="Token"/> the event applied ("Decay ... by 2": two).</summary>
    public int TokenCount { get; set; } = 1;

    public string? Spot { get; set; }

    /// <summary>[cards3] A triggered Snap or Echo: the program and ability that triggered ("copy its effect").</summary>
    public string? ProgramId { get; set; }

    public int Ability { get; set; }
}

/// <summary>
/// Timing (4.6): the Queue, Priority, Snap and Reinforcement speed. Rules version 10.
/// </summary>
/// <remarks>
/// <para>
/// <b>The model.</b> A Turn Action of the active player - playing a card (4.6.2: a played card's effect is at Snap
/// speed), Locking a card, discarding three - begins the Queue (4.6.4.1) with that card or action as its first item, its
/// effects held, and priority goes to the opponent (4.6.2.2, 4.6.4.2). The player with priority may play Reinforcements
/// whose condition names an item the other player put on the Queue (4.6.3.1, 4.6.4.3-4); each goes on top (4.6.3.2), a
/// "When" Reinforcement above everything, an "After" one directly below the item it answers (4.6.6). A player who
/// acted and has nothing more to play passes priority to the other (4.6.4.5); a player who passes without an action
/// starts the resolution (4.6.4.6): the items resolve top down (4.6.4.7), each completely - its questions included -
/// before the next, and then the active player has priority again (4.6.5.3).
/// </para>
/// <para>
/// <b>Kept fast.</b> A player who could play no Reinforcement right now is passed for automatically, without a click and
/// without a view in between: in the common case (nobody holds a Reinforcement for the event) a play resolves exactly as
/// it did before the Queue existed. The price is the one every digital card game with auto-pass pays: that the opponent
/// was given priority at all tells the active player that the opponent holds a Reinforcement that answers the event.
/// </para>
/// <para>
/// <b>What has no window.</b> The plays "as if" of the Reveal Phase (6.1.1.6b), effects triggered while something
/// resolves (4.6.3.1 "or Effect being triggered": a Crit, a reveal, a status applied, a swap) and Immediate speed
/// (4.6.1: the only two cards that print "immediately" copy another card and are refused by the reader). Reinforcements
/// whose head names such an event stay refused with their first sentence as the reason.
/// </para>
/// </remarks>
public sealed partial class VCardRules
{
    private const string ItemPlay = "play";
    private const string ItemReinforcement = "reinforcement";
    private const string ItemLock = "lock";
    private const string ItemDiscardThree = "discard-three";

    private static VCardTiming? Timing(MatchState state) => Effects(state)?.Timing;

    /// <summary>
    /// [cards3] The window players respond in: one opened while an effect resolves (<see cref="VCardEffectContext.Interrupt"/>),
    /// else the Queue a Turn Action began.
    /// </summary>
    private static VCardTiming? Window(MatchState state) => Effects(state) is { } context ? context.Interrupt ?? context.Timing : null;

    /// <summary>A Queue waits for the player with priority to respond or pass.</summary>
    private static bool WindowOpen(MatchState state) => Window(state) is { Resolving: false };

    /// <summary>True while a pass answers a Queue (4.6.4.5) instead of ending a phase.</summary>
    public static bool AwaitsResponse(MatchState state) => WindowOpen(state);

    /// <summary>[cards3] A window opened while an effect resolves waits for a response (the effect is paused meanwhile).</summary>
    private static bool InterruptOpen(MatchState state) => Effects(state)?.Interrupt is { Resolving: false };

    /// <summary>The head of a card in hand that is a Reinforcement whose effect runs; null for everything else.</summary>
    private VCardReinforcementHead? ReinforcementHead(CardInstance card)
    {
        if (_catalogue.Find(card.DefinitionId) is not { Kind: VCardCardKind.Support } printed
            || EffectTypes.SubtypeOf(printed) != VCardSupportSubtype.Reinforcement
            || !ReadingOf(printed.Id).Supported)
            return null;
        return VCardReinforcementHead.OfCard(printed);
    }

    /// <summary>Whether a Reinforcement's head names this item of the other player's.</summary>
    private bool Answers(MatchState state, VCardReinforcementHead head, VCardQueueItem item)
    {
        if (state.Cards.TryGet(new CardInstanceId(item.Card)) is not { } card || _catalogue.Find(card.DefinitionId) is not { } printed)
            return false;

        switch (head.Event)
        {
            case VCardReinforcementEvent.Plays:
                if (item.Kind is not (ItemPlay or ItemReinforcement))
                    return false;
                if (head.Kind is { } kind && printed.Kind != kind)
                    return false;
                if (head.Subtype is { } subtype && EffectTypes.SubtypeOf(printed) != subtype)
                    return false;
                if (head.WithEffectType is { } type && !HasEffectType(printed, type))
                    return false;
                return head.Count <= 1 || item.Ordinal == head.Count;

            case VCardReinforcementEvent.Locks:
                return item.Kind == ItemLock
                       && (printed.Kind == VCardCardKind.Vt || (!head.VtOnly && EffectTypes.SubtypeOf(printed) == VCardSupportSubtype.Ally));

            // [cards3] Effects being triggered (4.6.3.1): the effect event the item names.
            case VCardReinforcementEvent.MovesOrSwaps:
                return item.Kind == EventMoveAttempt;
            case VCardReinforcementEvent.Swaps:
                return item.Kind == EventSwap;
            case VCardReinforcementEvent.AppliesStatus:
                return item.Kind == EventStatus;
            case VCardReinforcementEvent.Buffs:
                return item.Kind == EventBuff;
            case VCardReinforcementEvent.Reveals:
                return item.Kind == EventReveal && item.Revealed.Count > 0;
            case VCardReinforcementEvent.TriggersSnapOrEcho:
                return item.Kind == EventSnapOrEcho;
            case VCardReinforcementEvent.Crits:
                return item.Kind == EventCrit;

            default:
                return false;
        }
    }

    /// <summary>
    /// [cards3] Whether a played card "has" an Effect Type: a VTuber or Mascot by its label (an evolution by its PL8's,
    /// 4.1.1.3g), an Ally by a "Lock:"/"Passive:" section of its text (4.1.3.5b), a World a Passive (4.1.4.4: "Worlds have a
    /// Passive Effect, unless specified otherwise"), a Boost or Reinforcement none.
    /// </summary>
    private bool HasEffectType(VCardCard printed, VCardEffectType type)
    {
        var program = printed;
        while (program is { Kind: VCardCardKind.Vt, PowerLevel: > 8, EvolvesFrom: { } lower })
            program = _catalogue.Require(lower);
        return program.Kind switch
        {
            VCardCardKind.Vt or VCardCardKind.Mascot => EffectTypes.EffectTypeOf(program) == type,
            VCardCardKind.World => type == VCardEffectType.Passive,
            VCardCardKind.Support => EffectTypes.SubtypeOf(program) == VCardSupportSubtype.Ally && program.Text is { } text
                                     && text.Contains($"{type}:", StringComparison.Ordinal),
            _ => false,
        };
    }

    /// <summary>
    /// The Reinforcements a player could play onto these items now, each with the item it answers (the most recent one
    /// the other player put on the Queue).
    /// </summary>
    private List<(CardInstance Card, VCardReinforcementHead Head, VCardQueueItem Item)> ResponsesTo(MatchState state, PlayerId player,
        IReadOnlyList<VCardQueueItem> items)
    {
        var responses = new List<(CardInstance, VCardReinforcementHead, VCardQueueItem)>();

        // 4.6.4.4 "Players must still abide by the Support limit if it applies": the active player's Reinforcements count
        // towards their two Supports (4.1.3.2); the opponent's do not (4.1.3.3).
        if (player == state.ActivePlayer && SupportsCounted5(state, player) >= SupportCap5(state, player))
            return responses; // [v1] a standing "can only play 1 Support" lowers the limit (VCardRules.Effects.Triggers5.cs)

        // [cards3] Shift D: "You cannot play another Reinforcement this turn."
        if (TurnCount(state, player, NoReinforcementsFact) > 0)
            return responses;

        foreach (var card in state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.Select(state.Cards.Get))
        {
            if (ReinforcementHead(card) is not { } head)
                continue;
            var item = items.LastOrDefault(candidate => candidate.Player != player.Value && Answers(state, head, candidate));
            if (item is not null)
                responses.Add((card, head, item));
        }

        return responses;
    }

    private List<(CardInstance Card, VCardReinforcementHead Head, VCardQueueItem Item)> Responses(MatchState state, PlayerId player) =>
        Window(state) is { } timing ? ResponsesTo(state, player, timing.Items) : [];

    /// <summary>
    /// Rule 4.6.4.1-2: a card played or an action taken begins the Queue and the opponent gains priority. When the
    /// opponent could play nothing in response they pass at once (4.6.4.6) and the item resolves now.
    /// </summary>
    private void BeginQueue(MatchState state, VCardQueueItem item, IEffectRuntime runtime)
    {
        var opponent = OpponentOf(state, new PlayerId(item.Player));
        if (ResponsesTo(state, opponent, [item]).Count == 0)
        {
            ResolveItem(state, item, runtime);
            return;
        }

        Queue(state); // the context that carries the Queue
        Effects(state)!.Timing = new VCardTiming { Items = [item], Priority = opponent.Value };
        state.PriorityPlayer = opponent;
    }

    /// <summary>The play of a card from hand as a Queue item (8.2.3.1: it is on the board already, its effects are held).</summary>
    private VCardQueueItem PlayItem(MatchState state, CardInstance card, VCardCard printed, bool evolved, int fromLevel)
    {
        var player = state.ActivePlayer;
        var key = EffectTypes.SubtypeOf(printed) is { } subtype ? PlayedKindPrefix + subtype : PlayedKindPrefix + printed.Kind;
        return new VCardQueueItem
        {
            Kind = ItemPlay,
            Card = card.Id.Value,
            Player = player.Value,
            Evolved = evolved,
            FromLevel = fromLevel,
            Ordinal = TurnCount(state, player, key) + 1,
            Subject = printed.Kind == VCardCardKind.Vt ? card.Id.Value : 0,
        };
    }

    /// <summary>Resolves one item: the held effects of the card or action (4.6.4.7).</summary>
    private void ResolveItem(MatchState state, VCardQueueItem item, IEffectRuntime runtime)
    {
        var player = new PlayerId(item.Player);
        if (item.Kind == ItemDiscardThree)
        {
            Queue(state).Add(new VCardPendingEffect { Kind = DiscardThreeStep, Controller = item.Player });
            Pump(state, runtime);
            return;
        }

        if (state.Cards.TryGet(new CardInstanceId(item.Card)) is not { } card)
            return;

        switch (item.Kind)
        {
            case ItemPlay:
                OnCardPlayed(state, card, _catalogue.Require(card.DefinitionId), runtime, item.Evolved, item.FromLevel,
                    cancelled: item.Cancelled);
                break;

            case ItemReinforcement:
                // A Reinforcement that left the Queue (discarded by another effect meanwhile) does nothing; one that was
                // cancelled (8.3.4, already discarded) still counts as played (8.3.4.2).
                if (item.Cancelled)
                    OnCardPlayed(state, card, _catalogue.Require(card.DefinitionId), runtime, evolved: false, by: player, cancelled: true);
                else if (card.Zone.Kind == ZoneKind.AttachedSupport)
                    OnCardPlayed(state, card, _catalogue.Require(card.DefinitionId), runtime, evolved: false, by: player, subject: item.Subject,
                        answered: item.Answered);
                break;

            case ItemLock:
                // [cards3] "that VT does not Lock" (a cancelled Lock): no Lock happened, no Lock effect, no history.
                if (item.Cancelled)
                    break;
                RecordLock(state, player, card);
                RaiseWatch5(state, VCardWatchEvents.Lock, player, card, before: true); // [v1] the Lock watchers (4.6.6)
                Enqueue(state, card, VCardTrigger.OnLock, player, firstPlayed: false);
                RaiseWatch5(state, VCardWatchEvents.Lock, player, card, before: false);
                Pump(state, runtime);
                break;
        }
    }

    /// <summary>
    /// [cards3] 8.3.4.1: a card on the Queue is cancelled - discarded at once without triggering its effect; its item stays
    /// and, when it resolves, the card still counts as played (8.3.4.2). A Lock item is undone: the card Unlocks.
    /// </summary>
    private bool CancelQueued(MatchState state, IEffectRuntime runtime, long card)
    {
        var item = new[] { Effects(state)?.Interrupt, Timing(state) }.Where(timing => timing is not null)
            .SelectMany(timing => timing!.Items).LastOrDefault(candidate => candidate.Card == card && !candidate.Cancelled);
        if (item is null || state.Cards.TryGet(new CardInstanceId(card)) is not { } instance)
            return false;

        item.Cancelled = true;
        if (item.Kind == ItemLock)
        {
            instance.IsTapped = false;
            return true;
        }

        if (instance.Zone.Kind != ZoneKind.Graveyard)
            runtime.MoveCard(instance.Id, ZoneId.Of(ZoneKind.Graveyard, instance.Owner));
        runtime.Log($"{state.Cards.GetDefinition(instance.Id).Name} is cancelled.");
        return true;
    }

    /// <summary>Rule 6.2.2.2g with the Queue: the card is Locked now, its Lock effect is held until the Queue resolves.</summary>
    private void LockWithQueue(MatchState state, ActivateAbilityAction action, IEffectRuntime runtime)
    {
        var card = state.Cards.Get(action.Card);
        var subject = IsVtSpot(card.Zone) ? card : ThisVt(state, card);
        var item = new VCardQueueItem { Kind = ItemLock, Card = card.Id.Value, Player = action.Player.Value, Subject = subject?.Id.Value ?? 0 };
        if (ResponsesTo(state, OpponentOf(state, action.Player), [item]).Count == 0)
        {
            ExecuteLock(state, action, runtime);
            return;
        }

        card.IsTapped = true;
        runtime.Log($"{state.Cards.GetDefinition(card.Id).Name} is Locked.");
        Queue(state);
        Effects(state)!.Timing = new VCardTiming { Items = [item], Priority = OpponentOf(state, action.Player).Value };
        state.PriorityPlayer = OpponentOf(state, action.Player);
    }

    /// <summary>Rule 6.2.2.2a: the turn action is taken; it begins the Queue like any Turn Action (4.6.4.1).</summary>
    private void TakeDiscardThree(MatchState state, TakeSpecialAction action, IEffectRuntime runtime)
    {
        runtime.Log($"{state.Player(action.Player).DisplayName} discards three cards to draw two.");
        BeginQueue(state, new VCardQueueItem { Kind = ItemDiscardThree, Player = action.Player.Value }, runtime);
    }

    /// <summary>
    /// Rule 4.6.4.4: the player with priority plays a Reinforcement onto the Queue - on top for "When", below the item it
    /// answers for "After" (4.6.6). With nothing more to play, priority passes to the opponent (4.6.4.5).
    /// </summary>
    private void PlayResponse(MatchState state, PlayCardAction play, IEffectRuntime runtime)
    {
        var timing = Window(state)!;
        var player = play.Player;
        var (card, head, answered) = Responses(state, player).First(response => response.Card.Id == play.Card);

        // On the Queue: a played Support waits beside its player's Active VTuber until it resolves, then it is
        // discarded (4.1.3.4c; the discard comes with its effect, OnCardPlayed).
        runtime.MoveCard(card.Id, AttachedZone(player));
        if (player == state.ActivePlayer)
        {
            state.Player(player).Resources.Set(SupportsPlayedKey, state.Player(player).Resources[SupportsPlayedKey] + 1);
            ReinforcementCounted5(state, player); // [v1] "Reinforcements do not count towards the Support Limit"
            BumpTurn(state, player, TurnActionKey);
        }

        runtime.Log($"{state.Player(player).DisplayName} plays {state.Cards.GetDefinition(card.Id).Name} in response.");
        var item = new VCardQueueItem
        {
            Kind = ItemReinforcement,
            Card = card.Id.Value,
            Player = player.Value,
            Subject = answered.Subject,
            Answered = answered.Card,
            Ordinal = TurnCount(state, player, PlayedKindPrefix + VCardSupportSubtype.Reinforcement) + 1,
        };

        if (head.Before)
            timing.Items.Add(item);
        else
            timing.Items.Insert(timing.Items.IndexOf(answered), item);

        timing.Acted = true;
        if (Responses(state, player).Count == 0)
            GivePriority(state, OpponentOf(state, player));
    }

    /// <summary>4.6.4.5-6: a pass after an action hands priority over; a pass without one starts the resolution.</summary>
    private void PassInQueue(MatchState state)
    {
        var timing = Window(state)!;
        if (!timing.Acted)
        {
            StartResolving(state);
            return;
        }

        GivePriority(state, OpponentOf(state, new PlayerId(timing.Priority)));
    }

    /// <summary>Priority goes to a player; one who could play nothing passes at once, without an action (4.6.4.6).</summary>
    private void GivePriority(MatchState state, PlayerId to)
    {
        var timing = Window(state)!;
        timing.Priority = to.Value;
        timing.Acted = false;
        state.PriorityPlayer = to;
        if (Responses(state, to).Count == 0)
            StartResolving(state);
    }

    private void StartResolving(MatchState state)
    {
        var window = Window(state)!;
        window.Resolving = true;
        state.PriorityPlayer = state.ActivePlayer;

        // [cards3] A window opened while an effect resolves: its responses resolve now, top down, before that effect goes
        // on (4.6.3.2: they are on top of the Queue) - an interrupt step at the head of the effect queue (InterruptStep).
        if (ReferenceEquals(window, Effects(state)?.Interrupt))
            Queue(state).Insert(0, new VCardPendingEffect { Kind = InterruptStep });
    }

    /// <summary>
    /// Rule 4.6.4.7: the Queue resolves top down; each item's effects resolve completely (their questions included)
    /// before the next item. Then the Queue is gone and the active player has priority (4.6.5.3).
    /// </summary>
    private void ContinueQueue(MatchState state, IEffectRuntime runtime)
    {
        for (var guard = 0; guard < 1_000; guard++)
        {
            if (Timing(state) is not { Resolving: true } timing || EffectsPending(state))
                return;

            if (timing.Items.Count == 0)
            {
                var context = Effects(state)!;
                context.Timing = null;
                state.PriorityPlayer = state.ActivePlayer;
                // [merge fix] The context stays while it carries this or last turn's history (as in PumpQueue and OnTurnStarted).
                if (context is { Queue.Count: 0, Turn.Count: 0, LastTurn.Count: 0, HoldsLedger5: false })
                    state.PhaseContext = null;
                return;
            }

            var item = timing.Items[^1];
            timing.Items.RemoveAt(timing.Items.Count - 1);
            ResolveItem(state, item, runtime);
        }

        throw new InvalidOperationException("The VCard Queue did not resolve after 1,000 items.");
    }

    /// <summary>What the player with priority may do while the Queue waits: pass, or play a Reinforcement that answers it.</summary>
    private IReadOnlyList<LegalAction> WindowOffers(MatchState state, PlayerId player)
    {
        var timing = Window(state)!;
        if (player.Value != timing.Priority)
            return [];

        var offers = new List<LegalAction> { new(new PassPriorityAction { Player = player }, "Pass") };
        foreach (var (card, _, _) in Responses(state, player))
        {
            var name = state.Cards.GetDefinition(card.Id).Name;
            offers.Add(new LegalAction(new PlayCardAction { Card = card.Id, Player = player }, $"Play {name}", name));
        }

        return offers;
    }

    private ActionResult ValidateInWindow(MatchState state, GameAction action)
    {
        var timing = Window(state)!;
        if (action.Player.Value != timing.Priority)
            return ActionResult.Rejected("Your opponent holds priority in the Queue; only they may act now (4.6.5.1).");

        return action switch
        {
            PassPriorityAction => ActionResult.AcceptedResult,
            PlayCardAction play when Responses(state, play.Player).Any(response => response.Card.Id == play.Card) => ActionResult.AcceptedResult,
            PlayCardAction => ActionResult.Rejected(
                "While the Queue waits, only a Reinforcement whose condition is met can be played (4.6.3.1, 4.6.4.3)."),
            _ => ActionResult.Rejected("While the Queue waits, a player may only play a Reinforcement or pass (4.6.4.3)."),
        };
    }

    /// <summary>Rule 6.2.2.2a's preconditions; offered with a plain caption when they hold.</summary>
    private ActionResult ValidateDiscardThree(MatchState state, TakeSpecialAction action)
    {
        if (!string.Equals(action.PermissionId, DiscardThreeDrawTwoId, StringComparison.Ordinal))
            return ActionResult.Rejected($"VCard has no special action '{action.PermissionId}'.");
        if (action.Player != state.ActivePlayer)
            return ActionResult.Rejected("Only the active player may take a Turn Action (6.2.2.1).");
        if (state.Phase != PhaseMain)
            return ActionResult.Rejected("Rule 6.2.2.2a: discarding three cards to draw two is a Main Phase Turn Action.");
        if (TurnCount(state, action.Player, TurnActionKey) > 0)
            return ActionResult.Rejected("Rule 6.2.2.2a: this Turn Action is only allowed when no other Turn Action was taken this turn.");
        if (state.Zone(ZoneId.Of(ZoneKind.Hand, action.Player)).Count < 3)
            return ActionResult.Rejected("Rule 6.2.2.2a: three cards in hand are needed to discard three.");
        return ActionResult.AcceptedResult;
    }
}
