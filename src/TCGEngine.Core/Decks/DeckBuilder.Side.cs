// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// The cards a deck keeps beside it (<see cref="DeckBuildRules.MaxSideSize"/>) and the cards the game sets aside at setup
/// (<see cref="DeckBuildRules.DealtAside"/>): the first are kept apart and written in their own section, the second stay
/// in the deck and are only counted apart.
/// </summary>
public sealed partial class DeckBuilder
{
    private readonly Dictionary<string, int> _side = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the format keeps cards beside the deck.</summary>
    public bool OffersSide => Rules.MaxSideSize is > 0;

    /// <summary>The card ids kept beside the deck.</summary>
    public IReadOnlyList<string> SideCards => _side.Keys.ToList();

    /// <summary>Copies of a card kept beside the deck.</summary>
    public int SideCountOf(string cardId) => _side.GetValueOrDefault(cardId);

    /// <summary>Cards kept beside the deck.</summary>
    public int SideSize => _side.Values.Sum();

    /// <summary>Copies in the deck that the game sets aside at setup.</summary>
    public int DealtAsideSize
    {
        get
        {
            if (Rules.DealtAside is not { } aside) return 0;
            var names = CardNames();
            return _cards.Where(card => names.TryGetValue(card.Key, out var definition) && aside(definition)).Sum(card => card.Value);
        }
    }

    /// <summary>Copies the game draws from: the deck without what it sets aside.</summary>
    public int DrawnSize => Size - DealtAsideSize;

    /// <summary>Copies of a card in the deck and beside it together, which the copy limit counts.</summary>
    public int AllCopiesOf(string cardId) => CountOf(cardId) + SideCountOf(cardId);

    /// <summary>Keeps copies of a card beside the deck; returns why not, or null.</summary>
    public string? AddSide(string cardName, int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (Rules.MaxSideSize is not { } most || most <= 0) return "This format keeps no Side Deck.";
        var card = _source.Find(cardName);
        if (card is null) return $"Card '{cardName}' was not found.";
        if (SideSize + count > most) return $"The Side Deck holds at most {most} cards.";
        if (Rules.MaxCopiesPerCard is { } cap && AllCopiesOf(card.Id) + count > cap)
            return $"At most {cap} copies of '{card.Name}' across the deck and the Side Deck.";
        _side[card.Id] = SideCountOf(card.Id) + count;
        return null;
    }

    /// <summary>Takes copies of a card from beside the deck.</summary>
    public void RemoveSide(string cardId, int count = 1)
    {
        var card = _source.Find(cardId);
        var id = card is not null && _side.ContainsKey(card.Id) ? card.Id : cardId;
        if (!_side.TryGetValue(id, out var held)) return;
        if (held <= count) _side.Remove(id); else _side[id] = held - count;
    }

    private void LoadSide(DeckList.Entry entry)
    {
        var card = _source.Find(entry.Name);
        if (card is null) { Unresolved.Add(entry.Name); return; }
        _side[card.Id] = SideCountOf(card.Id) + entry.Count;
    }

    /// <summary>The section of cards kept beside the deck, or nothing when it is empty.</summary>
    private string SideLines()
    {
        if (_side.Count == 0) return string.Empty;
        var names = CardNames();
        var lines = _side.Select(card => (Name: names.GetValueOrDefault(card.Key)?.Name ?? card.Key, Count: card.Value))
            .OrderByDescending(card => card.Count).ThenBy(card => card.Name, StringComparer.Ordinal);
        return DeckList.SideHeader + Environment.NewLine
            + string.Concat(lines.Select(card => $"{card.Count} {card.Name}{Environment.NewLine}"));
    }

    /// <summary>What the format says about the cards set aside and the cards kept beside the deck.</summary>
    private void AddPileIssues(List<DeckValidationIssue> problems)
    {
        if (Rules.MaxExtraSize is { } extra && DealtAsideSize > extra)
            problems.Add(new(DeckValidationCode.DealtAsideSize, $"{_source.DisplayName} sets aside at most {extra} cards, and the deck has {DealtAsideSize}.",
                FormatName: _source.DisplayName, Limit: extra, Count: DealtAsideSize));
        if (Rules.MaxSideSize is { } side && SideSize > side)
            problems.Add(new(DeckValidationCode.SideSize, $"{_source.DisplayName} keeps at most {side} cards beside the deck, and the deck has {SideSize}.",
                FormatName: _source.DisplayName, Limit: side, Count: SideSize));
        if (Rules.MaxCopiesPerCard is { } cap)
            foreach (var id in _side.Keys)
                if (AllCopiesOf(id) > cap && CountOf(id) <= cap)
                {
                    var name = CardNames().GetValueOrDefault(id)?.Name ?? id;
                    problems.Add(new(DeckValidationCode.CopyLimit, $"{_source.DisplayName} allows at most {cap} copies of '{name}', and the deck has {AllCopiesOf(id)}.",
                        FormatName: _source.DisplayName, CardName: name, Limit: cap, Count: AllCopiesOf(id)));
                }
    }
}
