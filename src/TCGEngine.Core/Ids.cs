// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>Stable identifier of a participant inside a match. Assigned by the match, never by a client.</summary>
public readonly record struct PlayerId(int Value)
{
    public static readonly PlayerId None = new(-1);

    public bool IsValid => Value >= 0;

    public override string ToString() => IsValid ? $"P{Value}" : "P<none>";
}

/// <summary>Stable identifier of one concrete card instance (a physical card, not a card definition).</summary>
public readonly record struct CardInstanceId(long Value)
{
    public static readonly CardInstanceId None = new(0);

    public bool IsValid => Value > 0;

    public override string ToString() => $"C{Value}";
}

/// <summary>Identifier of an activated/triggered ability that is currently resolving or on the stack.</summary>
public readonly record struct AbilityInstanceId(long Value)
{
    public static readonly AbilityInstanceId None = new(0);

    public bool IsValid => Value > 0;
}

/// <summary>Identifier of one entry on the effect stack.</summary>
public readonly record struct StackItemId(long Value)
{
    public static readonly StackItemId None = new(0);

    public bool IsValid => Value > 0;
}

/// <summary>Identifier of a pending decision request.</summary>
public readonly record struct DecisionId(long Value)
{
    public static readonly DecisionId None = new(0);

    public bool IsValid => Value > 0;
}

/// <summary>Identifier of one logged game event.</summary>
public readonly record struct GameEventId(long Value)
{
    public static readonly GameEventId None = new(0);

    public bool IsValid => Value > 0;
}

/// <summary>Counters placed on a permanent. Counters are a generic concept: every game decides what they mean.</summary>
public sealed class Counter : IEquatable<Counter>
{
    /// <param name="expiresOnTurn">
    /// The turn number at whose start this counter stops applying, or int.MaxValue for one that
    /// does not expire on its own.
    /// </param>
    /// <remarks>
    /// <para>
    /// <b>Set when the counter is created, never when it is read.</b> A counter whose lifetime was
    /// computed at the moment of checking would depend on when somebody looked at it - two players
    /// looking at the same counter in the same turn would get two different answers.
    /// </para>
    /// <para>
    /// The default <see cref="int.MaxValue"/> disables automatic expiry. Removal belongs to the
    /// module's specific rule or effect; a counter type alone does not imply a turn-based lifetime.
    /// Counters a game removes by its own replacement are not removed by expiry.
    /// </para>
    /// </remarks>
    public Counter(string type, int amount = 1, int expiresOnTurn = int.MaxValue)
    {
        if (string.IsNullOrWhiteSpace(type))
            throw new ArgumentException("Counter type must not be empty.", nameof(type));
        Type = type;
        Amount = amount;
        ExpiresOnTurn = expiresOnTurn;
    }

    public string Type { get; }

    /// <summary>The turn number at whose start this counter stops applying.</summary>
    public int ExpiresOnTurn { get; }

    public int Amount { get; private set; }

    public Counter Add(int delta)
    {
        if (delta == 0)
            return this;
        Amount += delta;
        return this;
    }

    public Counter Clone() => new(Type, Amount);

    public bool Equals(Counter? other) => other is not null && other.Type == Type && other.Amount == Amount;

    public override bool Equals(object? obj) => Equals(obj as Counter);

    public override int GetHashCode() => HashCode.Combine(Type, Amount);

    public override string ToString() => $"{Type}+{Amount}";
}

/// <summary>Who currently controls a card instance. Control can differ from ownership (e.g. stolen permanents).</summary>
public readonly record struct PlayerIdComparer : IEqualityComparer<PlayerId>
{
    public static readonly PlayerIdComparer Instance = new();

    public bool Equals(PlayerId x, PlayerId y) => x.Value == y.Value;

    public int GetHashCode(PlayerId obj) => obj.Value;
}
