// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>Lookup and ownership of every card instance in a match.</summary>
public sealed class CardRegistry
{
    private readonly Dictionary<CardInstanceId, CardInstance> _cards = new();
    private readonly Dictionary<string, CardDefinition> _definitions = new(StringComparer.Ordinal);

    public int Count => _cards.Count;

    public IReadOnlyCollection<CardInstance> All() => _cards.Values;

    public IEnumerable<CardInstance> InZone(ZoneId zone) => _cards.Values.Where(c => c.Zone == zone);

    // The permanents, in registry order, with their place among all cards. Every static ability asks for them, many times per
    // action, while a match holds hundreds of cards elsewhere; the index is built again once a card has moved.
    private sealed record PermanentIndex(int Version, CardInstance[] All, int[] Places);

    private PermanentIndex? _permanents;
    private int _version;
    private bool _shared;

    internal void PositionsChanged() => _version++;

    /// <summary>
    /// The cards on the battlefield, in registry order. Like a filter over <see cref="All"/> it looks at each card when it gets
    /// there: a card that leaves while the caller walks through them is no longer returned, one that arrives behind it is.
    /// </summary>
    internal IEnumerable<CardInstance> OnBattlefield()
    {
        // The index is read when the walk starts, not when the caller asks for it.
        var index = Permanents();
        foreach (var place in index.Places)
        {
            yield return index.All[place];
            if (_version == index.Version && !_shared) continue;
            for (var later = place + 1; later < index.All.Length; later++)
                if (index.All[later] is var card && card.Zone == ZoneId.Battlefield && ReferenceEquals(TryGet(card.Id), card))
                    yield return card;
            yield break;
        }
    }

    /// <summary>The permanents by position, without an enumerator: hot callers (hidden-card inspection runs per card per viewer) loop over these.</summary>
    public int PermanentCount => Permanents().Places.Length;

    public CardInstance PermanentAt(int position) { var index = Permanents(); return index.All[index.Places[position]]; }

    private PermanentIndex Permanents()
    {
        if (_permanents is { } known && known.Version == _version && !_shared) return known;
        var version = _version; var all = _cards.Values.ToArray(); var places = new List<int>();
        for (var place = 0; place < all.Length; place++)
            if (all[place].Zone == ZoneId.Battlefield) places.Add(place);
        return _permanents = new PermanentIndex(version, all, [.. places]);
    }

    private void Track(CardInstance card)
    {
        // A card known to two registries would tell only one of them about its moves; both then look at every card.
        if (card.Registry is { } other && !ReferenceEquals(other, this)) other._shared = _shared = true;
        card.Registry = this;
        PositionsChanged();
    }

    public CardInstance Add(CardInstance card)
    {
        if (!TryGetDefinition(card.DefinitionId, out _))
            throw new InvalidOperationException(
                $"Card {card.Id} references unknown definition '{card.DefinitionId}'. Register the definition first.");
        _cards[card.Id] = card;
        Track(card);
        return card;
    }

    public CardInstance? TryGet(CardInstanceId id) => _cards.TryGetValue(id, out var c) ? c : null;

    public CardInstance Get(CardInstanceId id) =>
        TryGet(id) ?? throw new KeyNotFoundException($"Unknown card instance {id}.");

    private readonly Dictionary<(CardInstanceId, string), CardDefinition> _substituted = new();

    public CardDefinition GetDefinition(CardInstanceId id)
    {
        var card = Get(id);
        if (card.TextReplacements.Count == 0) return GetDefinition(card.DefinitionId);
        var key = (id, string.Join(";", card.TextReplacements));
        if (_substituted.TryGetValue(key, out var cached)) return cached;
        var substituted = WithReplacements(GetDefinition(card.DefinitionId), card.TextReplacements);
        _substituted[key] = substituted;
        return substituted;
    }

    /// <summary>Substitutes every "from&gt;to" word in the rules text (both plain and
    /// sentence-initial capitalizations), keeping every other printed fact about the card.</summary>
    public static string SubstituteWords(string text, IReadOnlyList<string> replacements)
    {
        foreach (var replacement in replacements)
        {
            // Entries may carry an "@turn" expiry suffix (a word change until a later turn); the sweep removes
            // expired entries, the substitution itself ignores the suffix.
            var parts = replacement.Split('@')[0].Split('>', 2);
            if (parts.Length != 2 || parts[0].Length == 0) continue;
            text = text.Replace(parts[0], parts[1], StringComparison.Ordinal);
            var fromCap = char.ToUpperInvariant(parts[0][0]) + parts[0][1..];
            var toCap = parts[1].Length == 0 ? parts[1] : char.ToUpperInvariant(parts[1][0]) + parts[1][1..];
            text = text.Replace(fromCap, toCap, StringComparison.Ordinal);
        }
        return text;
    }

    /// <summary>A copy of this definition with the given "from&gt;to" substitutions applied to its text.</summary>
    public static CardDefinition WithReplacements(CardDefinition definition, IReadOnlyList<string> replacements) => new()
    {
        Id = definition.Id,
        Name = definition.Name,
        OracleText = SubstituteWords(definition.OracleText, replacements),
        RulesText = SubstituteWords(definition.RulesText, replacements),
        Types = definition.Types,
        Keywords = definition.Keywords.Select(keyword => SubstituteWords(keyword, replacements)).ToArray(),
        Tags = definition.Tags,
        Stats = definition.Stats,
        Costs = definition.Costs,
        Abilities = definition.Abilities,
        ManaValue = definition.ManaValue,
        ManaColors = definition.ManaColors,
        PrintedManaCost = definition.PrintedManaCost,
        SetCode = definition.SetCode,
        CollectorNumber = definition.CollectorNumber,
        Rarity = definition.Rarity,
        RulesVersion = definition.RulesVersion,
        Extra = definition.Extra,
        LocalizedNames = definition.LocalizedNames,
    };

    public CardDefinition GetDefinition(string definitionId) =>
        TryGetDefinition(definitionId, out var d)
            ? d
            : throw new KeyNotFoundException($"Unknown card definition '{definitionId}'.");

    public bool TryGetDefinition(string definitionId, out CardDefinition definition)
    {
        if (_definitions.TryGetValue(definitionId, out definition!)) return true;
        if (_derive?.Invoke(definitionId) is not { } derived || derived.Id != definitionId) return false;
        definition = RegisterDefinition(derived);
        return true;
    }

    private Func<string, CardDefinition?>? _derive;

    /// <summary>
    /// Names the source of definitions that cannot all be listed when a match begins, such as a token whose size is only known
    /// once a spell resolves. The id alone has to tell the whole definition, so that a restored match finds it again.
    /// </summary>
    public void DeriveDefinitionsWith(Func<string, CardDefinition?> derive) => _derive = derive;

    public CardDefinition RegisterDefinition(CardDefinition definition)
    {
        _definitions[definition.Id] = definition;
        return definition;
    }

    public IReadOnlyCollection<CardDefinition> Definitions => _definitions.Values;

    public void Remove(CardInstanceId id)
    {
        if (_cards.Remove(id, out var card) && ReferenceEquals(card.Registry, this)) card.Registry = null;
        PositionsChanged();
    }

    /// <summary>
    /// Empties the instance table, keeping the definitions.
    ///
    /// Snapshot restore only: the definitions are the card data, which the engine is constructed
    /// with, and dropping them would make the restored match unable to look up a single card.
    /// </summary>
    internal void ClearInstances()
    {
        foreach (var card in _cards.Values)
            if (ReferenceEquals(card.Registry, this)) card.Registry = null;
        _cards.Clear();
        PositionsChanged();
    }

    /// <summary>Adds an instance without the definition check, for a restored card.</summary>
    internal void AddRestored(CardInstance card)
    {
        _cards[card.Id] = card;
        Track(card);
    }
}
