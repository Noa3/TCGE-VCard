// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// Resolves explicit printing requests within one game's available definitions. <see cref="Find"/> has no fallback; a game whose
/// printings of a card are one card to its rules gives another printing through <see cref="FindOrStandIn"/>.
/// </summary>
public sealed class DeckPrintingLookup
{
    private readonly Dictionary<string, CardDefinition> _byId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<CardDefinition>> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<string, IReadOnlyCollection<string>>? _setNamesFor;

    /// <param name="definitions">The printings a request may name.</param>
    /// <param name="setNamesFor">
    /// The game's own list of what else a set is called: for the code a request carries, the set names it
    /// stands for (<see cref="IDeckSource.SetNamesFor"/>). Without it a set is matched as written.
    /// </param>
    public DeckPrintingLookup(IEnumerable<CardDefinition> definitions, Func<string, IReadOnlyCollection<string>>? setNamesFor = null)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        _setNamesFor = setNamesFor;
        foreach (var definition in definitions)
        {
            if (string.IsNullOrEmpty(definition.Id)) continue;
            _byId.TryAdd(definition.Id, definition);
            if (!_byName.TryGetValue(definition.Name, out var printings))
                _byName[definition.Name] = printings = new List<CardDefinition>();
            printings.Add(definition);
        }
    }

    /// <summary>Set matching ignores case; collector matching preserves literal zeros, letters and suffixes.</summary>
    /// <remarks>
    /// A set is matched as the definitions spell it first. Only when no printing of the card is in a set
    /// spelled that way is the request read as a code for a set's name, where the game has such a list. Either
    /// way a request that fits two printings fits none: a code two sets answer to is not a choice between them.
    /// </remarks>
    public CardDefinition? Find(string nameOrId, string? setCode, string? collectorNumber)
    {
        if (setCode is null && collectorNumber is null) return null;
        var wanted = nameOrId.Trim();
        IReadOnlyList<CardDefinition> candidates;
        if (_byId.TryGetValue(wanted, out var exact)) candidates = new[] { exact };
        else if (_byName.TryGetValue(wanted, out var named)) candidates = named;
        else return null;

        if (setCode is null || candidates.Any(candidate => candidate.SetCode.Equals(setCode, StringComparison.OrdinalIgnoreCase)))
            return Single(candidates, collectorNumber,
                candidate => setCode is null || candidate.SetCode.Equals(setCode, StringComparison.OrdinalIgnoreCase));

        var names = _setNamesFor?.Invoke(setCode);
        return names is null || names.Count == 0 ? null
            : Single(candidates, collectorNumber, candidate => names.Contains(candidate.SetCode, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The printing asked for, or the one the game plays in its place when the catalogue lists the card but not that printing.
    /// </summary>
    /// <param name="standInFor">
    /// The game's answer (<see cref="IDeckSource.StandInFor"/>) for the card's name and, where there is one, a printing of the set asked for.
    /// </param>
    /// <param name="standIn">Whether another printing than the one asked for is returned; the player is told.</param>
    public CardDefinition? FindOrStandIn(string nameOrId, string? setCode, string? collectorNumber,
        Func<string, CardDefinition?, CardDefinition?> standInFor, out bool standIn)
    {
        ArgumentNullException.ThrowIfNull(standInFor);
        standIn = false;
        if (Find(nameOrId, setCode, collectorNumber) is { } exact) return exact;
        // An id names one printing and nothing else.
        if (setCode is null && collectorNumber is null || _byId.ContainsKey(nameOrId.Trim())) return null;
        var other = standInFor(nameOrId.Trim(), setCode is null ? null : FirstOfSet(nameOrId.Trim(), setCode));
        if (other is null || !_byId.ContainsKey(other.Id)) return null;
        standIn = true;
        return other;
    }

    private CardDefinition? FirstOfSet(string name, string setCode)
    {
        if (!_byName.TryGetValue(name, out var printings)) return null;
        var names = _setNamesFor?.Invoke(setCode);
        return printings.FirstOrDefault(printing => printing.SetCode.Equals(setCode, StringComparison.OrdinalIgnoreCase))
            ?? printings.FirstOrDefault(printing => names?.Contains(printing.SetCode, StringComparer.OrdinalIgnoreCase) == true);
    }

    private static CardDefinition? Single(IReadOnlyList<CardDefinition> candidates, string? collectorNumber, Func<CardDefinition, bool> inSet)
    {
        CardDefinition? result = null;
        foreach (var candidate in candidates)
        {
            if (!inSet(candidate)) continue;
            if (collectorNumber is not null && !candidate.CollectorNumber.Equals(collectorNumber, StringComparison.Ordinal)) continue;
            if (result is not null && result.Id != candidate.Id) return null;
            result = candidate;
        }
        return result;
    }

    /// <summary>A header must not add a second physical printing of the main deck's leader.</summary>
    public bool ConflictsWithLeader(string leaderId, IEnumerable<string> selectedIds) =>
        ConflictsWithLeader(leaderId, selectedIds.Select(id => _byId.GetValueOrDefault(id)));

    /// <summary>Checks already resolved definitions without repeating name or printing selection.</summary>
    public bool ConflictsWithLeader(string leaderId, IEnumerable<CardDefinition?> selectedPrintings)
    {
        if (!_byId.TryGetValue(leaderId, out var leader)) return false;
        return selectedPrintings.Any(card => card is not null && card.Id != leaderId
            && card.Name.Equals(leader.Name, StringComparison.OrdinalIgnoreCase));
    }
}
