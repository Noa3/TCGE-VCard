// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The catalogue as compact tiles: every match of the search at once, each with its count and its limit.
/// </summary>
/// <remarks>
/// The hidden result list stays the selection, exactly as it is for the complete-card view: a tile selects in
/// that list, and the list is what "assign leader" and the earlier add path read. Tiles are kept and rebound
/// when the results change, and released when another view is chosen.
/// </remarks>
public partial class DeckBuilderScreen
{
    private const float TileMinimumWidth = 240;
    private ScrollContainer? _tileScroll;
    private GridContainer? _tileGrid;
    private bool _tilesChosen = true;
    private readonly List<DeckCardTile> _tiles = new();

    private Control BuildCatalogueTiles()
    {
        _tileScroll = FrontendStyle.Scroll("CatalogueTileScroll");
        _tileScroll.CustomMinimumSize = new Vector2(240, 120);
        _tileGrid = new GridContainer { Name = "CatalogueTiles", Columns = 1, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _tileGrid.AddThemeConstantOverride("h_separation", 8);
        _tileGrid.AddThemeConstantOverride("v_separation", 8);
        _tileScroll.AddChild(_tileGrid);
        _tileScroll.Resized += UpdateTileColumns;
        return _tileScroll;
    }

    private void UpdateTileColumns()
    {
        if (_tileGrid is null || _tileScroll is null) return;
        // Leave room for the scroll bar; a tile narrower than the minimum would cut every name.
        var columns = Math.Clamp((int)((_tileScroll.Size.X - 14 + 8) / (TileMinimumWidth + 8)), 1, 8);
        if (_tileGrid.Columns != columns) _tileGrid.Columns = columns;
    }

    /// <summary>Shows the tiles when they are the chosen view. Called with the state the earlier views settled on.</summary>
    private void RefreshCatalogueTiles(bool cardsMode)
    {
        if (_tileScroll is null || _tileGrid is null) return;
        var active = _tilesChosen && !cardsMode;
        _tileScroll.Visible = active;
        SyncViewButtons(cardsMode);
        if (!active)
        {
            foreach (var tile in _tiles) { _tileGrid.RemoveChild(tile); tile.QueueFree(); }
            _tiles.Clear();
            return;
        }
        _treffer.Visible = false;
        while (_tiles.Count < _catalogueCards.Count)
        {
            var tile = new DeckCardTile { Name = "CatalogueTile_" + _tiles.Count };
            tile.FocusEntered += () =>
            {
                if (TileIsLive(tile)) _tileScroll?.EnsureControlVisible(tile);
            };
            tile.Pressed += () => PressTile(tile);
            tile.AddRequested += pressed => { if (TileIsLive(pressed) && pressed.Definition is { } card) AddCard(card.Id); };
            tile.RemoveRequested += pressed => { if (TileIsLive(pressed) && pressed.Definition is { } card) RemoveCard(card.Id); };
            _tileGrid.AddChild(tile); _tiles.Add(tile);
        }
        for (var i = 0; i < _tiles.Count; i++)
        {
            var shown = i < _catalogueCards.Count;
            _tiles[i].Visible = shown;
            if (shown) _tiles[i].SetCard(ArtworkGameId, _catalogueCards[i], _printingsFilter is { ButtonPressed: true });
        }
        UpdateTileColumns();
        UpdateTileCounts();
        UpdateTileSelection();
        if (_searchDue != 0) SetSearchPending(true);
    }

    // Deferred deletion leaves a retired tile alive for a frame; its callbacks no longer own anything.
    private bool TileIsLive(DeckCardTile tile) => _searchDue == 0 && CanAcceptDeckFileCallback() && GodotObject.IsInstanceValid(tile)
        && !tile.IsQueuedForDeletion() && tile.GetParent() == _tileGrid && tile.IsVisibleInTree();

    /// <summary>The first press shows the card; a press on the card already shown takes a copy.</summary>
    private void PressTile(DeckCardTile tile)
    {
        if (!TileIsLive(tile) || tile.Definition is not { } card) { UpdateTileSelection(); return; }
        if (ReferenceEquals(_previewSelectionOwner, _treffer) && SelectedCardId(_treffer) == card.Id
            && _catalogueInspectedDefinition?.Id == card.Id)
            AddCard(card.Id);
        else SelectCatalogueCard(card.Id);
        UpdateTileSelection();
    }

    private void UpdateTileSelection()
    {
        if (_tiles.Count == 0) return;
        var selected = SelectedCardId(_treffer);
        foreach (var tile in _tiles)
            if (tile.Visible) tile.SetPressedNoSignal(tile.Definition?.Id == selected);
    }

    private void UpdateTileCounts()
    {
        if (_tiles.Count == 0) return;
        foreach (var tile in _tiles)
        {
            if (!tile.Visible || tile.Definition is not { } card) continue;
            var limit = LimitOf(card);
            var heldBack = IsHeldBack(card);
            tile.SetCount(_countedCopies(card), _builder.CountOf(card.Id), limit, heldBack,
                limit == 0 ? UiLocalization.Text("deck_workshop.limit.none") : "");
        }
    }
}
