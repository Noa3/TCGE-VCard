// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// A reusable effect component. Cards are composed from these instead of per-card
/// <c>if (cardId == ...)</c> branches, so one implementation serves thousands of cards.
/// </summary>
public interface IEffect
{
    string Id { get; }

    string Describe();
}

/// <summary>Base class for effect components that need engine access while resolving.</summary>
public abstract class EffectComponent : IEffect
{
    public abstract string Id { get; }

    public abstract string Describe();

    public abstract void Resolve(EffectContext ctx);
}

/// <summary>Everything an effect may touch. Deliberately narrow: no rendering, no networking, no IO.</summary>
public sealed class EffectContext
{
    public EffectContext(MatchState state, PlayerId controller, AbilityResolution resolution, IEffectRuntime runtime)
    {
        State = state;
        Controller = controller;
        Resolution = resolution;
        Runtime = runtime;
    }

    public MatchState State { get; }

    public PlayerId Controller { get; }

    public AbilityResolution Resolution { get; }

    /// <summary>
    /// The only sanctioned way to change state. Effects never write to <see cref="MatchState"/>
    /// directly, so every mutation is event-emitting and therefore replay-verifiable.
    /// </summary>
    public IEffectRuntime Runtime { get; }

    /// <summary>Targets chosen for this resolution, indexed by their target slot (0-based).</summary>
    public IReadOnlyList<CardInstanceId> Targets => Resolution.Targets;

    public CardInstance? TargetOrNull(int index) =>
        Targets.Count > index && Targets[index].IsValid && !Resolution.IsLostTarget(Targets[index]) ? State.Cards.TryGet(Targets[index]) : null;

    /// <summary>
    /// The choice the controller made at a given index, or empty when they did not choose one.
    /// </summary>
    /// <summary>Stack items chosen as targets, indexed by their target slot (0-based).</summary>
    public IReadOnlyList<StackItemId> StackTargets => Resolution.StackTargets;

    /// <summary>Chosen player identities, separate from physical-card and stack-item targets.</summary>
    public IReadOnlyList<PlayerId> PlayerTargets => Resolution.PlayerTargets;

    /// <summary>A living selected player, or null for an absent, unknown or departed recipient.</summary>
    public PlayerState? PlayerTargetOrNull(int index) =>
        index >= 0 && index < PlayerTargets.Count && PlayerTargets[index].IsValid
            ? State.Players.FirstOrDefault(player => player.Id == PlayerTargets[index] && !player.HasLost)
            : null;

    /// <summary>
    /// The stack entry targeted at an index, or null when that slot is empty or stale.
    /// </summary>
    /// <remarks>
    /// Null when the item has left the stack, which is the normal case for a target that has already
    /// resolved or been countered. An effect that needs the item says so rather than acting on
    /// whatever happens to be on top of the stack now.
    /// </remarks>
    public StackEntry? StackTargetOrNull(int index) =>
        Resolution.StackTargets.Count > index && Resolution.StackTargets[index].IsValid
            ? State.Stack.FirstOrDefault(e => e.Id == Resolution.StackTargets[index])
            : null;

    public string ChosenModeOrEmpty(int index) =>
        Resolution.ChosenModes.Count > index ? Resolution.ChosenModes[index] : string.Empty;

    public void Log(string message) => Resolution.Log.Add(message);
}

/// <summary>Requirement an effect must satisfy before or during resolution.</summary>
public interface ICondition
{
    bool IsMet(EffectContext ctx);

    string Describe();
}

/// <summary>Small, composable conditions. Games add their own concrete conditions.</summary>
public sealed class AlwaysCondition : ICondition
{
    public bool IsMet(EffectContext ctx) => true;

    public string Describe() => "always";
}

public sealed class PredicateCondition : ICondition
{
    private readonly Func<EffectContext, bool> _predicate;

    public PredicateCondition(string description, Func<EffectContext, bool> predicate)
    {
        DescribeText = description;
        _predicate = predicate;
    }

    public bool IsMet(EffectContext ctx) => _predicate(ctx);

    public string Describe() => DescribeText;

    private string DescribeText { get; }
}

/// <summary>
/// Something a spell or ability can point at. Target legality is resolved by the rules module,
/// because only the game knows what may legally be targeted (creature, any target, etc.).
/// </summary>
public interface ITargetSpec
{
    string Describe();

    /// <summary>Enumerates every currently legal target for a player, for UI and bot use.</summary>
    IReadOnlyList<CardInstanceId> GetLegalTargets(MatchState state, PlayerId chooser);
}

/// <summary>Single required target.</summary>
public sealed class TargetSpec : ITargetSpec
{
    public TargetSpec(string description, Func<MatchState, CardInstanceId, bool> isLegal, int count = 1)
    {
        if (count < 1)
            throw new ArgumentOutOfRangeException(nameof(count));
        DescribeText = description;
        IsLegal = isLegal;
        Count = count;
    }

    /// <summary>A target whose legality depends on the player choosing it, not the turn owner.</summary>
    public TargetSpec(string description, Func<MatchState, PlayerId, CardInstanceId, bool> isLegal, int count = 1)
        : this(description, (_, _) => throw new InvalidOperationException(
            "A chooser-dependent target requires an explicit chooser."), count)
    {
        _chooserIsLegal = isLegal;
    }

    public bool RequiresChooser => _chooserIsLegal is not null;

    public int Count { get; }

    private string DescribeText { get; }

    private Func<MatchState, CardInstanceId, bool> IsLegal { get; }
    private readonly Func<MatchState, PlayerId, CardInstanceId, bool>? _chooserIsLegal;

    public IReadOnlyList<CardInstanceId> GetLegalTargets(MatchState state, PlayerId chooser) =>
        state.Cards.All()
            .Where(c => IsLegalTarget(state, c.Id, chooser))
            .Select(c => c.Id)
            .ToList();

    public string Describe() => Count == 1 ? DescribeText : $"{Count} x {DescribeText}";

    /// <summary>Validates context-free targets; chooser-dependent targets require the explicit overload.</summary>
    public bool IsLegalTarget(MatchState state, CardInstanceId id) => IsLegal(state, id);

    public bool IsLegalTarget(MatchState state, CardInstanceId id, PlayerId chooser) =>
        _chooserIsLegal?.Invoke(state, chooser, id) ?? IsLegal(state, id);
}

/// <summary>Targets an item on the stack rather than a card in a zone.</summary>
/// <remarks>
/// A separate spec because the legal targets are not cards at all. "Counter target spell" is
/// answered from the stack, and the only way to express that in the existing model would be to fake
/// a card for every spell on the stack - which then has to be kept in step with the real spell, and
/// a counter that targets a fake card whose real spell has already resolved is a counter that
/// appears to do nothing.
/// </remarks>
public sealed class StackTargetSpec : ITargetSpec
{
    public StackTargetSpec(string description, Func<MatchState, StackEntry, bool>? filter = null,
        Func<MatchState, PlayerId, StackEntry, bool>? chooserFilter = null)
    {
        DescribeText = description;
        Filter = filter;
        ChooserFilter = chooserFilter;
    }

    private string DescribeText { get; }

    /// <summary>
    /// Which items on the stack are legal targets, when the card's own text narrows the choice.
    /// </summary>
    /// <remarks>
    /// Null for "any item on the stack", which is what Counterspell's "target spell" means. A card
    /// that narrows it - Negate's "counter target noncreature spell" - supplies a filter, and the
    /// narrowing belongs here rather than in the effect: the effect runs after the target is chosen,
    /// so a filter in the effect would be a check that happens too late to protect the choice.
    /// </remarks>
    private Func<MatchState, StackEntry, bool>? Filter { get; }

    /// <summary>A chooser-relative narrowing ("target triggered ability you control"): both filters must pass.</summary>
    private Func<MatchState, PlayerId, StackEntry, bool>? ChooserFilter { get; }

    /// <summary>
    /// Items on the stack a chooser may target.
    /// </summary>
    /// <remarks>
    /// A player's own spell is a legal target (CR 608.2b) unless the card says otherwise, and this
    /// is the card that says otherwise, so nothing is filtered out here: the ability's own condition
    /// is where "target opponent's spell" belongs.
    /// </remarks>
    public IReadOnlyList<StackItemId> GetLegalStackTargets(MatchState state, PlayerId chooser)
    {
        // A player's own spell is a legal target (CR 608.2b) unless the card says otherwise. Nothing
        // is filtered on ownership here: "target opponent's spell" is a condition the card has to
        // state, and a card that does not get to counter its controller's own spell.
        return state.Stack.Where(e => (Filter is null || Filter(state, e))
            && (ChooserFilter is null || ChooserFilter(state, chooser, e))).Select(e => e.Id).ToList();
    }

    public IReadOnlyList<CardInstanceId> GetLegalTargets(MatchState state, PlayerId chooser) =>
        Array.Empty<CardInstanceId>();

    public string Describe() => DescribeText;
}

/// <summary>Targeting any one of several groups; used by modal and "choose one" cards.</summary>
public sealed class MultiTargetSpec : ITargetSpec
{
    private readonly IReadOnlyList<ITargetSpec> _options;

    public MultiTargetSpec(params ITargetSpec[] options) => _options = options;

    public IReadOnlyList<ITargetSpec> Options => _options;

    public IReadOnlyList<CardInstanceId> GetLegalTargets(MatchState state, PlayerId chooser) =>
        _options.SelectMany(o => o.GetLegalTargets(state, chooser)).Distinct().ToList();

    public string Describe() => string.Join(" or ", _options.Select(o => o.Describe()));
}

/// <summary>Base for all abilities: activated, triggered, or static.</summary>
/// <summary>
/// Stands in for an ability a game module could not rebuild from a snapshot.
/// </summary>
/// <remarks>
/// <para>
/// Exists because <c>AbilityResolution.Ability</c> is not optional: every other part of a
/// resolution can be restored without the module, and a null there would turn a snapshot from a
/// different engine into a null reference in the middle of a game.
/// </para>
/// <para>
/// It does nothing and says what it is. A stack entry whose ability is unreadable is still on the
/// stack, still resolves, and resolves into an entry that logs that it could not be read. Silently
/// doing nothing would be the one thing a log cannot explain; being loud about it is what makes it
/// findable in a replay from another engine version.
/// </para>
/// </remarks>
public sealed class PlaceholderAbility : ICardAbility
{
    public static PlaceholderAbility Instance { get; } = new();

    public string Id => "unreadable-ability";

    public string Name => "Unreadable ability";

    public string Text => "This ability could not be rebuilt from the snapshot.";

    public IReadOnlyList<ICost> Costs => Array.Empty<ICost>();

    public IReadOnlyList<ITargetSpec> Targets => Array.Empty<ITargetSpec>();

    public IReadOnlyList<IEffect> Effects => new[] { new UnreadableAbilityEffect() };
}

public interface ICardAbility
{
    string Id { get; }

    string Name { get; }

    string Text { get; }

    IReadOnlyList<ICost> Costs { get; }

    IReadOnlyList<ITargetSpec> Targets { get; }

    IReadOnlyList<IEffect> Effects { get; }
}

/// <summary>Player-activated ability: may be used whenever its timing permits (for example a tap or a paid cost).</summary>
public sealed class ActivatedAbility : ICardAbility
{
    public ActivatedAbility(
        string id,
        string name,
        IReadOnlyList<ICost> costs,
        IReadOnlyList<ITargetSpec> targets,
        IReadOnlyList<IEffect> effects,
        string text = "",
        bool canActivateOnSelf = true,
        IReadOnlyList<ICondition>? activation = null,
        bool isManaAbility = false)
    {
        Id = id;
        Name = name;
        // The caller's lists are copied, not adopted. A caller that keeps its own array and writes
        // into it after the card was registered - a test fixture, a host that reuses one array for
        // two abilities, a registration helper - would otherwise be changing the program a running
        // match already certified: measured with a paid damage spell whose effect array was
        // replaced after the match started, leaving the targeted creature alive with the mana spent.
        Costs = costs.ToArray();
        Targets = targets.ToArray();
        Effects = effects.ToArray();
        Text = text;
        CanActivateOnSelf = canActivateOnSelf;
        Activation = activation?.ToArray() ?? Array.Empty<ICondition>();
        IsManaAbility = isManaAbility;
    }

    public string Id { get; }

    public string Name { get; }

    public string Text { get; }

    /// <summary>Whether the game module classifies this as an activated mana ability.</summary>
    /// <remarks>
    /// This is an ability property, not a card-type inference: a land can have a non-mana
    /// ability and a creature or artifact can produce mana. The game module owns activation
    /// windows and stack handling. In some games, resource abilities may be activated with priority or
    /// in permitted payment windows (CR 605.3a), and resolve without the stack (CR 605.3b).
    /// This flag does not impose a main-phase-only restriction.
    /// </remarks>
    public bool IsManaAbility { get; init; }

    public IReadOnlyList<ICost> Costs { get; }

    public IReadOnlyList<ITargetSpec> Targets { get; }

    public IReadOnlyList<IEffect> Effects { get; }

    public bool CanActivateOnSelf { get; }

    /// <summary>
    /// What must be true of the game before this ability may be activated at all.
    /// </summary>
    /// <remarks>
    /// <para>
    /// "Activate this ability only if you control five or more lands" is a limit on activating, not
    /// an effect that checks itself once it is already resolving. That difference is not pedantry: a
    /// A land that could be activated with one land and simply produced nothing would
    /// be a land that costs a player a tap and mana for no reason, and the board would show the
    /// activation as legal when the sheet says it is not.
    /// </para>
    /// <para>
    /// Checked where a player can see it - when the action is validated, and when the legal actions
    /// are listed - so the board and the card agree. A condition that was only checked at resolution
    /// would let a player commit mana and a tap to an ability that was never allowed.
    /// </para>
    /// </remarks>
    public IReadOnlyList<ICondition> Activation { get; }

    public string Describe() => $"{Name} ({string.Join(", ", Costs.Select(c => c.Describe()))})";
}

/// <summary>
/// Triggered ability. The rules module owns the trigger conditions; this only describes
/// what happens once the trigger fired.
/// </summary>
public sealed class TriggeredAbility : ICardAbility
{
    public TriggeredAbility(
        string id,
        string name,
        TriggerType trigger,
        IReadOnlyList<ICost> costs,
        IReadOnlyList<ITargetSpec> targets,
        IReadOnlyList<IEffect> effects,
        string text = "",
        IReadOnlyList<ICondition>? conditions = null,
        bool needsOnBattlefield = true,
        string? step = null)
    {
        Id = id;
        Name = name;
        Trigger = trigger;
        // The caller's lists are copied, not adopted. A caller that keeps its own array and writes
        // into it after the card was registered - a test fixture, a host that reuses one array for
        // two abilities, a registration helper - would otherwise be changing the program a running
        // match already certified: measured with a paid damage spell whose effect array was
        // replaced after the match started, leaving the targeted creature alive with the mana spent.
        Costs = costs.ToArray();
        Targets = targets.ToArray();
        Effects = effects.ToArray();
        Text = text;
        Conditions = conditions?.ToArray() ?? Array.Empty<ICondition>();
        NeedsOnBattlefield = needsOnBattlefield;
        Step = step ?? string.Empty;
    }

    public string Id { get; }

    public string Name { get; }

    public string Text { get; }

    public TriggerType Trigger { get; }

    public IReadOnlyList<ICost> Costs { get; }

    public IReadOnlyList<ITargetSpec> Targets { get; }

    public IReadOnlyList<IEffect> Effects { get; }

    /// <summary>
    /// What must be true of the source when the event happens, beyond the event itself.
    /// </summary>
    /// <remarks>
    /// The event is the trigger; this is the rest of the sentence. "Whenever a creature you control
    /// dies" is the event plus a condition about the dead card, and a trigger with no conditions
    /// would fire for every death in the game regardless of whose it was.
    ///
    /// A trigger with no conditions is not automatically wrong: "At the beginning of your upkeep"
    /// needs none, because the event already names everything that matters.
    /// </remarks>
    public IReadOnlyList<ICondition> Conditions { get; }

    /// <summary>
    /// Whether the source must still be on the battlefield for this to trigger.
    /// </summary>
    /// <remarks>
    /// True for almost everything, and false for a "leaves the battlefield" trigger whose effect
    /// belongs to the graveyard (CR 603.6d covers the general case: a trigger looks back from the
    /// moment it happened, so a death trigger still resolves after the card is in the graveyard -
    /// but it does not trigger for a card that was exiled instead, which is what this distinguishes).
    /// </remarks>
    public bool NeedsOnBattlefield { get; }

    /// <summary>
    /// The step this ability fires in, when it is a step trigger.
    /// </summary>
    /// <remarks>
    /// The core's <see cref="TriggerType"/> names events, not steps, and several steps share one
    /// event. Storing the step is what lets "at the beginning of your upkeep" fire in the upkeep and
    /// not in the untap, which share <see cref="TriggerType.OnUntapStep"/>'s neighbour
    /// <see cref="TriggerType.OnTurnStart"/>. Empty for an ability that is not a step trigger.
    /// </remarks>
    public string Step { get; }

    public string Describe() => $"{Name} (trigger: {Trigger}{(Step.Length > 0 ? " in " + Step : string.Empty)})";
}

/// <summary>Trigger kinds the core understands. Games add their own via the rules module.</summary>
public enum TriggerType
{
    /// <summary>Fires when a permanent enters the battlefield under your control.</summary>
    OnEnterBattlefield = 0,

    /// <summary>Fires when a permanent you control leaves the battlefield (any way).</summary>
    OnLeavesBattlefield = 1,

    /// <summary>Fires when a permanent is destroyed (graveyard, sacrifice, warping, etc.).</summary>
    OnDestroyed = 2,

    /// <summary>Fires at the start of your turn, before the untap step.</summary>
    OnTurnStart = 3,

    /// <summary>Fires at the beginning of the untap step.</summary>
    OnUntapStep = 4,

    /// <summary>Fires at the end of your turn.</summary>
    OnTurnEnd = 5,

    /// <summary>Fires when a player draws a card.</summary>
    OnCardDrawn = 6,

    /// <summary>Fires when a permanent becomes tapped.</summary>
    OnTapped = 7,

    /// <summary>Fires when a permanent deals combat damage.</summary>
    OnCombatDamageDealt = 8,

    /// <summary>Fires when a spell you control is put onto the stack.</summary>
    OnSpellCast = 9,

    /// <summary>Fires when a player loses life.</summary>
    OnLifeLost = 10,

    /// <summary>
    /// CR 603.6b: "Whenever a creature attacks". The largest missing trigger by a wide margin -
    /// 2485 catalogue cards print it, against 59 for OnSpellCast.
    /// </summary>
    OnAttacks = 11,

    /// <summary>
    /// CR 603.6d-adjacent: "Whenever a creature blocks". 226 cards, and the mirror of OnAttacks:
    /// it fires in the declare-blockers step, not the declare-attackers one, so a card that used it
    /// for both would have to know which step it is in.
    /// </summary>
    OnBlocks = 12,

    /// <summary>
    /// Fires when a Saga receives a lore counter (CR 702.141b).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Its own type and not one of the turn steps, because a Saga does not wait for a step - it
    /// moves on when its own counter moves. The two moments a lore counter arrives are the Saga
    /// entering the battlefield and its controller's draw step, and both of them are already events
    /// this engine has; a Saga trigger that hung off either would fire on a counter put there by an
    /// effect too, which is not what the rules say.
    /// </para>
    /// <para>
    /// The chapter is the condition, not the trigger, and the distinction is what makes a Saga with
    /// five chapters a card that does five different things rather than one thing five times.
    /// </para>
    /// <para>
    /// <b>The number is load-bearing.</b> This member was 11 for its whole life, and 11 is
    /// <see cref="OnAttacks"/>; the trigger engine compares <c>ability.Trigger != trigger</c>, so a
    /// chapter ability was collected by every attack declaration in the game. It is 13 now because
    /// 11 belongs to the attack, and the collector that takes 11 does not ask what else wears it.
    /// </para>
    /// </remarks>
    OnChapter = 13,

    /// <summary>
    /// Fires when a creature is declared as an attacker (CR 508.4).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Its own trigger, and not <see cref="OnCombatDamageDealt"/>, because the two fire at different
    /// moments and the cards that use them are different cards. "Whenever enchanted creature
    /// attacks" and "Whenever enchanted creature deals combat damage to a player" both appear in the
    /// 82 decks - two aura families - and a reader that hung the first off the second
    /// would make it fire after the damage, which is a different card: the defending player has
    /// already chosen blockers by then, and a trigger that reads "attacks" has to resolve before
    /// that choice.
    /// </para>
    /// <para>
    /// The moment is the declaration, not the untap. Attacking creatures tap as they are declared,
    /// so a trigger hung off tapping would fire once per attacker at roughly the right moment and
    /// with the wrong condition - it would also fire for a creature tapped to produce mana.
    /// </para>
    /// <para>
    /// <b>The number is load-bearing.</b> This member shared 12 with <see cref="OnBlocks"/>, which
    /// put the "whenever enchanted creature attacks" family on the blocking moment:
    /// while nothing emitted blocks, the family was silent forever; the moment something does, it
    /// would fire when a creature blocked instead of attacked. The declared-attacker grammar is
    /// emitted with <see cref="OnAttacks"/> at the declaration, and <see cref="OnBlocks"/> is
    /// emitted when blockers are declared - two moments, two numbers (CR 508.4 and 506.1d).
    /// </para>
    /// </remarks>
    OnDeclaredAsAttacker = 14,

    OnDesignationTaken = 15,

    /// <summary>Fires when the draw step begins, not when a card is drawn.</summary>
    OnDrawStep = 16,

    /// <summary>Fires for a land entering the battlefield, including entry caused by an effect.</summary>
    OnLandEntersBattlefield = 17,

    /// <summary>Fires for a land played as a land, not for land entry caused by an effect.</summary>
    OnLandPlayed = 18,

    OnEndOfCombat = 19,
    OnDamageReceived = 20,
    OnLandPutIntoGraveyardFromBattlefield = 21,
    OnCreatureDied = 22,

    /// <summary>Fires once for each life-gain event of a player (CR 119.9, "Whenever you gain life").</summary>
    OnLifeGained = 23,

    /// <summary>A state trigger (CR 603.8): fires whenever its condition is true, checked with state-based actions.</summary>
    OnStateTrigger = 24,

    /// <summary>Fires when a permanent becomes the target of a spell or ability (CR 115.1, 603.2).</summary>
    OnBecameTarget = 25,

    /// <summary>Fires after blockers are declared for attackers that became blocked (and, for "blocks or becomes blocked", blockers).</summary>
    OnBecomesBlocked = 26,

    /// <summary>Fires for a source when a creature it dealt damage to this turn dies ("Whenever a creature dealt damage by ~ this turn dies").</summary>
    OnDamagedCreatureDied = 27,

    /// <summary>Fires for a source when it deals damage to a player ("Whenever ~ deals [combat] damage to a player/an opponent").</summary>
    OnDealtDamageToPlayer = 28,

    /// <summary>Fires when a source deals damage to anything ("Whenever ~ / enchanted creature deals [combat] damage").</summary>
    OnDealsDamage = 29,

    /// <summary>Fires when a permanent is dealt damage ("Whenever ~ is dealt [combat] damage").</summary>
    OnIsDealtDamage = 30,

    /// <summary>Fires when a creature attacks alone ("Whenever a creature you control attacks alone", CR 506.5).</summary>
    OnAttacksAlone = 31,

    /// <summary>A card was discarded: moved from its owner's hand to their graveyard (CR 701.8a).</summary>
    OnDiscard = 32,

    /// <summary>A face-down permanent was turned face up ("When ~ is turned face up", CR 702.37e, 708.8).</summary>
    OnTurnedFaceUp = 33,

    /// <summary>A permanent became monstrous ("When ~ becomes monstrous", CR 701.37b).</summary>
    OnBecameMonstrous = 34,

    /// <summary>A permanent became untapped ("Whenever ~ becomes untapped").</summary>
    OnUntapped = 35,

    /// <summary>One or more cards left a graveyard ("Whenever one or more cards leave your graveyard").</summary>
    OnLeftGraveyard = 36,

    /// <summary>A permanent was put into a graveyard from the battlefield ("Whenever an artifact is put into a graveyard from the
    /// battlefield").</summary>
    OnPutIntoGraveyardFromBattlefield = 37,

    /// <summary>Counters were put on a permanent ("Whenever one or more +1/+1 counters are put on ~", CR 122.6).</summary>
    OnCountersPut = 38,

    /// <summary>A land was tapped for mana ("Whenever a player taps a land for mana", CR 605.1b for mana-adding bodies).</summary>
    OnTappedForMana = 39,

    /// <summary>A player played a land ("Whenever an opponent plays a land", CR 305.1).</summary>
    OnAnyLandPlayed = 40,

    /// <summary>A player performed a keyword action ("Whenever you scry", CR 701); see IGameRules.OnPlayerAction.</summary>
    OnPlayerAction = 41,

    /// <summary>A player completed a dungeon ("Whenever you complete a dungeon", CR 702.151).</summary>
    OnDungeonCompleted = 42,

    /// <summary>Fires when a player rolls one or more dice (CR 706.2, "Whenever you roll one or more dice").</summary>
    OnDiceRolled = 43,

    /// <summary>One or more creatures were saddled ("Whenever ~ becomes saddled", CR 702.171).</summary>
    OnSaddled = 44,

    /// <summary>A player activated an ability ("Whenever you activate an ability", CR 603.2).</summary>
    OnAbilityActivated = 45,
}

/// <summary>Static ability: a continuous effect that is always checked while the card is in play.</summary>
public sealed class StaticAbility : ICardAbility
{
    public StaticAbility(string id, string name, IReadOnlyList<IEffect> effects, string text = "")
    {
        Id = id;
        Name = name;

        // Copied, for the same reason as the activated and triggered constructors: an ability that
        // keeps the caller's array can be changed from outside after the match certified it.
        Effects = effects.ToArray();
        Text = text;
    }

    public string Id { get; }

    public string Name { get; }

    public string Text { get; }

    public IReadOnlyList<ICost> Costs => Array.Empty<ICost>();

    public IReadOnlyList<ITargetSpec> Targets => Array.Empty<ITargetSpec>();

    public IReadOnlyList<IEffect> Effects { get; }

    public string Describe() => $"{Name} (static)";
}

/// <summary>A nontarget event participant. A module may freeze the controller when its object leaves.</summary>
public sealed record EventController(PlayerId Player, CardInstanceId Object);

/// <summary>A nontarget reference to a particular zone object as identified by the rules module.</summary>
public sealed record ObjectIncarnation(CardInstanceId Card, long Version);

/// <summary>Mutable state of one ability as it is activated, put on the stack, and resolved.</summary>
public sealed class AbilityResolution
{
    public EventController? EventController { get; set; }
    public ObjectIncarnation? TriggerObject { get; init; }

    public AbilityResolution(
        AbilityInstanceId id,
        ICardAbility ability,
        CardInstanceId source,
        PlayerId controller,
        IReadOnlyList<CardInstanceId> targets,
        IReadOnlyList<string>? chosenModes = null,
        IReadOnlyList<StackItemId>? stackTargets = null)
        : this(id, ability, source, controller, targets, chosenModes, stackTargets, null)
    {
    }

    public AbilityResolution(
        AbilityInstanceId id,
        ICardAbility ability,
        CardInstanceId source,
        PlayerId controller,
        IReadOnlyList<CardInstanceId> targets,
        IReadOnlyList<string>? chosenModes,
        IReadOnlyList<StackItemId>? stackTargets,
        IReadOnlyList<PlayerId>? playerTargets)
    {
        Id = id;
        Ability = ability;
        Source = source;
        Controller = controller;

        // Kopien, keine Referenzen auf die Listen des Aufrufers. Retargeting schreibt in diese
        // Listen, und eine Liste, die dem Aufrufer gehoert, wuerde ein Ziel aendern, das zurueckgerollt
        // wurde - ein Zustand, den es vorher nicht geben konnte und den niemand prueft.
        _targets = new List<CardInstanceId>(targets);
        _chosenModes = chosenModes?.ToArray() ?? Array.Empty<string>();
        _stackTargets = new List<StackItemId>(stackTargets ?? Array.Empty<StackItemId>());
        _playerTargets = playerTargets?.ToArray() ?? Array.Empty<PlayerId>();
    }

    private CardInstanceId[] _lostTargets = [];

    /// <summary>
    /// Records the card targets that are no longer legal as this begins to resolve. They keep their slot, so that the others
    /// keep theirs, but no instruction finds them (<see cref="EffectContext.TargetOrNull"/>).
    /// </summary>
    public void LoseTargets(IEnumerable<CardInstanceId> targets) => _lostTargets = targets.ToArray();

    /// <summary>Whether <paramref name="target"/> had become illegal when this began to resolve.</summary>
    public bool IsLostTarget(CardInstanceId target) => _lostTargets.Length > 0 && _lostTargets.Contains(target);

    /// <summary>
    /// Items on the stack this resolution targets, by slot.
    /// </summary>
    /// <remarks>
    /// Separate from <see cref="Targets"/> because a spell is not a card: "Counter target spell"
    /// targets something on the stack, and the card the spell came from is in the graveyard by the
    /// time the counter resolves. Storing it as a CardInstanceId would point at a card that is no
    /// longer in the zone the target was chosen from, which is how a counter ends up counting
    /// nothing and looking like it worked.
    /// </remarks>
    public IReadOnlyList<StackItemId> StackTargets => _stackTargets;

    /// <summary>Player-target values captured independently for this resolution.</summary>
    public IReadOnlyList<PlayerId> PlayerTargets => _playerTargets;

    private PlayerId[] _playerTargets;

    /// <summary>Points one player-target slot at a different player (a retargeting effect, CR 115.7).</summary>
    public bool RetargetPlayer(int slot, PlayerId newTarget)
    {
        if (slot < 0 || slot >= _playerTargets.Length || !newTarget.IsValid) return false;
        _playerTargets[slot] = newTarget;
        return true;
    }

    /// <summary>Moves this resolution's single card target to a player (a cross-channel retarget, CR 115.7).</summary>
    public bool RetargetToPlayer(PlayerId newTarget)
    {
        if (!newTarget.IsValid || _targets.Count != 1 || _playerTargets.Length != 0) return false;
        _targets.Clear();
        _playerTargets = [newTarget];
        return true;
    }

    /// <summary>Moves this resolution's single player target to a card (a cross-channel retarget, CR 115.7).</summary>
    public bool RetargetToCard(CardInstanceId newTarget)
    {
        if (!newTarget.IsValid || _playerTargets.Length != 1 || _targets.Count != 0) return false;
        _playerTargets = [];
        _targets.Add(newTarget);
        return true;
    }

    private readonly List<CardInstanceId> _targets;
    private readonly List<StackItemId> _stackTargets;
    private string[] _chosenModes;

    /// <summary>
    /// Points one target slot at a different card, or clears it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Mutable because "You may choose new targets for target spell or ability" (CR 608.10) is a
    /// rule about an object that is already on the stack with its targets already chosen. There is
    /// no way to express that by building a new resolution: the card that is being retargeted is
    /// the one on the stack, and the retargeting spell is a separate stack entry that has finished
    /// resolving by then.
    /// </para>
    /// <para>
    /// A method and not a public setter, because the legal replacements are a rule and not a
    /// convention: a new target has to be legal for what the retargeted spell says, which means the
    /// same check that <c>Validate</c> makes when the spell is cast. A caller that can write any id
    /// into this list can aim a damage spell at a card in someone's graveyard, and the next thing to
    /// happen is a game state nothing can explain.
    /// </para>
    /// </remarks>
    /// <param name="slot">Which target slot to replace.</param>
    /// <param name="newTargets">
    /// The replacement. More than one entry replaces that slot with a new multi-target group, which
    /// is what a spell that targets "three creatures" needs when all three are redirected at once.
    /// </param>
    /// <returns>Whether the slot held a target that could be replaced.</returns>
    public bool Retarget(int slot, IReadOnlyList<CardInstanceId> newTargets)
    {
        ArgumentNullException.ThrowIfNull(newTargets);

        if (newTargets.Count == 0 || slot < 0 || slot >= _targets.Count)
            return false;

        _targets[slot] = newTargets[0];
        return true;
    }

    /// <summary>Points one stack-target slot at a different stack item, or clears it.</summary>
    public bool RetargetStack(int slot, IReadOnlyList<StackItemId> newTargets)
    {
        ArgumentNullException.ThrowIfNull(newTargets);

        if (newTargets.Count == 0 || slot < 0 || slot >= _stackTargets.Count)
            return false;

        _stackTargets[slot] = newTargets[0];
        return true;
    }

    public AbilityInstanceId Id { get; }

    public ICardAbility Ability { get; }

    public CardInstanceId Source { get; }

    public PlayerId Controller { get; }

    /// <summary>Targets by slot. The list is a copy; <see cref="Retarget"/> changes it in place.</summary>
    public IReadOnlyList<CardInstanceId> Targets => _targets;

    /// <summary>
    /// The choices the controller made when activating or casting this.
    /// </summary>
    /// <remarks>
    /// Carried on the resolution rather than only on the action, because an effect has to be able to
    /// ask what was chosen. Without it, "Add {W} or {U}" cannot be implemented at all: the effect
    /// would have to guess a colour, and a server that guesses a player's choice is a server that
    /// can be played incorrectly. It is part of the resolution, so it is recorded in the event log
    /// and a replay reproduces the same choice rather than a fresh guess.
    /// </remarks>
    public IReadOnlyList<string> ChosenModes => _chosenModes;

    /// <summary>
    /// Records a choice made while this resolution runs — an announced X paid through an
    /// optional payment on a trigger — so the instructions that follow read it like a cast
    /// choice. A method for the same reason as the retargeting methods: the modes on a
    /// resolution are the record of what was chosen, and only the rules module that asked
    /// the question may add to it.
    /// </summary>
    public void AnnounceChosenMode(string mode)
    {
        if (!string.IsNullOrWhiteSpace(mode) && !_chosenModes.Contains(mode, StringComparer.Ordinal))
            _chosenModes = [.. _chosenModes, mode];
    }

    /// <summary>The exact decision suspending this resolution, if its effect explicitly waits.</summary>
    public DecisionId? SuspendedDecision { get; private set; }

    public void SuspendForDecision(DecisionId decision)
    {
        if (!decision.IsValid) throw new ArgumentOutOfRangeException(nameof(decision));
        SuspendedDecision = decision;
    }

    /// <summary>Log lines produced by this resolution, attached to the event log.</summary>
    public List<string> Log { get; } = new();
}
