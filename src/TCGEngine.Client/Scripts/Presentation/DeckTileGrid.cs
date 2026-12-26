// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The catalogue's tiles: as high as the whole list, with tiles only for the cards in sight (<see cref="CardListWindow"/>),
/// so a pool of thousands is rolled through like a short list and its bar shows where in it the player is.
/// </summary>
internal sealed partial class DeckTileGrid : Control
{
    internal const float Gap = 8;
    private readonly ScrollContainer _scroll = null!;
    private readonly Func<DeckCardTile> _create = null!;
    private readonly Action<DeckCardTile, CardDefinition> _bind = null!;
    private readonly List<DeckCardTile> _tiles = new();
    private IReadOnlyList<CardDefinition> _cards = Array.Empty<CardDefinition>();
    private CardListWindow _window;
    private Vector2 _laidOut;

    public DeckTileGrid() { }

    internal DeckTileGrid(ScrollContainer scroll, Func<DeckCardTile> create, Action<DeckCardTile, CardDefinition> bind)
    {
        (_scroll, _create, _bind) = (scroll, create, bind);
        Name = "CatalogueTiles"; SizeFlagsHorizontal = SizeFlags.ExpandFill; MouseFilter = MouseFilterEnum.Pass;
        scroll.GetVScrollBar().ValueChanged += _ => Lay(false);
        scroll.Resized += () => Lay(false);
        Resized += () => Lay(false);
    }

    /// <summary>The tiles that are kept; the ones without a card in sight are hidden.</summary>
    internal IReadOnlyList<DeckCardTile> Tiles => _tiles;

    /// <summary>Every card of the list, in sight or not.</summary>
    internal IReadOnlyList<CardDefinition> Cards => _cards;

    /// <summary>The first card of the first row in sight.</summary>
    internal int FirstInSight => _window.TopRow * _window.Columns;

    /// <summary>The list was rolled, or shows other cards.</summary>
    internal event Action? Moved;

    internal void Show(IReadOnlyList<CardDefinition> cards) { _cards = cards; Lay(true); }

    /// <summary>Brings a card's row to the top of the list.</summary>
    internal void Reach(int card) => _scroll.ScrollVertical = (int)(card / Math.Max(1, _window.Columns) * (DeckCardTile.TileHeight + Gap));

    internal void Clear()
    {
        foreach (var tile in _tiles) { RemoveChild(tile); tile.QueueFree(); }
        _tiles.Clear(); _cards = Array.Empty<CardDefinition>(); _window = default;
    }

    private void Lay(bool rebind)
    {
        if (_scroll is null || !_scroll.Visible || Size.X <= 0) return;
        var window = CardListWindow.At(_cards.Count, Size.X, _scroll.Size.Y, _scroll.ScrollVertical, DeckCardTile.TileWidth, DeckCardTile.TileHeight, Gap);
        if (!rebind && window == _window && _laidOut == Size) return;
        var before = _window; var moved = rebind || window.Pool != before.Pool;
        _window = window; _laidOut = Size;
        if (CustomMinimumSize.Y != window.Height) CustomMinimumSize = new Vector2(0, window.Height);
        while (_tiles.Count < window.Pool) { var tile = _create(); tile.Name = "CatalogueTile_" + _tiles.Count; AddChild(tile); _tiles.Add(tile); }
        while (_tiles.Count > window.Pool) { var tile = _tiles[^1]; _tiles.RemoveAt(_tiles.Count - 1); RemoveChild(tile); tile.QueueFree(); }
        var width = (Size.X - (window.Columns - 1) * Gap) / window.Columns;
        for (var slot = 0; slot < _tiles.Count; slot++)
        {
            // The one card between From and To that this tile shows.
            var card = window.From + (slot - window.From % window.Pool + window.Pool) % window.Pool;
            var tile = _tiles[slot]; tile.Visible = card < window.To;
            if (!tile.Visible) continue;
            tile.Position = new Vector2(card % window.Columns * (width + Gap), card / window.Columns * (DeckCardTile.TileHeight + Gap));
            tile.Size = new Vector2(width, DeckCardTile.TileHeight);
            if (!moved && card >= before.From && card < before.To) continue;
            // A press that began on the card this tile showed must not end on another one.
            if (!ReferenceEquals(tile.Definition, _cards[card])) tile.ForgetPress();
            _bind(tile, _cards[card]);
        }
        Moved?.Invoke();
    }
}
