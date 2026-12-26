// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>A resource pool a player holds (mana, energy, ammo, action points - each game names its own).</summary>
public sealed class ResourcePool
{
    private readonly Dictionary<string, int> _amounts = new(StringComparer.OrdinalIgnoreCase);

    public ResourcePool(params (string Type, int Amount)[] initial)
    {
        foreach (var (type, amount) in initial)
            Add(type, amount);
    }

    public IReadOnlyDictionary<string, int> Amounts => _amounts;

    public int this[string type] => _amounts.TryGetValue(type, out var v) ? v : 0;

    public void Add(string type, int amount)
    {
        if (string.IsNullOrWhiteSpace(type))
            throw new ArgumentException("Resource type must not be empty.", nameof(type));
        if (amount == 0)
            return;
        _amounts[type] = Math.Max(0, this[type] + amount);
    }

    public void Set(string type, int amount) => _amounts[type] = Math.Max(0, amount);

    public bool CanPay(IReadOnlyCollection<ICost> costs) => Evaluate(costs).Success;

    /// <summary>Evaluates a cost list without paying. The caller uses this for both validation and execution.</summary>
    public CostEvaluation Evaluate(IReadOnlyCollection<ICost> costs)
    {
        var required = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cost in costs)
        {
            var t = cost.ResourceType;
            if (string.IsNullOrEmpty(t))
                continue;
            required[t] = required.TryGetValue(t, out var cur) ? cur + cost.Amount : cost.Amount;
        }

        foreach (var (type, amount) in required)
        {
            if (this[type] < amount)
                return CostEvaluation.Failure($"Not enough {type}: need {amount}, have {this[type]}.");
        }

        return CostEvaluation.Ok(required);
    }

    /// <summary>
    /// Pays all costs. Callers MUST validate with <see cref="Evaluate"/> first, or tolerate the
    /// failure: a partially paid cost is a programming error, not a player error.
    /// </summary>
    public bool TryPay(IReadOnlyCollection<ICost> costs)
    {
        var eval = Evaluate(costs);
        if (!eval.Success)
            return false;
        foreach (var (type, amount) in eval.Required)
            Add(type, -amount);
        return true;
    }

    public ResourcePool Clone()
    {
        var clone = new ResourcePool();
        foreach (var (k, v) in _amounts)
            clone._amounts[k] = v;
        return clone;
    }
}

public readonly record struct CostEvaluation(bool Success, IReadOnlyDictionary<string, int> Required, string? Error)
{
    public static CostEvaluation Failure(string error) =>
        new(false, new Dictionary<string, int>(), error);

    public static CostEvaluation Ok(IReadOnlyDictionary<string, int> required) => new(true, required, null);
}

/// <summary>Base for any cost a player must pay: mana, life, sacrifice, discard, tap, exile, etc.</summary>
public interface ICost
{
    /// <summary>Non-empty for resource costs; empty for structural costs (sacrifice, tap, discard).</summary>
    string ResourceType { get; }

    int Amount { get; }

    /// <summary>Human-readable description for logs and UI.</summary>
    string Describe();
}

public sealed record ResourceCost(string ResourceType, int Amount) : ICost
{
    public string Describe() => $"{Amount}x{ResourceType}";
}

/// <summary>Requires the permanent to be untapped (e.g. a {T} activation cost).</summary>
public sealed record TapCost : ICost
{
    public string ResourceType => string.Empty;

    public int Amount => 0;

    public string Describe() => "tap";
}

/// <summary>Requires paying life (e.g. {1}{B}, Sacrifice: Pay 3 life).</summary>
public sealed record LifeCost(int LifeAmount) : ICost
{
    public string ResourceType => string.Empty;

    /// <summary>
    /// Always zero, and that is deliberate rather than forgotten.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>ICost.Amount</c> means "how much of the resource named by <c>ResourceType</c>", and life
    /// is not a resource pool: it is a number on the player. Returning the life amount here would
    /// let a caller that filters costs by resource type sum them and arrive at a total nobody
    /// asked for, and the one place that pays this cost - the ability payment path - pattern
    /// matches on the type instead.
    /// </para>
    /// <para>
    /// Returning the real number and returning zero are both wrong in opposite directions, and the
    /// second one fails loudly only if a caller reads it. Every current caller casts, so nothing
    /// reads it; the note is here because a future caller will not have read this comment.
    /// </para>
    /// </remarks>
    public int Amount => 0;

    public string Describe() => $"pay {LifeAmount} life";
}

/// <summary>Requires sacrificing permanents the player controls (target chosen during payment).</summary>
public sealed record SacrificeCost(int Count) : ICost
{
    public string ResourceType => string.Empty;

    public int Amount => 0;

    public string Describe() => $"sacrifice {Count}";
}

/// <summary>Requires discarding from hand.</summary>
public sealed record DiscardCost(int Count) : ICost
{
    public string ResourceType => string.Empty;

    public int Amount => 0;

    public string Describe() => $"discard {Count}";
}

/// <summary>Requires milling the top cards of the payer's library ("Mill a card", CR 701.13).</summary>
public sealed record MillCost(int Count) : ICost
{
    public string ResourceType => string.Empty;

    public int Amount => 0;

    public string Describe() => $"mill {Count}";
}
