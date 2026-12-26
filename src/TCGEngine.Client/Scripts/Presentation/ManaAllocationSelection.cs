// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Local selection among received generic-payment vectors, never cost calculation.</summary>
public sealed class ManaAllocationSelection
{
    public static IReadOnlyList<string> Keys { get; } = Array.AsReadOnly(new[] {
        "mana:White", "mana:Blue", "mana:Black", "mana:Red", "mana:Green", "mana:Colorless" });
    private readonly (string Id, int[] Amounts)[] _options;
    private readonly int[] _amounts = new int[6];
    public PlayerView View { get; }
    public DecisionView Decision { get; }
    public int Total { get; }
    public long SelectedTotal => _amounts.Sum(n => (long)n);
    public string? SelectedOptionId => _options.SingleOrDefault(row => row.Amounts.SequenceEqual(_amounts)).Id;
    public int Amount(string key) => Index(key) is var i && i >= 0 ? _amounts[i] : 0;
    private static int Index(string key)
    {
        for (var i = 0; i < Keys.Count; i++) if (Keys[i] == key) return i;
        return -1;
    }

    private ManaAllocationSelection(PlayerView view, DecisionView decision, (string Id, int[] Amounts)[] options, int total)
    { View = view; Decision = decision; _options = options; Total = total; }

    public static ManaAllocationSelection? TryCreate(PlayerView view, string? gameId)
    {
        return null;
    }

    /// <summary>Rebind incomplete intent only to the same question, offers and authorized balances.</summary>
    public ManaAllocationSelection? RetainPartial(PlayerView latest, string? gameId)
    {
        if (SelectedTotal <= 0 || SelectedOptionId is not null || View.Viewer != latest.Viewer
            || TryCreate(latest, gameId) is not { } rebound
            || Decision.Id != rebound.Decision.Id || Decision.Kind != rebound.Decision.Kind
            || Decision.MinSelections != rebound.Decision.MinSelections
            || Decision.MaxSelections != rebound.Decision.MaxSelections
            || Decision.RequiresOrdering != rebound.Decision.RequiresOrdering
            || !Decision.Options.SequenceEqual(rebound.Decision.Options)
            || !View.Players.Single(p => p.Id == View.Viewer).PrivatePools.SequenceEqual(
                latest.Players.Single(p => p.Id == latest.Viewer).PrivatePools)) return null;
        Array.Copy(_amounts, rebound._amounts, _amounts.Length);
        return rebound;
    }

    public bool CanAdd(string key)
    {
        var index = Index(key);
        return index >= 0 && _amounts[index] < int.MaxValue && _options.Any(row =>
            row.Amounts[index] > _amounts[index] && Enumerable.Range(0, 6).All(i => row.Amounts[i] >= _amounts[i]));
    }

    public bool Add(string key)
    {
        if (!CanAdd(key)) return false;
        _amounts[Index(key)]++;
        return true;
    }

    public void Clear() => Array.Clear(_amounts);

    public void SelectOption(string? id)
    {
        Clear();
        var row = _options.SingleOrDefault(row => row.Id == id);
        if (row.Amounts is not null) Array.Copy(row.Amounts, _amounts, _amounts.Length);
    }
}
