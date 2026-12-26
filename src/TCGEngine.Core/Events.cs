// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// Events are the observation channel of the engine. Rules never talk to the network or the UI
/// directly; they emit events, and the server turns those into per-player views. This is the
/// single mechanism that makes hidden information enforceable.
/// </summary>
public abstract record GameEvent
{
    public GameEventId Id { get; internal set; }

    public int TurnNumber { get; internal set; }

    /// <summary>Stamp of the engine's logical clock, not wall-clock time. Keeps replays deterministic.</summary>
    public long LogicalTime { get; internal set; }
}

public sealed record TurnStartedEvent(PlayerId Player) : GameEvent;

public sealed record PhaseChangedEvent(string PreviousPhase, string NewPhase) : GameEvent;

public sealed record PriorityPassedEvent(PlayerId Player) : GameEvent;

public sealed record PriorityReceivedEvent(PlayerId Player) : GameEvent;

public sealed record PhasePriorityStartsEvent(PlayerId ActivePlayer) : GameEvent;

public sealed record CardDrawnEvent(PlayerId Player, CardInstanceId Card, bool IsKnown) : GameEvent;

public sealed record HandSizeChangedEvent(PlayerId Player, int NewSize) : GameEvent;

public sealed record CardPlayedEvent(
    PlayerId Player,
    CardInstanceId Card,
    string CardName,
    string ManaCost) : GameEvent;

public sealed record CreatureAttacksEvent(PlayerId Player, CardInstanceId Attacker) : GameEvent;

public sealed record BlockDeclaredEvent(PlayerId Defender, CardInstanceId Attacker, CardInstanceId Blocker) : GameEvent;

public sealed record BlocksDeclaredEvent(PlayerId Defender, IReadOnlyList<(CardInstanceId Attacker, CardInstanceId Blocker)> Blocks) : GameEvent;

public sealed record CombatDamageAssignedEvent(PlayerId Attacker, CardInstanceId AttackerCard, int Amount) : GameEvent;

public sealed record DamageDealtEvent(CardInstanceId Target, int Amount, string SourceDescription) : GameEvent;

/// <summary>A source-aware player damage instruction; damage is distinct from its score consequences.</summary>
public readonly record struct PlayerDamage(CardInstanceId Source, PlayerId Controller, PlayerId Target, int Amount, bool IsCombat = false);

/// <summary>Positive player damage actually processed by the rules, after prevention/replacement.</summary>
public sealed record PlayerDamageDealtEvent(PlayerDamage Damage) : GameEvent;

/// <summary>
/// Damage that was prevented and never dealt (CR 615).
/// </summary>
/// <remarks>
/// Its own event rather than a field on <see cref="DamageDealtEvent"/>, because a prevented amount
/// never becomes damage: a replay that recorded it as damage dealt with a smaller number would show a
/// creature as having been hurt when it was not.
/// </remarks>
public sealed record DamagePreventedEvent(CardInstanceId Target, int Amount, string SourceDescription) : GameEvent;

public sealed record LifeChangedEvent(PlayerId Player, int OldTotal, int NewTotal) : GameEvent;

public sealed record ResourceChangedEvent(PlayerId Player, string ResourceType, int OldAmount, int NewAmount) : GameEvent;

public sealed record ZoneChangedEvent(CardInstanceId Card, string CardName, ZoneId From, ZoneId To) : GameEvent;

/// <summary>
/// A permanent was destroyed and is on its way to its owner's graveyard (CR 704.5).
/// </summary>
/// <remarks>
/// Emitted by the core because the core is what destroys permanents, and heard by a rules module
/// because a rules module is what knows which triggers a death causes. The core cannot collect the
/// triggers itself - it does not know what a card says - and the rules module cannot destroy the
/// permanent itself, so the event is what joins them.
/// </remarks>
public sealed record PermanentDestroyedEvent(
    CardInstanceId Card,
    string CardName,
    PlayerId Controller,
    string Source) : GameEvent;

public sealed record CardTappedEvent(CardInstanceId Card) : GameEvent;

public sealed record CardUntappedEvent(CardInstanceId Card) : GameEvent;

public sealed record AbilityActivatedEvent(PlayerId Player, AbilityInstanceId Ability, CardInstanceId Source) : GameEvent;

public sealed record AbilityTriggeredEvent(PlayerId Player, AbilityInstanceId Ability, CardInstanceId Source) : GameEvent;

public sealed record StackItemPushedEvent(StackItemId Item, string Description) : GameEvent;

public sealed record StackItemResolvedEvent(StackItemId Item, string Description) : GameEvent;

public sealed record StateBasedActionsAppliedEvent(IReadOnlyList<string> AppliedActions) : GameEvent;

public sealed record CounterAddedEvent(CardInstanceId Card, string CounterType, int Amount) : GameEvent;

public sealed record TokenCreatedEvent(CardInstanceId Token, string TokenName, PlayerId Controller) : GameEvent;

public sealed record ShuffleEvent(PlayerId Player, long NewTopCardId, IReadOnlyList<CardInstanceId> Order) : GameEvent;

public sealed record DecisionRequestedEvent(DecisionId Decision, PlayerId Player, string Kind) : GameEvent;

public sealed record DecisionMadeEvent(DecisionId Decision, PlayerId Player, string Kind) : GameEvent;

public sealed record MatchStartedEvent(PlayerId First, PlayerId Second) : GameEvent;

public sealed record PlayerLostEvent(PlayerId Loser, PlayerId Winner, string Reason) : GameEvent;

public sealed record PlayerDrawnEvent(PlayerId Player) : GameEvent;

public sealed record UndoRequestEvent(PlayerId Player, int Steps) : GameEvent;

public sealed record LogLineEvent(PlayerId? Audience, string Message) : GameEvent;
