// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;

namespace TCGEngine.Core;

/// <summary>
/// One ordered stack of cards for a zone. Zones enforce the ordering rules that matter:
/// a library is top-first, a battlefield is ordered for combat damage assignment.
/// </summary>
public sealed class Zone
{
    private readonly List<CardInstanceId> _order = new();

    public Zone(ZoneId id)
    {
        Id = id;
    }

    public ZoneId Id { get; }

    public ZoneKind Kind => Id.Kind;

    /// <summary>Index 0 is the top of the zone (for a library: the next card to draw).</summary>
    public IReadOnlyList<CardInstanceId> Order => _order;

    public int Count => _order.Count;

    public bool IsEmpty => _order.Count == 0;

    public int IndexOf(CardInstanceId id) => _order.IndexOf(id);

    public void InsertAtTop(CardInstanceId id) => _order.Insert(0, id);

    public void InsertAtBottom(CardInstanceId id) => _order.Add(id);

    /// <summary>Inserts directly on top of the target card (e.g. "put X on top of Y").</summary>
    public void InsertOnTopOf(CardInstanceId target, CardInstanceId id)
    {
        var idx = _order.IndexOf(target);
        if (idx < 0)
            _order.Insert(0, id);
        else
            _order.Insert(idx, id);
    }

    public bool InsertAt(CardInstanceId id, int index)
    {
        _order.Insert(Math.Clamp(index, 0, _order.Count), id);
        return true;
    }

    public bool Remove(CardInstanceId id) => _order.Remove(id);

    public CardInstanceId Top() => _order.Count > 0
        ? _order[0]
        : throw new InvalidOperationException($"Zone {Id} is empty.");

    /// <summary>Removes and returns the top card.</summary>
    public CardInstanceId RemoveTop()
    {
        var id = Top();
        _order.RemoveAt(0);
        return id;
    }

    /// <summary>Shuffles using an injected, seedable RNG. Determinism is mandatory, never System.Random.</summary>
    public void Shuffle(IRandomSource rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        for (var i = _order.Count - 1; i > 0; i--)
        {
            var j = rng.NextInt(i + 1);
            (_order[i], _order[j]) = (_order[j], _order[i]);
        }
    }

    public void Reorder(IEnumerable<CardInstanceId> newOrder)
    {
        var seen = new HashSet<CardInstanceId>();
        foreach (var id in newOrder)
        {
            if (!_order.Contains(id))
                throw new ArgumentException($"Card {id} is not in zone {Id}.", nameof(newOrder));
            if (!seen.Add(id))
                throw new ArgumentException($"Card {id} listed twice.", nameof(newOrder));
        }

        if (seen.Count != _order.Count)
            throw new ArgumentException("New order must contain every card in the zone exactly once.", nameof(newOrder));

        _order.Clear();
        _order.AddRange(newOrder);
    }

    public void Clear() => _order.Clear();
}
