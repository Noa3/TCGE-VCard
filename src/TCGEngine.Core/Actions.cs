// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>Actions a player can take. The client and bots may only ever produce these; nothing else mutates state.</summary>
public abstract record GameAction
{
    public PlayerId Player { get; init; }

    public abstract string Describe();
}

/// <summary>
/// Summon the card at <see cref="Ziel"/> out of the separate deck, paying whatever the card requires.
/// </summary>
/// <remarks>
/// <para>
/// <b>A separate action, because the card is not in hand.</b> A Fusion is summoned from the Extra
/// Deck: it costs no tribute and no Normal Summon, it consumes monsters already on the field, and
/// it lands in the extra field zone. <see cref="PlayCardAction"/> names a card the player is
/// holding, which after Setup is never true of a Fusion.
/// </para>
/// <para>
/// <b>Generic, not one game's.</b> The core knows that some games have a separate deck and
/// some have summoning kinds that are not Normal Summons; it does not know what a Fusion is. A
/// module that needed a core type per card kind would make the core the place where every game's
/// rules are written.
/// </para>
/// </remarks>
public sealed record SonderbeschoerungAction : GameAction
{
    /// <summary>The card instance to summon, which lives in the separate deck.</summary>
    public CardInstanceId Ziel { get; init; }

    public override string Describe() => $"Sonderbeschwörung von {Ziel.Value}";
}

/// <summary>
/// Activates the printed ignition ability of the card at <see cref="Card"/>, which is already on
/// the field face up: the module collects the ability's cost and runs its effect.
/// </summary>
/// <remarks>
/// <para>
/// <b>A separate action, because nothing is played.</b> <see cref="PlayCardAction"/> names a card in
/// hand, <see cref="SonderbeschoerungAction"/> names one in the separate deck, and
/// <see cref="ActivateAbilityAction"/> answers an ability the chain driver published. An ignition
/// ability is none of those: the card stays where it stands, its controller pays a cost, and the
/// effect resolves. A module action that had to reuse one of those three would have to fake a zone
/// move or a stack item to say what happened, and a faked field is how a replay starts disagreeing
/// with the match it records.
/// </para>
/// <para>
/// <b>Generic, and empty of game meaning.</b> The core knows that some games let a player activate
/// something that is already in play; it does not know what an ignition ability is, which card kinds
/// have one, or what the cost is - the rules module reads all of that from the printed text and
/// collects it. Like the special summon, this is a carrier the module fills with its own rules.
/// </para>
/// </remarks>
public sealed record AktiviereFahigkeitAction : GameAction
{
    /// <summary>The card instance whose ability is activated, which is on the field.</summary>
    public CardInstanceId Card { get; init; }

    public override string Describe() => $"Aktiviere Faehigkeit von {Card.Value}";
}

public sealed record PlayCardAction : GameAction
{
    public required CardInstanceId Card { get; init; }

    public IReadOnlyList<CardInstanceId> Targets { get; init; } = Array.Empty<CardInstanceId>();

    /// <summary>Items on the stack this cast targets, by slot.</summary>
    /// <remarks>
    /// A spell is not a card, so "counter target spell" cannot be expressed through
    /// <see cref="Targets"/>. The slot numbering is shared with <see cref="Targets"/>, so an ability
    /// that wants its third target reads index 2 from whichever list holds it.
    /// </remarks>
    public IReadOnlyList<StackItemId> StackTargets { get; init; } = Array.Empty<StackItemId>();

    /// <summary>Player-target intent; transport alone never authorizes a rules module to use it.</summary>
    public IReadOnlyList<PlayerId> PlayerTargets { get; init; } = Array.Empty<PlayerId>();

    public IReadOnlyList<string> ChosenModes { get; init; } = Array.Empty<string>();

    /// <summary>
    /// How this player pays the generic part, by resource key, when the core needs to know.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Not a game-specific type, and that is deliberate.</b> The core cannot say "one blue and
    /// one green" - those are one game's colours - so it says "this much of that resource". Another
    /// game's cost modifier can use the same field, and the core never has to learn what
    /// either game's symbols mean.
    /// </para>
    /// <para>
    /// <b>Why the choice is in the ACTION rather than a pending question.</b> A pending decision
    /// is answered before the action happens, so by the time the action is replayed the pool has
    /// already been spent and the choice cannot be recovered from the state. Put here, the
    /// replay records what the player chose, and a replay that diverges from the match can be
    /// traced to the payment rather than to "the numbers differ".
    /// </para>
    /// <para>
    /// <b>Empty means "no choice to make".</b> A cost with no generic part, a cost a module pays
    /// itself, and every pre-existing action leave it empty; the caller then falls back to its
    /// own deterministic choice. That fallback is what makes this a change rather than a
    /// migration of every action record.
    /// </para>
    /// </remarks>
    public IReadOnlyList<(string ResourceKey, int Amount)> ChosenPayment { get; init; }
        = Array.Empty<(string, int)>();

    /// <summary>Cards selected to pay structural casting costs, never spell targets.</summary>
    public IReadOnlyList<CardInstanceId> ChosenCostCards { get; init; } = Array.Empty<CardInstanceId>();

    public override string Describe() => $"Play card {Card}";
}

public sealed record ActivateAbilityAction : GameAction
{
    public required CardInstanceId Card { get; init; }

    public required string AbilityId { get; init; }

    public IReadOnlyList<CardInstanceId> Targets { get; init; } = Array.Empty<CardInstanceId>();

    /// <summary>Items on the stack this activation targets, by slot. See <see cref="PlayCardAction.StackTargets"/>.</summary>
    public IReadOnlyList<StackItemId> StackTargets { get; init; } = Array.Empty<StackItemId>();

    /// <summary>Player-target intent, separate from card and stack identities.</summary>
    public IReadOnlyList<PlayerId> PlayerTargets { get; init; } = Array.Empty<PlayerId>();

    /// <summary>
    /// Choices the controller made while activating: which mode, which colour, which branch.
    /// </summary>
    /// <remarks>
    /// Mirrors <see cref="PlayCardAction.ChosenModes"/> on purpose. An ability is a choice in the
    /// same way a spell is - "Add {W} or {U}", "Choose one" - and an action that cannot carry the
    /// choice cannot be replayed, because the replay would have to guess it.
    /// </remarks>
    public IReadOnlyList<string> ChosenModes { get; init; } = Array.Empty<string>();

    public override string Describe() => $"Activate {AbilityId} on {Card}";

    /// <summary>Cards selected to pay structural activation costs, never effect targets.</summary>
    public IReadOnlyList<CardInstanceId> ChosenCostCards { get; init; } = Array.Empty<CardInstanceId>();
}

/// <summary>Take a rules-granted special action without assuming it has a card source.</summary>
public sealed record TakeSpecialAction : GameAction
{
    public required string PermissionId { get; init; }

    public override string Describe() => $"Take special action {PermissionId}";
}

public sealed record PassPriorityAction : GameAction
{
    public override string Describe() => "Pass priority";
}

/// <summary>
/// Put a card from the hand onto the field face down, in Defence Position.
/// </summary>
/// <remarks>
/// <para>
/// <b>Generic, because "set this card down" is not one game's move.</b> One game sets a monster
/// face down as a normal Main Phase action that costs nothing and does not use the Normal Summon.
/// Other games flip a card to a defensive face, which is the same intent with a different word for
/// it. The core names the intent and carries the card; whether it costs a summon, which zone it
/// lands in and whether the other player may see it are the rules module's questions.
/// </para>
/// <para>
/// <b>Separate from <see cref="PlayCardAction"/> on purpose.</b> A set card is not played: it does
/// not resolve, it goes onto the field rather than to the Graveyard, and it hides its identity.
/// Reusing the play action for it would have meant a flag saying "but face down", and every reader
/// of that action would then have to know which of the two it was looking at.
/// </para>
/// <para>
/// <b>The action does not carry the position.</b> "Face down" is what the action means in every
/// game that has it; where the card lies afterwards is the card's and the module's business.
/// </para>
/// </remarks>
public sealed record SetCardAction : GameAction
{
    /// <summary>The card to put down, which is in the player's hand.</summary>
    public required CardInstanceId Card { get; init; }

    public override string Describe() => $"Set {Card.Value} face down";
}

/// <summary>
/// Move the Active creature to the Bench and bring another one up in its place.
/// </summary>
/// <remarks>
/// <para>
/// <b>Generic, because two games have this move.</b> In one it is Retreat, paid by discarding
    /// Energy from the Active and usable once per turn; in another a monster changes position
/// without any cost at all. The core names the move and carries the two cards; who pays what is
/// the rules module's question, because only it knows.
/// </para>
/// <para>
/// <b>Both card ids are required, never one.</b> A Retreat that carried only the incoming creature
/// would have the rules module find the outgoing one itself - by scanning for the Active - and a
/// player who has two face-down creatures on the bench would get whichever the scan found first.
/// The action states both ends of the swap, so a replay records the same swap it played.
/// </para>
/// </remarks>
public sealed record RetreatAction : GameAction
{
    /// <summary>The creature leaving the Active Spot.</summary>
    public required CardInstanceId From { get; init; }

    /// <summary>The creature coming off the Bench into the Active Spot.</summary>
    public required CardInstanceId To { get; init; }

    public override string Describe() => $"Retreat {From} to the bench, {To} becomes Active";
}

/// <summary>
/// Attack with the Active creature, using one of its named attacks.
/// </summary>
/// <remarks>
/// <para>
/// <b>A named attack, not "deal this much damage".</b> A card can print two attacks with
/// different costs, different damage and different text, so the choice of attack is part of the
/// move and has to survive into the replay. <see cref="DeclareAttackersAction"/> can get away
    /// with a single implicit attack because its games have one combat step per card.
/// </para>
/// <para>
/// <b>The damage is not on the action.</b> It is on the card, because it is printed there, and a
/// copy of the number on the action would be a second place to get it wrong. The rules module reads
/// it back off the card it names.
/// </para>
/// </remarks>
public sealed record DeclareAttackAction : GameAction
{
    /// <summary>The Active creature attacking.</summary>
    public required CardInstanceId Attacker { get; init; }

    /// <summary>
    /// Which of the card's printed attacks to use, by the name printed on it.
    /// </summary>
    /// <remarks>
    /// The name and not an index: a card's attacks are identified by their names, an index depends
    /// on the order the reader happened to list them in, and a replay of a card pool whose order
    /// changed would attack with a different move.
    /// </remarks>
    public required string Attack { get; init; }

    public override string Describe() => $"{Attacker} attacks with {Attack}";
}

/// <summary>One Mount saddled at declaration (CR 702.171): the other creatures tapped for it.</summary>
public sealed record SaddleTap(CardInstanceId Mount, IReadOnlyList<CardInstanceId> Tapped);

/// <summary>One creature enlisted at declaration (CR 702.148): the attacker and the other creature tapped for it.</summary>
public sealed record EnlistTap(CardInstanceId Attacker, CardInstanceId Tapped);

public sealed record DeclareAttackersAction : GameAction
{
    public IReadOnlyList<CardInstanceId> Attackers { get; init; } = Array.Empty<CardInstanceId>();

    /// <summary>Saddle taps made as attackers are declared: per saddled attacker, the creatures tapped for it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SaddleTap>? SaddleTaps { get; init; }

    /// <summary>Enlist taps made as attackers are declared: per enlisted attacker, the creature tapped for it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EnlistTap>? EnlistTaps { get; init; }

    /// <summary>Attackers exerted as they are declared (CR 701.43): each is one of <see cref="Attackers"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<CardInstanceId>? Exerted { get; init; }

    /// <summary>Optional disjoint attack bands, expressed as subsets of <see cref="Attackers"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<IReadOnlyList<CardInstanceId>>? AttackBands { get; init; }

    /// <summary>
    /// Which player this attack is aimed at (CR 508.1d).
    ///
    /// In a duel there is only one possible defender, so the default is fine. In a free-for-all or
    /// <summary>
    /// How this player pays an attack tax with the generic part, by resource key.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>An attack tax is a mana cost, so it is paid the same way.</b> A card that taxes
    /// attacking pays from the same pools under the same rule, and a player with two colours in
    /// the pool gets to choose for the tax exactly as for a spell. Recording it here is what
    /// keeps "why did this player have no green mana left" answerable from a replay.
    /// </para>
    /// <para>
    /// <b>Empty means no tax, or a tax the caller had no choice for.</b> The tax is charged
    /// while the attack is being declared, before the player is asked anything else, so the
    /// fallback in the rules module is the honest place to be when nothing arrived.
    /// </para>
    /// </remarks>
    public IReadOnlyList<(string ResourceKey, int Amount)> ChosenPayment { get; init; }
        = Array.Empty<(string, int)>();

    /// a team game the active player chooses, and the choice has to be recorded: it decides who gets
    /// the combat damage and who is allowed to block. Deriving it from seat order instead would
    /// silently aim every attack at the same neighbour.
    /// </summary>
    public PlayerId Defender { get; init; } = PlayerId.None;

    /// <summary>
    /// Attackers aimed at a permanent the defender controls instead of at the defender (a permanent that can be attacked, CR 506.3/508.1b).
    /// Absent means every attacker attacks the defending player.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AttackedPermanent>? AttackedPermanents { get; init; }

    /// <summary>
    /// The defending player each attacker attacks, when one declaration attacks several players (CR
    /// 805.10b: the attacking team announces, for each attacking creature, which defending player it
    /// attacks). Absent means every attacker attacks <see cref="Defender"/>.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AttackedPlayer>? AttackedPlayers { get; init; }

    public override string Describe() => $"Attack with {Attackers.Count} creature(s)";
}

/// <summary>One declared attacker and the permanent it attacks.</summary>
public sealed record AttackedPermanent(CardInstanceId Attacker, CardInstanceId Permanent);

/// <summary>One declared attacker and the defending player it attacks.</summary>
public sealed record AttackedPlayer(CardInstanceId Attacker, PlayerId Player);

public sealed record DeclareBlockersAction : GameAction
{
    public IReadOnlyList<BlockAssignment> Assignments { get; init; } = Array.Empty<BlockAssignment>();

    public override string Describe() => $"Declare {Assignments.Count} block(s)";
}

/// <summary>One directly declared blocker–attacker pair; the rules module validates the full declaration.</summary>
public sealed record BlockAssignment(CardInstanceId Blocker, CardInstanceId Attacker);

public sealed record AssignCombatDamageAction : GameAction
{
    /// <summary>The damage source. For a blocker assignment this is the blocker, using the legacy source field.</summary>
    public required CardInstanceId Attacker { get; init; }

    /// <summary>Damage per blocker in declared order, or per attacker in <see cref="BlockerRecipients"/> order.</summary>
    public IReadOnlyList<int> DamageToBlockers { get; init; } = Array.Empty<int>();

    /// <summary>Explicit attacking recipients for a blocker assignment; absent for an attacking source.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<CardInstanceId>? BlockerRecipients { get; init; }

    /// <summary>Logical time of the blocker offer, so a previous strike pass cannot reuse it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public long? BlockerAssignmentTime { get; init; }

    /// <summary>Present when the defender assigns this attacking source's damage through banding.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DefensiveBandingDamage? DefensiveBanding { get; init; }

    public int DamageToPlayer { get; init; }

    /// <summary>
    /// Which defending player receives <see cref="DamageToPlayer"/>.
    ///
    /// CR 510.1c lets the attacking player choose among defending players, which only matters when
    /// there is more than one - a free-for-all or a team game. Left at <see cref="PlayerId.None"/>
    /// it means "the only opponent", which is the duel case. Storing the choice rather than
    /// deriving it is what stops damage from landing on an arbitrary seat.
    /// </summary>
    public PlayerId Defender { get; init; } = PlayerId.None;

    public override string Describe() => BlockerRecipients is null
        ? $"Assign combat damage with {Attacker}" : $"Assign blocking damage with {Attacker}";
}

/// <summary>Binds a defender's allocation to the current ordered blockers and damage step.</summary>
public sealed record DefensiveBandingDamage(IReadOnlyList<CardInstanceId> Blockers, long AssignmentTime);

/// <summary>One chooser's simultaneous allocations from two or more attacking creatures.</summary>
public sealed record AssignCombatDamageBatchAction : GameAction
{
    public required long AssignmentTime { get; init; }
    public required IReadOnlyList<CombatDamageAllocation> Allocations { get; init; }

    public override string Describe() => $"Assign combat damage from {Allocations.Count} attackers";
}

/// <summary>Damage to the named blockers in order and, if positive, to the declared defender.</summary>
public sealed record CombatDamageAllocation(CardInstanceId Attacker, IReadOnlyList<CardInstanceId> Blockers,
    IReadOnlyList<int> DamageToBlockers, int DamageToPlayer, PlayerId Defender);

/// <summary>Destinations available to edit on a joint offer. Lethal damage is still checked by the rules on submit.</summary>
public sealed record CombatDamageBatchSpill(PlayerId Defender, IReadOnlyList<CardInstanceId> Sources);

public sealed record ConcedeAction : GameAction
{
    public override string Describe() => "Concede";
}

/// <summary>
/// A battle declaration: the attacking creature and what it attacks.
/// </summary>
/// <remarks>
/// <para>
/// <b>Its own action, because the target is not always a seat.</b> A battle is declared
/// against the defending player or against one of their resting creatures or structures, and that
/// choice is made at declaration time - the block step may replace it afterwards, but the
/// declaration is what the attacker picked. <see cref="DeclareAttackersAction"/> can name the
/// attacking Pal and the defending seat and nothing else, so an attack on a resting structure
/// could not be expressed at all.
/// </para>
/// <para>
/// <b>An invalid <see cref="Target"/> means the player.</b> "No card" and "the player" are the
/// same declaration to every rule that reads it; a second bool would be a second way to say the
/// same thing, and the two would drift.
/// </para>
/// <para>
/// The defender is carried explicitly even though a duel has one, because the target card's
/// owner is looked up by id and a replay must not have to re-derive which seat was attacked -
/// the same reason <see cref="DeclareAttackersAction.Defender"/> exists.
/// </para>
/// </remarks>
public sealed record DeclarePalAttackAction : GameAction
{
    /// <summary>The attacking Pal, which rests as the battle is declared (rule 9.3.2).</summary>
    public required CardInstanceId Attacker { get; init; }

    /// <summary>The attacked Pal or structure, or an invalid id for an attack on the player.</summary>
    public CardInstanceId Target { get; init; }

    /// <summary>The player the battle is declared against.</summary>
    public PlayerId DefendingPlayer { get; init; } = PlayerId.None;

    public override string Describe() => Target.IsValid
        ? $"Attack {Target.Value} with {Attacker.Value}"
        : $"Attack the defending player with {Attacker.Value}";
}

/// <summary>Result of validating a client-submitted action. A client must never be trusted: everything funnels through here.</summary>
public sealed record ActionResult(bool Accepted, string? Error)
{
    public static readonly ActionResult AcceptedResult = new(true, null);

    public static ActionResult Rejected(string error) => new(false, error);
}

/// <summary>
/// One action a player may legally take right now. Returned by
/// <see cref="IGameRules.GetLegalActions"/> so the client renders only real options and bots
/// choose from exactly the same menu a human has.
/// </summary>
public sealed record LegalAction(GameAction Action, string Label, string? CardName = null)
{
    /// <summary>Optional module-provided decorative symbol. Never action authority or executable data.</summary>
    public string? DisplaySymbol { get; init; }

    /// <summary>Catalogue key of the caption when the sender has one; the received English label stays the fallback.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LabelKey { get; init; }

    /// <summary>The values <see cref="LabelKey"/> is filled with, as received.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? LabelArgs { get; init; }

    /// <summary>Optional module-owned caption semantics. Missing or unknown hints retain the supplied label.</summary>
    public ActionPresentationHint? PresentationHint { get; init; }

    /// <summary>Optional fixed resource production for this exact offer; never action authority.</summary>
    public IReadOnlyDictionary<string, int>? ResourceGain { get; init; }

    /// <summary>The exact mana cost of a cast offered before its current pool can pay. Advisory only.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ResourceFundingCost? DeferredManaCost { get; init; }

    /// <summary>The current attackers in this offer that can lead a band; never action authority.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<CardInstanceId>? AttackBandingMembers { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CombatDamageBatchSpill? BatchSpill { get; init; }

    /// <summary>Defender-only draft options attached to a complete block offer. Not legal actions.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BlockPlanOptions? BlockPlan { get; init; }
}

public sealed record BlockPlanOptions(long RequiredScore, IReadOnlyList<BlockPlanAttacker> Attackers);

public sealed record BlockPlanAttacker(CardInstanceId Attacker, int MinimumIfBlocked, int? Maximum,
    IReadOnlyList<BlockPlanBlocker> Blockers);

/// <summary>A positive weight also permits this blocker to block distinct attackers in the same plan.</summary>
public sealed record BlockPlanBlocker(CardInstanceId Blocker, int RequirementWeight);

/// <summary>Presentation only; never used to validate, construct or execute a command.</summary>
public enum ActionPresentationHint
{
    PutLandFromHand = 1,
    SacrificeCastingCost = 2,
    SacrificeActivationCost = 3,
}

/// <summary>
/// Rules contract implemented by each TCG module. The core knows nothing about any specific game;
/// a module owns phases, legality, state-based actions, and win conditions.
/// </summary>
public interface IGameRules
{
    /// <summary>Stable id of the game/ruleset (one lowercase word). Part of replay compatibility.</summary>
    string GameId { get; }

    /// <summary>Version of the rule set. A replay pins this so old replays stay valid.</summary>
    string RulesVersion { get; }

    /// <summary>Optional named repair revision written by the rules module into new replays only.</summary>
    string? ReplayRepairRevision => null;

    IReadOnlyList<string> Phases { get; }

    /// <summary>
    /// How this game scores a player. The engine asks rather than knows, because "life total" and
    /// "prizes remaining" are different questions with different losing conditions.
    /// </summary>
    /// <remarks>
    /// The default is a public life total that starts at 20 and is lost at 0 or below: correct for
    /// one game's duel, and a wrong answer everywhere else. A game that means something different by
    /// its score overrides it rather than leaving the core to guess - and says so, rather than
    /// inheriting an answer that happened to be right.
    /// </remarks>
    IScoreSystem ScoreSystem => DefaultScoreSystem;

    /// <summary>
    /// Resource-key prefixes whose pools the other player may not see.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Empty by default, and that default is the leak.</b> A game that does not answer sends
    /// every pool to every client, because the alternative - guessing which keys are secret -
    /// would have the core hard-code a game it does not know. A module that has a hidden pool
    /// says so here, once, and the view builder enforces it.
    /// </para>
    /// <para>
    /// <b>Prefixes, not exact keys.</b> One game's mana is keyed "mana:White" through "mana:Green"
    /// plus "mana:Colorless"; naming six keys in every game would be a list to forget to extend
    /// when a sixth colour arrives. A prefix is what the naming scheme already implies.
    /// </para>
    /// <para>
    /// <b>The public dictionary is filtered by the same prefixes.</b> A private pool has to
    /// disappear from both places, or it ships in cleartext through the field everybody already
    /// reads.
    /// </para>
    /// </remarks>
    IReadOnlyList<string> PrivateResourcePrefixes => Array.Empty<string>();

    /// <summary>
    /// What the last <see cref="ApplyDecisionAction"/> did.
    /// </summary>
    /// <remarks>
    /// A decision answer is validated in two steps, and the order matters. The form of the answer -
    /// right id, right number of selections - is checked before the pending decision is taken off the
    /// list, and what the answer means is checked by applying it. If that application fails, the
    /// decision has to go back: a player whose search was refused must be able to answer again
    /// rather than find the match blocked forever on a question they can no longer see.
    /// </remarks>
    DecisionValidation LastDecisionResult => DecisionValidation.Ok;

    /// <summary>
    /// Allows a module-specific action within a pending decision, without skipping normal validation.
    /// All modules block non-answer actions by default.
    /// </summary>
    bool AllowsActionDuringDecision(MatchState state, GameAction action) => false;

    /// <summary>
    /// Replaces an actual untap before its state change and event. True means the module handled
    /// the replacement; the runtime must not untap or emit CardUntappedEvent for that attempt.
    /// Modules without an untap replacement retain the existing behavior.
    /// </summary>
    bool TryReplaceUntap(MatchState state, IEffectRuntime runtime, CardInstanceId card) => false;

    /// <summary>Whether a live game rule prevents all preventable damage to this permanent.</summary>
    bool PreventsAllPermanentDamage(MatchState state, CardInstance card) => false;

    /// <summary>
    /// Called once after <see cref="PreventsAllPermanentDamage"/> prevented a damage packet to this permanent, for a prevention
    /// that has a consequence of its own (creatures that remove a counter instead). Modules without one do nothing.
    /// </summary>
    void OnPermanentDamagePrevented(MatchState state, IEffectRuntime runtime, CardInstanceId card, int amount) { }

    /// <summary>
    /// Applies game-specific permanent damage consequences after prevention. True means handled;
    /// the runtime still records the full damage event. False retains ordinary marked damage.
    /// </summary>
    bool TryApplyPermanentDamage(MatchState state, IEffectRuntime runtime, CardInstanceId card, int amount) => false;

    /// <summary>
    /// Applies this game's player-damage consequences and returns damage actually dealt.
    /// The runtime emits a damage event only for a positive result; zero is fully prevented/replaced.
    /// Games must opt in rather than silently treating damage as ordinary score loss.
    /// </summary>
    int ApplyPlayerDamage(MatchState state, IEffectRuntime runtime, PlayerDamage damage) =>
        throw new NotSupportedException("This rules module does not support player damage.");

    /// <summary>Opt in to source-free processed damage telemetry, distinct from score loss or costs.</summary>
    bool SupportsPlayerDamagePresentation => false;

    /// <summary>
    /// Decides what an empty library means in this game format. Returns true when the situation was
    /// handled here, in which case the engine records no loss.
    ///
    /// The default is the duel rule: an empty library loses the game (CR 104.5b). A format with its
    /// own rule - a leader format, where a player with an empty library stays in the game until their life
    /// total runs out - overrides this. The engine asks the format rather than knowing the rule,
    /// which is what keeps format specifics out of the core.
    /// </summary>
    bool HandleEmptyLibrary(MatchState state, IEffectRuntime runtime, PlayerId player) => false;

    /// <summary>
    /// Registers a card list under a name, for callers that pass decks instead of pre-registering
    /// them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The core holds the card list a caller actually supplied, and a game module that deals from
    /// its own registry of deck names would otherwise be dealing something else - measured: a match
    /// given a 240-card list dealt 53 cards and wrote a replay that disagreed with the table. This
    /// is the hook that closes that gap. <c>MatchEngine</c> calls it with the list the caller
    /// passed, and a module without a deck registry ignores it and keeps dealing as it always has.
    /// </para>
    /// <para>
    /// Optional on purpose. A module that resolves decks by its own means - a file-backed catalogue,
    /// a sealed pool - has no use for this, and forcing it to implement a registration it never
    /// consults would be an interface that lies about what an implementation needs.
    /// </para>
    /// </remarks>
    void RegisterDeck(string deckId, IReadOnlyList<string> cardIds)
    {
    }

    /// <summary>
    /// Whether this module certifies a finite card domain before a match starts.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Say what the hooks do, rather than hope the defaults do.</b> The admission hooks below are
    /// optional and their defaults accept everything, so a module that has not written this slice is
    /// unchanged. That also means the core cannot tell "nothing to certify" from "certifies
    /// nothing": an ambiguity check, a preflight and a structured refusal are only correct for a
    /// module that actually answers them. This flag is that sentence, and it is deliberately narrow -
    /// one game opting in does not change another game's direct or replay behaviour.
    /// </para>
    /// </remarks>
    bool CertifiesClosedDomain => false;

    /// <summary>
    /// The exact card list this seat will be dealt, decided before anything is certified or keyed by
    /// deck id - or a refusal when the supplied list cannot be played as given.
    /// </summary>
    /// <param name="seat">One seat, with the list the caller supplied for it.</param>
    /// <remarks>
    /// <para>
    /// <b>The gap this closes.</b> A module that keeps its own deck registry may already hold a list
    /// under the id a seat asked for. Certifying the caller's list while the game deals the module's
    /// is how an unsupported card reaches play behind a clean audit - measured: a supplied deck of
    /// safe lands, an already-registered deck containing an unread card, and the match dealt the
    /// registered one. Returning the list that will be dealt makes the certified, dealt and recorded
    /// lists one list; refusing makes the disagreement visible instead of silently rewriting it.
    /// </para>
    /// <para>
    /// Called before the seed, so a refusal here still has no random outcome and nothing to undo. A
    /// module without a deck registry returns the supplied list unchanged, which is the old
    /// behaviour and the reason this default exists.
    /// </para>
    /// </remarks>
    DeckResolution ResolveSeatDeck(SeatDeck seat) => DeckResolution.Use(seat.Cards);

    /// <summary>
    /// Answers <see cref="AdmitMatch"/> without taking anything over - safe to call before a seed
    /// exists, and callable more than once.
    /// </summary>
    /// <param name="config">The match that is about to start.</param>
    /// <param name="seats">Each seat with the authoritative list from <see cref="ResolveSeatDeck"/>.</param>
    /// <remarks>
    /// <para>
    /// <b>Why this is separate from admission.</b> A server draws a random seed after it has decided
    /// the match may start, and a caller that asked only "would this be admitted" must not be handed
    /// a certified domain it never plays with. The room uses this to refuse before it consumes a
    /// random number; admission then takes over the domain the preflight certified.
    /// </para>
    /// <para>
    /// A module that certifies nothing accepts here, which keeps every other game unchanged.
    /// </para>
    /// </remarks>
    MatchAdmission PreflightMatch(MatchConfig config, IReadOnlyList<SeatDeck> seats) =>
        MatchAdmission.Accept;

    /// <summary>
    /// Certifies the seats' decks, and takes ownership of whatever this module executes, before the
    /// first card is dealt. Returns <see cref="MatchAdmission.Accept"/> or a refusal.
    /// </summary>
    /// <param name="config">The match that is about to start.</param>
    /// <param name="seats">Each seat with the authoritative list from <see cref="ResolveSeatDeck"/>.</param>
    /// <remarks>
    /// <para>
    /// <b>Why before the seed.</b> A refusal that happened after the shuffle has already produced
    /// random outcomes and events, and a client that saw them has been told something about a match
    /// that never existed. <c>MatchEngine</c> calls this before it creates its random source, so a
    /// rejected match has no state to undo.
    /// </para>
    /// <para>
    /// <b>Why the module, not the core.</b> What a closed domain is depends on the game: which cards
    /// are fully implemented, which effects may introduce a card nobody named, and what a card's
    /// text has to prove. A module that certifies nothing accepts everything, which is the honest
    /// default for a game that has not written this yet.
    /// </para>
    /// <para>
    /// A module that certifies here reads the same certified data later: the check and the play must
    /// not consult two different sources, or the match is certified under one graph and executed
    /// from another. A module that already answered <see cref="PreflightMatch"/> for this match
    /// returns that same verdict rather than certifying a second domain.
    /// </para>
    /// </remarks>
    MatchAdmission AdmitMatch(MatchConfig config, IReadOnlyList<SeatDeck> seats) =>
        MatchAdmission.Accept;

    /// <summary>
    /// Whether a card definition may enter a running match - a generated token, a fetched card, a
    /// card an effect creates from outside the game.
    /// </summary>
    /// <remarks>
    /// The initial decks are checked by <see cref="AdmitMatch"/>. This is the other door: an effect
    /// that wants to put a card into the game whose definition no seat named. A module that admits
    /// nothing here accepts everything, and a module that certified a finite domain answers from that
    /// domain rather than trusting the effect that asked.
    /// </remarks>
    bool AdmitsCardDefinition(string definitionId) => true;

    /// <summary>
    /// Whether a snapshot may be restored over this engine, judged by the cards it contains.
    /// </summary>
    /// <param name="cards">Every card in the snapshot, as it was serialized.</param>
    /// <param name="error">A reason fit for a client, or null when the snapshot is accepted.</param>
    /// <remarks>
    /// The core already refuses a snapshot whose rules version, card data, participants or random
    /// state do not match. What it cannot see is whether the cards themselves were ever admitted: a
    /// modified snapshot that renames a card's definition restores a match containing a card this
    /// module never certified, and the engine would run it. Only the module knows its own domain.
    /// </remarks>
    bool TryValidateSnapshotCards(IReadOnlyList<MatchSnapshot.SnapshotCard> cards, out string? error)
    {
        error = null;
        return true;
    }

    /// <summary>
    /// Loads the game's own cards into a match, before the decks are dealt.
    /// </summary>
    /// <param name="state">The match being set up; its card registry receives the definitions.</param>
    /// <remarks>
    /// <para>
    /// The rules module owns this because it is the only party that knows what its cards mean. A
    /// catalogue-backed game loads a file, a code-defined game hands over its list, and neither
    /// needs the server to know which it is. The server that loaded them would need to ask, and a
    /// game added without that answer would deal cards nobody had defined - the failure would
    /// surface in the first turn as an unreadable card.
    /// </para>
    /// <para>
    /// The default does nothing, so a rules object written before this member existed keeps working
    /// and is simply a game with no cards of its own.
    /// </para>
    /// </remarks>
    void LoadCards(MatchState state)
    {
    }

    /// <summary>
    /// Why a deck cannot be played in a format, or null when it can.
    /// </summary>
    /// <param name="format">The format the room was asked for.</param>
    /// <param name="deck">The deck a seat holds.</param>
    /// <remarks>
    /// Checked before the engine is built, because <c>MatchEngine</c> would throw and the client
    /// would get a dropped connection instead of a message: a deck the format forbids is a game
    /// state, not an exception. The default accepts everything, because a format with no deck
    /// restriction is the normal case and a game that has not written this yet should not be
    /// blocked by a hook it does not know about.
    /// </remarks>
    string? ValidateDeckForConfiguration(string format, IReadOnlyList<string> deck) => null;

    /// <summary>
    /// Sets how players are seated: against everyone, in teams, or free-for-all.
    /// </summary>
    /// <param name="seating">The seating to use.</param>
    /// <param name="teams">
    /// Which players share a team, one list per team. Ignored for a seating that has none.
    /// </param>
    /// <remarks>
    /// <para>
    /// Seating is not a lobby concept: a lobby offers "two versus two" and "free-for-all", and
    /// whether that is two teams of two or four players each fighting alone is a question about the
    /// game's losing conditions. A game may answer it from <see cref="LobbyFormat"/>; a game where a
    /// team is not the same idea answers it differently. The default accepts the choice and forms
    /// no teams, which is correct for a game that only plays one player against another.
    /// </para>
    /// <para>
    /// Separate from <see cref="EnableFormatRules"/> on purpose: the format decides what is
    /// mandatory, this sets what the lobby asked for. A format that fixes the seating - a
    /// free-for-all leader format, whatever the lobby says - sets it in its own hook and this one
    /// runs first, or must not run at all.
    /// </para>
    /// </remarks>
    void ConfigureSeating(Seating seating, IReadOnlyList<IReadOnlyList<PlayerId>>? teams = null)
    {
    }

    /// <summary>
    /// Turns on the rules a format fixes rather than lets a lobby choose.
    /// </summary>
    /// <remarks>
    /// A leader format is the case: free-for-all, forty life, and a player with an empty
    /// library stays in the game - so a lobby's life setting must not override it. The default does
    /// nothing, and a game whose formats all follow the lobby's settings needs no hook here.
    /// </remarks>
    void EnableFormatRules()
    {
    }

    /// <summary>
    /// The score system used when a game module does not define its own.
    /// </summary>
    /// <remarks>
    /// One instance, not a new one per access: a game that compares score systems by reference would
    /// otherwise be handed a fresh object every time and find them unequal.
    /// </remarks>
    static IScoreSystem DefaultScoreSystem { get; } = new DefaultLifeScoreSystem();

    /// <summary>True if the player currently holds priority (CR 117.3).</summary>
    bool HasPriority(MatchState state, PlayerId player);

    /// <summary>
    /// Turns a stored phase context back into a live one.
    ///
    /// A snapshot carries the phase context as JSON, because it is a game module's own type and the
    /// core must not know its shape. Restoring it therefore has to go back through the module - the
    /// alternative is a core that can rebuild one game's combat step, which is a second and inevitably
    /// divergent implementation of the format.
    ///
    /// Returns null for a context the module does not recognise, or for a game with no phase context
    /// at all. A null here means the restored match has no step in progress, which is correct for most
    /// phases and wrong for combat - so a module that uses a context must implement this.
    /// </summary>
    IPhaseContext? ParsePhaseContext(string json) => null;

    /// <summary>
    /// Rebuilds one ability from a snapshot, for a stack entry that is being restored.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The same reason <see cref="ParsePhaseContext"/> exists, and the same shape: an ability is a
    /// game module's own object, and a core that tried to rebuild one would be a second,
    /// divergent implementation of the format.
    /// </para>
    /// <para>
    /// This is not hypothetical. The stack was serialised into every snapshot and never read back,
    /// because <c>ICardAbility</c> is an interface and the JSON serializer cannot construct one. A
    /// rewind in the middle of a spell sequence therefore lost the stack: the cards came back, the
    /// turn came back, and everything waiting to resolve silently did not.
    /// </para>
    /// <para>
    /// Returns null for an ability the module does not recognise. A stack entry with a null ability
    /// is still on the stack and still resolves - it does nothing - which is better than a restore
    /// that throws and takes the whole match with it.
    /// </para>
    /// </remarks>
    ICardAbility? ParseCardAbility(string json) => null;

    /// <summary>Validates module counters before snapshot restore mutates the live match.</summary>
    bool TryValidateCounters(IReadOnlyDictionary<string, long> counters, out string? error)
    {
        error = null;
        return true;
    }

    /// <summary>
    /// Hands the module its own id counters back after a snapshot restore.
    ///
    /// A game module keeps whatever counters it needs - stack item ids, ability ids - and they are
    /// part of the state, not bookkeeping around it: a match that restores its board but keeps
    /// counting up is not the match that was rolled back, it only looks like it. A stack item is
    /// identified by its id, so a re-used number is not a cosmetic difference either.
    ///
    /// The alternative - the core holding a counter per module - puts one game's knowledge in the core and
    /// would need a second copy of the same mechanism for every game. The core cannot know which
    /// numbers a module counts, so it asks.
    /// </summary>
    void RestoreCounters(IReadOnlyDictionary<string, long> counters) { }

    /// <summary>
    /// Creates a separate rules instance for snapshot inspection, preserving module configuration
    /// but not mutable match state. Immutable card definitions may be shared. A module without
    /// this capability returns null; inspection must never initialize or restore the live rules.
    /// </summary>
    IGameRules? CreateSnapshotRules() => null;

    /// <summary>
    /// The module's own id counters, by name. Empty by default.
    ///
    /// Paired with <see cref="RestoreCounters"/>, and named rather than positional for the same
    /// reason: the core does not know what a module counts, and a positional pair would have to.
    /// </summary>
    IReadOnlyDictionary<string, long> CounterValues() =>
        new Dictionary<string, long>();

    /// <summary>Read-only state-aware snapshot capture; defaults to the existing module counters.</summary>
    IReadOnlyDictionary<string, long> CounterValues(MatchState state) => CounterValues();

    /// <summary>Phases in which a player may activate abilities or cast from a given zone.</summary>
    bool AllowsPriorityActions(PlayerId player);

    /// <summary>Full legality check for one action. Never throws for player error, only for programming errors.</summary>
    ActionResult Validate(MatchState state, GameAction action);

    /// <summary>
    /// Validates player-target intent before ordinary validation or execution. Modules must opt in
    /// with authoritative target rules; accepting a typed transport field is not rules support.
    /// </summary>
    ActionResult ValidatePlayerTargets(MatchState state, GameAction action)
    {
        var targets = action switch
        {
            PlayCardAction play => play.PlayerTargets,
            ActivateAbilityAction activate => activate.PlayerTargets,
            _ => Array.Empty<PlayerId>(),
        };
        return targets is { Count: 0 } ? ActionResult.AcceptedResult
            : ActionResult.Rejected("This rules module does not support player targets.");
    }

    /// <summary>
    /// Whether <paramref name="viewer"/> may receive normal card details in the public/table
    /// projection. Private underlying-identity inspection is separately authorized by
    /// CanInspectHiddenCard and must never be used as current table characteristics.
    /// </summary>
    bool CanSeeCard(MatchState state, PlayerId viewer, CardInstance card);

    /// <summary>Permission to inspect underlying printed identity without exposing current
    /// gameplay details through CanSeeCard. Denied by default for other modules.</summary>
    bool CanInspectHiddenCard(MatchState state, PlayerId viewer, CardInstance card) => false;

    /// <summary>Recipient-safe stack text. Modules may redact private source identity without
    /// modifying authoritative entries or their resolutions.</summary>
    string GetStackDescription(MatchState state, PlayerId viewer, StackEntry entry) => entry.Description;

    /// <summary>Optional public draw instruction; modules must opt in without exposing private programs.</summary>
    AnnouncedPlayerDraw? GetAnnouncedPlayerDraw(MatchState state, PlayerId viewer, StackEntry entry) => null;

    /// <summary>
    /// The current player being attacked by this card, or null when the module cannot publish
    /// one. Called only for authorized card details; the attacking player is not the defender.
    /// This read-only projection must not change combat or infer a target from seat order.
    /// </summary>
    PlayerId? GetAttackDefender(MatchState state, CardInstance card) => null;

    /// <summary>Optional current card attack target. Export still requires disclosed endpoint details.</summary>
    CardInstanceId? GetAttackTarget(MatchState state, CardInstance card) => null;

    /// <summary>Executes a validated action. Calling this with an illegal action is a programming error.</summary>
    void Execute(MatchState state, GameAction action, IEffectRuntime runtime);

    /// <summary>Checks and applies state-based actions. Returns the descriptions of what was applied.</summary>
    IReadOnlyList<string> ApplyStateBasedActions(MatchState state, IEffectRuntime runtime);

    /// <summary>Observes an actual untapped-to-tapped transition after its event; defaults to no action.</summary>
    void OnCardTapped(MatchState state, CardInstanceId card, IEffectRuntime runtime) { }

    /// <summary>Observes an actual tapped-to-untapped transition after its event; defaults to no action.</summary>
    void OnCardUntapped(MatchState state, CardInstanceId card, IEffectRuntime runtime) { }

    /// <summary>Observes counters put on a card (after their event, one call per placement); defaults to no action.</summary>
    void OnCountersAdded(MatchState state, CardInstanceId card, string counterType, int amount, IEffectRuntime runtime) { }

    /// <summary>Observes the old battlefield object immediately before a runtime zone move.</summary>
    void OnBattlefieldDeparture(MatchState state, CardInstanceId card, ZoneId destination) { }

    /// <summary>Observes a completed runtime zone move; default modules need no bookkeeping.</summary>
    void OnCardZoneChanged(MatchState state, CardInstanceId card, ZoneId from, ZoneId to) { }

    /// <summary>Observes a completed move with event-emitting runtime access, preserving older module callbacks.</summary>
    void OnCardZoneChanged(MatchState state, CardInstanceId card, ZoneId from, ZoneId to, IEffectRuntime runtime)
        => OnCardZoneChanged(state, card, from, to);

    /// <summary>Read-only entry modifier queried before movement; true initializes tapped without a tap event.</summary>
    bool ShouldEnterTapped(MatchState state, CardInstanceId card, ZoneId from, ZoneId to) => false;

    /// <summary>
    /// A replacement of a zone move's destination ("exile it instead"), queried before a single-card move.
    /// Default modules keep the requested destination.
    /// </summary>
    ZoneId ReplaceDestination(MatchState state, CardInstanceId card, ZoneId from, ZoneId to) => to;

    /// <summary>
    /// A replacement of one card's destination inside a group move (exile, sacrifice or mill together), queried before the
    /// group moves. Default modules keep the requested destination; <see cref="ReplaceDestination"/> stays single-card.
    /// </summary>
    ZoneId ReplaceGroupDestination(MatchState state, CardInstanceId card, ZoneId from, ZoneId to) => to;

    /// <summary>
    /// Where the top card of a player's library goes instead of their hand when a draw would put it there; null keeps the
    /// draw (the default). A replaced draw is no draw (CR 614.6): the card moves there and no draw event is published.
    /// </summary>
    ZoneId? ReplaceDrawnCard(MatchState state, PlayerId player, CardInstanceId card) => null;

    /// <summary>Optional replacement counter state for a new battlefield object. Null keeps legacy behavior.</summary>
    IReadOnlyList<(string Type, int Amount)>? BattlefieldEntryCounters(MatchState state, CardInstanceId card, ZoneId from) => null;

    /// <summary>Everything a player may do right now. Drives the UI, bots, and replay validation.</summary>
    IReadOnlyList<LegalAction> GetLegalActions(MatchState state, PlayerId player);

    /// <summary>Current legacy outcome, or null if ongoing or not representable by this enum.</summary>
    MatchOutcome? GetOutcome(MatchState state);

    /// <summary>Whether the match has ended, even if its winners do not fit the legacy outcome.</summary>
    bool IsMatchConcluded(MatchState state) => GetOutcome(state) is not null;

    /// <summary>Whether to show stored decisions to their respective players. Does not grant permission to answer.</summary>
    bool ShouldShowPendingDecisionsInView(MatchState state) => true;

    /// <summary>Initial setup: libraries, hands, life totals, first turn player.</summary>
    void Setup(MatchState state, MatchConfig config, IRandomSource rng, IEffectRuntime runtime);

    /// <summary>Runs immediately after loss is recorded, before its event is dispatched.</summary>
    void OnPlayerLost(MatchState state, PlayerId player, IEffectRuntime runtime) { }

    /// <summary>A player's life total went up by <paramref name="amount"/> in one life-gain event.</summary>
    void OnLifeGained(MatchState state, PlayerId player, int amount, IEffectRuntime runtime) { }

    /// <summary>Replacement effects on counters being put on a card ("that many plus one ... are put on it instead").</summary>
    int ReplaceCountersPut(MatchState state, CardInstanceId card, string counterType, int amount) => amount;

    /// <summary>Replacement effects on a life gain before it happens ("you gain twice that much life instead").</summary>
    int ReplaceLifeGain(MatchState state, PlayerId player, int amount) => amount;

    /// <summary>A player's life total went down by <paramref name="amount"/> in one life-loss event (damage included).</summary>
    void OnLifeLost(MatchState state, PlayerId player, int amount, IEffectRuntime runtime) { }

    /// <summary>A player drew one card (CR 121.1); called once per card drawn.</summary>
    void OnCardDrawn(MatchState state, PlayerId player, CardInstanceId card, IEffectRuntime runtime) { }

    /// <summary>A player rolled one or more dice (CR 706.2); called once per roll event with the die count.</summary>
    void OnDiceRolled(MatchState state, PlayerId player, int count, IEffectRuntime runtime) { }

    /// <summary>A token was created for a player (CR 111.1); called once per token.</summary>
    void OnTokenCreated(MatchState state, PlayerId player, IEffectRuntime runtime) { }

    /// <summary>
    /// How many tokens each token that would be created for this player actually becomes
    /// (CR 111.1 replacement effects, e.g. token doublers). Asked before a creation group is
    /// built; 1 when no replacement applies.
    /// </summary>
    int TokenCreationMultiplier(MatchState state, PlayerId controller) => 1;

    /// <summary>
    /// How many cards each card this player would draw becomes (CR 121.2 replacement effects,
    /// e.g. draw doublers). Asked once per logical draw before any card moves; 1 when no
    /// replacement applies.
    /// </summary>
    int DrawCardMultiplier(MatchState state, PlayerId player) => 1;

    /// <summary>
    /// A player performed a named keyword action of the game ("scry", "surveil"; CR 701), reported by the effect that
    /// performed it so the game's rules can collect the triggers that watch it.
    /// </summary>
    void OnPlayerAction(MatchState state, PlayerId player, string action, IEffectRuntime runtime) { }

    /// <summary>Module-owned stack preflight before snapshot restoration changes live state.
    /// Existing modules retain their restore policy unless they opt into stricter validation.</summary>
    bool TryValidateSnapshotStack(IReadOnlyList<MatchSnapshot.SnapshotStackEntry> stack, out string? error)
    {
        error = null;
        return true;
    }

    /// <summary>Read-only module validation of saved decision bindings before restoring any live state.
    /// Other modules retain their existing restore policy unless they opt in.</summary>
    bool TryValidateSnapshotDecisions(MatchSnapshot.SnapshotState state, out string? error)
    {
        error = null;
        return true;
    }

    /// <summary>
    /// Authoritative current stats for an already disclosed card. Null preserves the generic
    /// printed-plus-modifiers projection. This read-only hook must not expose concealed identity.
    /// </summary>
    (int Power, int Toughness)? GetCardStatsForView(MatchState state, CardInstance card) => null;

    /// <summary>
    /// The printed numbers of a card the viewer may inspect without seeing it on the table (a card offered from a deck).
    /// Null keeps the definition's Power and Toughness; a game that prints another number (a level) names it here.
    /// </summary>
    (int Power, int Toughness)? GetPrintedStatsForView(CardDefinition definition) => null;

    /// <summary>Current types for an already disclosed card. Null preserves printed types.
    /// Called only after normal-detail authorization, never for private inspection.</summary>
    IReadOnlyList<string>? GetCardTypesForView(MatchState state, CardInstance card) => null;

    /// <summary>Current keywords for an already disclosed card. Null preserves printed keywords.
    /// Called only after normal-detail authorization, never for private inspection.</summary>
    IReadOnlyList<string>? GetCardKeywordsForView(MatchState state, CardInstance card) => null;

    /// <summary>Public per-source counters only. Never include hidden card identities or private pools.</summary>
    IReadOnlyList<SourceCounterView> GetPlayerPublicCountersForView(MatchState state, PlayerId player) => Array.Empty<SourceCounterView>();

    /// <summary>Module-owned destruction permission; default modules preserve ordinary destruction.</summary>
    bool CanDestroyPermanent(MatchState state, CardInstance card) => true;

    /// <summary>Optionally replaces a permitted destruction. The default leaves destruction unchanged.</summary>
    bool TryReplaceDestruction(MatchState state, IEffectRuntime runtime, CardInstance card, bool allowRegeneration) => false;

    /// <summary>Opt in to a token's ordinary destruction move/events before module-owned retirement.</summary>
    bool TokensUseNormalDestruction => false;

    /// <summary>Public current step only; never include private choices or hidden card data.</summary>
    string? GetPhaseStepForView(MatchState state) => null;

    /// <summary>Public seat taking a mandatory step action instead of passing priority, if projected.</summary>
    PlayerId? GetRequiredActionPlayerForView(MatchState state) => null;

    /// <summary>Places pending triggers after stabilized state-based actions, before publishing priority.
    /// Returns whether state changed. Default modules retain their existing behavior.</summary>
    bool PlacePendingTriggers(MatchState state, IEffectRuntime runtime) => false;

    /// <summary>Own disclosed card's current funding requirement; null means no supported planning data.</summary>
    ResourceFundingCost? GetResourceCostForView(MatchState state, CardInstance card, PlayerId viewer) => null;

    /// <summary>Optional, viewer-authorized availability of a permanent's tap-symbol cost.</summary>
    bool? GetTapCostAvailabilityForView(MatchState state, CardInstance card, PlayerId viewer) => null;

    /// <summary>Module-authorized opponents of this viewer, or null when unavailable.</summary>
    IReadOnlyList<PlayerId>? GetOpponentsForView(MatchState state, PlayerId viewer) => null;
    /// <summary>
    /// Own disclosed battlefield permanent's current activation funding requirements; null means the
    /// module publishes none. Each entry prices one named ability of that permanent, which is a
    /// different number from the cost of casting the card.
    /// </summary>
    IReadOnlyList<ActivationFundingCost>? GetActivationCostsForView(MatchState state, CardInstance card,
        PlayerId viewer) => null;

    /// <summary>Living opposing seats under this module's current seating policy.</summary>
    IReadOnlyList<PlayerId> OpponentsOf(MatchState state, PlayerId player) =>
        state.OpponentsOf(player).Where(opponent => !opponent.HasLost).Select(opponent => opponent.Id).ToArray();
}

/// <summary>Shared services an effect or rule needs while executing. Implemented by the engine, not by games.</summary>
public interface IEffectRuntime
{
    MatchState State { get; }

    IRandomSource Rng { get; }

    /// <summary>Stops playback before a repaired instruction when the recording predates the repair.</summary>
    void RequireReplayRepairRevision() { }

    /// <summary>Reports a keyword action a player performed (see <c>IGameRules.OnPlayerAction</c>).</summary>
    void ReportPlayerAction(PlayerId player, string action) { }

    /// <summary>Reports a dice roll of <paramref name="count"/> dice by a player so the rules can collect "whenever you roll" triggers.</summary>
    void ReportDiceRoll(PlayerId player, int count) { }

    /// <summary>Moves a card between zones, updating owner/controller/flags and emitting an event.</summary>
    void MoveCard(CardInstanceId card, ZoneId to);

    /// <summary>Moves a card onto the battlefield with its tapped status set before publishing entry.</summary>
    void MoveCardToBattlefieldTapped(CardInstanceId card) =>
        throw new NotSupportedException("This effect runtime does not support tapped battlefield entry.");

    /// <summary>Moves a card onto the battlefield with replacement counters set before publishing entry.</summary>
    void MoveCardToBattlefieldWithCounters(CardInstanceId card, IReadOnlyList<(string Type, int Amount)> counters) =>
        throw new NotSupportedException("This effect runtime does not support battlefield entry with explicit counters.");

    /// <summary>Moves a group onto the battlefield using one pre-entry state and publishes after placement.</summary>
    void MoveCardsToBattlefieldTogether(IReadOnlyList<CardInstanceId> cards) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous battlefield entry.");

    /// <summary>
    /// Puts several cards onto the battlefield tapped as one simultaneous event (each under its current controller), so every
    /// entry trigger sees the whole group.
    /// </summary>
    void MoveCardsToBattlefieldTappedTogether(IReadOnlyList<CardInstanceId> cards) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous tapped battlefield entry.");
    /// <summary>Exiles the current graveyard as one group, then publishes each ordinary zone change.</summary>
    void ExileGraveyardTogether(PlayerId player) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous graveyard exile.");

    /// <summary>Exiles the physical cards in the selected graveyards as a single group.</summary>
    void ExileGraveyardsTogether(IReadOnlyList<PlayerId> players) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous graveyard exile.");

    /// <summary>Exiles matching physical cards from one graveyard as a group and returns the number moved.</summary>
    int ExileFromGraveyardTogether(PlayerId player, Func<CardDefinition, bool> matches) =>
        throw new NotSupportedException("This effect runtime does not support filtered simultaneous graveyard exile.");

    /// <summary>Exiles all current graveyards as one group before publishing any member's zone change.</summary>
    void ExileAllGraveyardsTogether() =>
        throw new NotSupportedException("This effect runtime does not support simultaneous exile across all graveyards.");

    /// <summary>Exiles matching physical cards as one group and returns how many this instruction moved.</summary>
    int ExileFromAllGraveyardsTogether(Func<CardDefinition, bool> matches) =>
        throw new NotSupportedException("This effect runtime does not support filtered simultaneous graveyard exile.");

    /// <summary>Moves a captured group from battlefield, hand or graveyard to owner exile before publishing any move.</summary>
    void ExileCardsTogether(IReadOnlyList<CardInstanceId> cards) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous exile.");

    /// <summary>Moves the captured library-card group to its owners' graveyards before publishing zone changes.</summary>
    void MillCardsTogether(PlayerId player, IReadOnlyList<CardInstanceId> cards) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous mill.");
    /// <summary>Moves a selected group from the player's library to their graveyard in top-first order.</summary>
    void MoveLibraryCardsToGraveyardTogether(PlayerId player, IReadOnlyList<CardInstanceId> cards) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous library-to-graveyard moves.");

    /// <summary>Sacrifices battlefield permanents to their owners' graveyards as one group (not destruction).</summary>
    void SacrificePermanentsTogether(IReadOnlyList<CardInstanceId> cards) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous sacrifice.");

    /// <summary>Places one looked-at card in hand and the rest in top-first graveyard order, without drawing.</summary>
    void PutLibraryPrefixIntoHandAndGraveyard(PlayerId player, CardInstanceId chosen, IReadOnlyList<CardInstanceId> graveyardOrder) =>
        throw new NotSupportedException("This effect runtime does not support ordered library-to-hand and graveyard moves.");

    /// <summary>Moves selected hand cards to their owners' graveyards before publishing any move.</summary>
    void DiscardCardsTogether(IReadOnlyList<CardInstanceId> cards) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous discard.");

    /// <summary>Returns a group from the player's graveyard before publishing any move, with an optional command-zone replacement.</summary>
    void ReturnGraveyardCardsTogether(PlayerId player, IReadOnlyList<CardInstanceId> cards, CardInstanceId? toCommandZone = null) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous graveyard return.");

    /// <summary>Moves into a specified library with top placement established before the zone event.</summary>
    void MoveCardToLibraryTop(CardInstanceId card, PlayerId libraryOwner) =>
        throw new NotSupportedException("This effect runtime does not support ordered library entry.");

    /// <summary>Reorders a current library card without changing its zone, object state or disclosed identity.</summary>
    void PutLibraryCardOnBottom(CardInstanceId id)
    {
        var card = State.Cards.Get(id);
        if (card.Zone.Kind != ZoneKind.Library || !State.TryGetZone(card.Zone, out var library)
            || !library.Order.Contains(id))
            throw new InvalidOperationException("The card is not in its library.");
        library.Remove(id);
        library.InsertAtBottom(id);
        Log($"{card.Owner} puts a card on the bottom of their library.");
    }

    /// <summary>Validates a complete current library-prefix partition before replacing its order once.</summary>
    void ReorderLibraryPrefix(PlayerId player, IReadOnlyList<CardInstanceId> looked,
        IReadOnlyList<CardInstanceId> keepOnTop, IReadOnlyList<CardInstanceId> putOnBottom)
    {
        ArgumentNullException.ThrowIfNull(looked);
        ArgumentNullException.ThrowIfNull(keepOnTop);
        ArgumentNullException.ThrowIfNull(putOnBottom);
        var library = State.Zone(ZoneId.Of(ZoneKind.Library, player));
        var prefix = looked.ToArray();
        var top = keepOnTop.ToArray();
        var bottom = putOnBottom.ToArray();
        var partition = top.Concat(bottom).ToArray();
        if (prefix.Length == 0 || !library.Order.Take(prefix.Length).SequenceEqual(prefix)
            || prefix.Distinct().Count() != prefix.Length || partition.Length != prefix.Length
            || partition.Distinct().Count() != partition.Length || !prefix.ToHashSet().SetEquals(partition)
            || prefix.Any(id => State.Cards.TryGet(id) is not { } card || card.Owner != player || card.Zone != library.Id))
            throw new InvalidOperationException("The library prefix or its placement is no longer valid.");
        // Materialize before Zone.Reorder clears its backing list; never enumerate that list lazily during replacement.
        var order = top.Concat(library.Order.Skip(prefix.Length)).Concat(bottom).ToArray();
        library.Reorder(order);
        Log($"{player} orders {prefix.Length} cards in their library.");
    }

    void DrawCard(PlayerId player, int count = 1);

    void DealDamage(CardInstanceId card, int amount, string source);

    /// <summary>Deals permanent damage through prevention and game-specific consequences; returns damage actually dealt.</summary>
    int DealDamageWithResult(CardInstanceId card, int amount, string source) =>
        throw new NotSupportedException("This effect runtime does not report permanent damage results.");

    /// <summary>Deals permanent damage without reducing a prevention shield, retaining ordinary damage consequences.</summary>
    int DealUnpreventableDamageToPermanent(CardInstanceId card, int amount, string source) =>
        throw new NotSupportedException("This effect runtime does not support unpreventable permanent damage.");

    /// <summary>Processes source-aware player damage through the game's rules, not a life-loss shortcut.</summary>
    int DealDamageToPlayer(PlayerDamage damage) =>
        throw new NotSupportedException("This effect runtime does not support player damage.");

    /// <summary>Moves a permanent to its owner's graveyard as a destruction (still fires death triggers).</summary>
    void DestroyPermanent(CardInstanceId card, string source);

    /// <summary>Destruction with an explicit game-specific replacement restriction.</summary>
    void DestroyPermanent(CardInstanceId card, string source, bool allowRegeneration)
    {
        if (!allowRegeneration)
            throw new NotSupportedException("This runtime does not support restricted destruction.");
        DestroyPermanent(card, source);
    }

    /// <summary>
    /// Destroys a group of permanents as one event (CR 701.8a, 603.10a): each member's prohibition or
    /// replacement is applied first, then every remaining member leaves the battlefield together - each departure
    /// hook sees the whole group still on the battlefield - and only then are the zone changes and the destruction
    /// events published, in input order. Returns the members that left the battlefield this way.
    /// </summary>
    IReadOnlyList<CardInstanceId> DestroyPermanentsTogether(IReadOnlyList<CardInstanceId> cards, string source) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous destruction.");

    /// <summary>Marks a player as having lost, with the reason the log and the client will show.</summary>
    void PlayerLost(PlayerId player, string reason);

    void GainLife(PlayerId player, int amount);

    void LoseLife(PlayerId player, int amount);

    void AddCounter(CardInstanceId card, string counterType, int amount);

    /// <summary>
    /// Puts counters on a card that stop applying at the start of a given turn.
    /// </summary>
    /// <remarks>
    /// <b>On the interface as well as on the engine.</b> A counter with a printed lifetime - a stun
    /// counter (CR 702.19a), delay, ice, age - can only be created through this overload, and every
    /// effect in every game goes through the runtime rather than through the engine directly. Leaving
    /// it off here would mean the rule in <c>UntapAll</c> reads a value that no effect can set.
    /// </remarks>
    /// <param name="card">Which card.</param>
    /// <param name="counterType">The counter's name.</param>
    /// <param name="amount">How many to add.</param>
    /// <param name="expiresOnTurn">
    /// The turn number at whose start these counters stop applying, or int.MaxValue for none.
    /// </param>
    void AddCounter(CardInstanceId card, string counterType, int amount, int expiresOnTurn);

    void Tap(CardInstanceId card);

    /// <summary>Taps the group before publishing any tap or observing tap triggers.</summary>
    void TapTogether(IReadOnlyList<CardInstanceId> cards) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous tapping.");

    void Untap(CardInstanceId card);

    /// <summary>Applies replacements, then untaps the remaining group before publishing any untap.</summary>
    void UntapTogether(IReadOnlyList<CardInstanceId> cards) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous untapping.");

    CardInstance CreateToken(string definitionId, PlayerId controller, ZoneId to);

    /// <summary>Creates a group of identical battlefield tokens before publishing any arrival.</summary>
    IReadOnlyList<CardInstance> CreateBattlefieldTokensTogether(string definitionId, PlayerId controller, int count) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous token creation.");
    /// <summary>Creates a group whose tapped status is initialized before any arrival is published.</summary>
    IReadOnlyList<CardInstance> CreateBattlefieldTokensTogether(string definitionId, PlayerId controller, int count, bool entersTapped) =>
        !entersTapped ? CreateBattlefieldTokensTogether(definitionId, controller, count)
        : throw new NotSupportedException("This effect runtime does not support simultaneous tapped token creation.");

    /// <summary>Creates one battlefield token per definition, with one shared arrival.</summary>
    IReadOnlyList<CardInstance> CreateBattlefieldTokensTogether(IReadOnlyList<string> definitionIds, PlayerId controller) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous mixed token creation.");

    /// <summary>
    /// Creates one battlefield token per entry, each under its own controller, with one shared arrival: the tokens
    /// several players create at the same time ("each player creates", CR 101.4 / 805.6).
    /// </summary>
    IReadOnlyList<CardInstance> CreateBattlefieldTokensTogether(IReadOnlyList<(string DefinitionId, PlayerId Controller)> tokens, bool entersTapped) =>
        throw new NotSupportedException("This effect runtime does not support simultaneous token creation for several players.");

    void AddCounterModifier(CardInstanceId card, StatModifier modifier);

    void Shuffle(ZoneId zone);

    /// <summary>Shuffles a library without randomizing the specified cards that remain in it.</summary>
    void ShuffleLibraryExcept(PlayerId libraryOwner, IReadOnlyList<CardInstanceId> excluded) =>
        throw new NotSupportedException("This effect runtime does not support excluded-card library shuffling.");

    /// <summary>Shuffles the other cards and publishes the order only after placing the selected card on top.</summary>
    void ShuffleLibraryPuttingOnTop(PlayerId libraryOwner, CardInstanceId card) =>
        throw new NotSupportedException("This effect runtime does not support atomic top-card library shuffling.");

    /// <summary>Shuffles the other cards and inserts the selected card at the specified zero-based index, or at the bottom if shorter.</summary>
    void ShuffleLibraryPuttingAtIndex(PlayerId libraryOwner, CardInstanceId card, int index) =>
        throw new NotSupportedException("This effect runtime does not support atomic indexed library shuffling.");

    /// <summary>Shuffles the rest of the library and publishes the final order with the chosen card on top.</summary>
    void ShuffleLibraryWithCardOnTop(PlayerId libraryOwner, CardInstanceId card) =>
        throw new NotSupportedException("This effect runtime does not support a shuffle with top placement.");

    /// <summary>
    /// Moves every card of a zone into a player's library and shuffles it (CR 400.7).
    /// </summary>
    /// <remarks>
    /// "Shuffle this and your graveyard into your library" is one of the most
    /// repeated sentences in multiplayer decks, and it is a zone-to-zone move of a whole pile rather than a
    /// move of a card the effect happens to be holding. Expressed as a runtime call rather than as
    /// the effect reaching into the state, because moving every card in a zone is exactly the kind of
    /// mutation that has to be event-emitting: a graveyard that empties without events leaves a replay
    /// that says the cards are still there.
    /// </remarks>
    void ShuffleZoneInto(ZoneId from, PlayerId owner);

    void CreateDecision(DecisionRequest request);

    /// <summary>Hands out a decision id, so an effect never has to invent one.</summary>
    /// <remarks>
    /// Ids are server-owned and monotonic. An effect that built its own id could collide with a
    /// decision the engine already made, and a collided answer would be applied to the wrong request.
    /// </remarks>
    DecisionId NewDecisionId();

    void Emit(GameEvent evt);

    void Log(string message, PlayerId? audience = null);

    /// <summary>Queries the active rules policy, including teams, without exposing the rules object.</summary>
    IReadOnlyList<PlayerId> OpponentsOf(PlayerId player) =>
        throw new NotSupportedException("This effect runtime does not expose its rules module's opponent policy.");
}

/// <summary>Match configuration. Immutable once the match starts.</summary>
public sealed record MatchConfig
{
    public required IReadOnlyList<PlayerConfig> Players { get; init; }

    public int StartingLife { get; init; } = 20;

    public int StartingHandSize { get; init; } = 7;

    public int MaxTurnSeconds { get; init; } = 0;

    public int MaxDecisionSeconds { get; init; } = 0;

    public string RulesVersion { get; init; } = "0";

    public IReadOnlyDictionary<string, string> Options { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    public static MatchConfig TwoPlayer(string nameA, string deckA, string deckB, string nameB) => new()
    {
        Players = new[]
        {
            new PlayerConfig { DisplayName = nameA, DeckListId = deckA },
            new PlayerConfig { DisplayName = nameB, DeckListId = deckB },
        },
    };
}

public sealed record PlayerConfig
{
    public required string DisplayName { get; init; }

    public required string DeckListId { get; init; }

    public int StartingLife { get; init; }

    public bool IsBot { get; init; }

    public string? BotDifficulty { get; init; }

    /// <summary>
    /// The finish of this seat's own copies by card definition id (<see cref="CardFinish"/> values), for every
    /// printing whose copies are not ordinary; null when none are.
    /// </summary>
    /// <remarks>
    /// Cosmetic, and recorded with the configuration so a replay shows the same copies. The room fills it from the
    /// deck the seat chose, after the game's own check of which finishes a printing was offered in.
    /// </remarks>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? Finishes { get; init; }

    /// <summary>
    /// The finish of each of this seat's own copies by card definition id (<see cref="CardFinish"/> values, one entry per
    /// copy), for every printing whose copies differ - two foil copies beside two ordinary ones; null when none do.
    /// </summary>
    /// <remarks>
    /// Beside <see cref="Finishes"/>, which keeps the printings whose copies share one finish, so a configuration or a
    /// replay written before copies could differ reads as it did. Cosmetic like it, and recorded with it.
    /// </remarks>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, IReadOnlyList<string>>? MixedFinishes { get; init; }
}

/// <summary>
/// How a match ended.
///
/// The named values are kept for the two-player case, which is the common one and the one most
/// callers switch on. Any seating beyond that is expressed through <see cref="Winners"/> and
/// <see cref="Teams"/>, because a free-for-all has no "player B" and a 2v2 has two winners - an
/// enum cannot say that without either inventing values per player count or lying about the
/// result.
/// </summary>
public enum MatchOutcome
{
    InProgress = 0,
    PlayerAWin = 1,
    PlayerBWin = 2,
    Draw = 3,
}
