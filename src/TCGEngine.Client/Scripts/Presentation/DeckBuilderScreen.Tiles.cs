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
    private ScrollContainer? _tileScroll;
    private DeckTileGrid? _tileGrid;
    private LetterRail? _letterRail;
    private DeckRowArt? _tileArt;
    private bool _tilesChosen = true;
    private IReadOnlyList<DeckCardTile> _tiles => _tileGrid?.Tiles ?? Array.Empty<DeckCardTile>();

    private Control BuildCatalogueTiles()
    {
        _tileScroll = FrontendStyle.Scroll("CatalogueTileScroll");
        _tileScroll.CustomMinimumSize = new Vector2(240, 120);
        _tileGrid = new DeckTileGrid(_tileScroll, NewTile, DressTile);
        _tileScroll.AddChild(_tileGrid);
        _tileArt = new DeckRowArt { Name = "CatalogueTileArt", StripSize = DeckCardTile.ArtSize, NewestFirst = true };
        _tileScroll.AddChild(_tileArt, false, InternalMode.Back);
        _tileArt.Arrived += () => { foreach (var tile in _tiles) if (tile.Visible) DressTileArt(tile); };
        _tileGrid.Moved += () => { SyncLetterRail(); MoreCatalogueCardsWhenNear(); };
        return _tileScroll;
    }

    private DeckCardTile NewTile()
    {
        var tile = new DeckCardTile();
        tile.Pressed += () => PressTile(tile);
        tile.AddRequested += pressed => { if (TileIsLive(pressed) && pressed.Definition is { } card) AddCard(card.Id); };
        tile.RemoveRequested += pressed => { if (TileIsLive(pressed) && pressed.Definition is { } card) RemoveCard(card.Id); };
        tile.RollRequested += RollCatalogue;
        CardCarry.Attach(tile, () => TileIsLive(tile) && tile.Definition is { } card && CanCarryFromCatalogue
            ? new CarriedCard(card.Id, "", CarriedCard.Catalogue) : null, () => tile.Definition is { } card ? CarriedPicture(card) : null);
        return tile;
    }

    private void DressTile(DeckCardTile tile, CardDefinition card)
    {
        tile.SetCard(ArtworkGameId, card, _printingsFilter is { ButtonPressed: true });
        DressTileArt(tile); UpdateTileCount(tile);
        tile.SetPressedNoSignal(card.Id == SelectedCardId(_treffer));
        if (_searchDue != 0) SetTilePending(tile, true);
    }

    private void DressTileArt(DeckCardTile tile)
    { if (tile.Definition is { } card) tile.Art = _tileArt?.Of(ArtworkGameId, card); }

    /// <summary>Shows the tiles when they are the chosen view. Called with the state the earlier views settled on.</summary>
    private void RefreshCatalogueTiles(bool cardsMode)
    {
        if (_tileScroll is null || _tileGrid is null) return;
        var active = _tilesChosen && !cardsMode;
        _tileScroll.Visible = active;
        SyncViewButtons(cardsMode);
        if (!active) { _tileGrid.Clear(); SyncLetterRail(); return; }
        _treffer.Visible = false;
        _tileGrid.Show(_catalogueCards);
        SyncLetterRail();
        if (_searchDue != 0) SetSearchPending(true);
    }

    // ---------------------------------------------------------------- moving through the list

    private const int CatalogueStep = 100;
    private int _catalogueTake = CatalogueStep;
    private bool _catalogueGrowing;
    private IReadOnlyList<CardDefinition>? _letteredCards;

    /// <summary>
    /// How many matches are listed. A pool of one publisher's sets is listed whole; one of tens of thousands grows as the
    /// player rolls toward the end, because the search stops as soon as its page is full.
    /// </summary>
    private int CatalogueTake => !Modern ? CatalogueStep : _source.All.Count <= 2500 ? Math.Max(CatalogueStep, _source.All.Count) : _catalogueTake;

    private void MoreCatalogueCardsWhenNear()
    {
        if (_catalogueGrowing || _tileGrid is null || _searchDue != 0 || _catalogueMatchCount <= _catalogueCards.Count
            || _tileGrid.FirstInSight + CatalogueStep / 2 < _catalogueCards.Count) return;
        _catalogueGrowing = true;
        Callable.From(() =>
        {
            if (CanAcceptDeckFileCallback() && _catalogueMatchCount > _catalogueCards.Count) { _catalogueTake += CatalogueStep * 2; SucheZeichnen(); }
            _catalogueGrowing = false;
        }).CallDeferred();
    }

    /// <summary>A page or an end of the list, asked for by key on a tile.</summary>
    private void RollCatalogue(Key key)
    {
        if (_tileScroll is null || _tileGrid is null) return;
        var bar = _tileScroll.GetVScrollBar(); var page = bar.Page * .9;
        bar.Value = key switch { Key.Home => 0, Key.End => bar.MaxValue, Key.Pageup => bar.Value - page, _ => bar.Value + page };
        // The keyboard goes along: its tile is the first one in sight now.
        _tiles.Where(tile => tile.Visible && tile.Position.Y >= bar.Value - 1).MinBy(tile => (tile.Position.Y, tile.Position.X))?.GrabFocus();
    }

    /// <summary>The alphabet beside whichever view shows the matches; hidden while only a part of them is listed.</summary>
    private void SyncLetterRail()
    {
        if (_letterRail is null) return;
        if (!ReferenceEquals(_letteredCards, _catalogueCards))
        {
            _letteredCards = _catalogueCards;
            _letterRail.Show(_catalogueCards.Count < 30 || _catalogueMatchCount > _catalogueCards.Count
                ? Array.Empty<(string, int)>() : CardListLetters.Of(_catalogueCards.Select(card => card.Name)));
        }
        _letterRail.Follow(FirstCardInSight);
    }

    private int FirstCardInSight => _tileScroll is { Visible: true } ? _tileGrid!.FirstInSight
        : _catalogueGallery.Visible ? _cataloguePage * CatalogueCardsPerPage
        : _treffer.ItemCount == 0 ? 0 : Math.Max(0, _treffer.GetItemAtPosition(new Vector2(8, 8)));

    /// <summary>Another view goes on where the last one stood. It has its size only after it was laid out.</summary>
    private void ReachWhenLaidOut(int card)
    {
        var tree = GetTree(); var frames = 2;
        void Next()
        {
            if (--frames > 0) return;
            tree.ProcessFrame -= Next;
            if (GodotObject.IsInstanceValid(this) && IsInsideTree()) ReachLetter(card);
        }
        tree.ProcessFrame += Next;
    }

    private void ReachLetter(int card)
    {
        if (!CanAcceptDeckFileCallback()) return;
        if (_searchDue != 0) SucheZeichnen();
        if (card >= _catalogueCards.Count) return;
        if (_tileScroll is { Visible: true }) _tileGrid!.Reach(card);
        else if (_catalogueGallery.Visible) { _cataloguePage = card / CatalogueCardsPerPage; RefreshCatalogueGallery(); }
        else if (card < _treffer.ItemCount) { _treffer.ForceUpdateListSize(); _treffer.GetVScrollBar().Value = _treffer.GetItemRect(card).Position.Y; }
        SyncLetterRail();
    }

    // Deferred deletion leaves a retired tile alive for a frame; its callbacks no longer own anything.
    private bool TileIsLive(DeckCardTile tile) => _searchDue == 0 && CanAcceptDeckFileCallback() && GodotObject.IsInstanceValid(tile)
        && !tile.IsQueuedForDeletion() && tile.GetParent() == _tileGrid && tile.IsVisibleInTree();

    /// <summary>The first press shows the card; a press on the card already shown takes a copy.</summary>
    private void PressTile(DeckCardTile tile)
    {
        // Under a finger a press on a step reaches the tile as well; the step has done what was asked.
        if (tile.PressedOnStep || !TileIsLive(tile) || tile.Definition is not { } card) { UpdateTileSelection(); return; }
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

    private void UpdateTileCounts() { foreach (var tile in _tiles) if (tile.Visible) UpdateTileCount(tile); }

    private void UpdateTileCount(DeckCardTile tile)
    {
        if (tile.Definition is not { } card) return;
        var limit = LimitOf(card);
        var heldBack = IsHeldBack(card);
        tile.SetCount(_countedCopies(card), _builder.CountOf(card.Id), limit, heldBack,
            limit == 0 ? UiLocalization.Text("deck_workshop.limit.none") : "");
    }

    // ---------------------------------------------------------------- carrying a card

    private bool CanCarryFromCatalogue => _searchDue == 0 && CanAcceptDeckFileCallback() && CanEditDeck();

    /// <summary>The list of names hands out the card of the line that was pressed.</summary>
    private void CarryNames()
    {
        CardDefinition? At(Vector2 at) => _treffer.GetItemAtPosition(at, true) is >= 0 and var line && line < _catalogueCards.Count ? _catalogueCards[line] : null;
        CardCarry.Attach(_treffer, at => CanCarryFromCatalogue && At(at) is { } card ? new CarriedCard(card.Id, "", CarriedCard.Catalogue) : null,
            at => At(at) is { } card ? CarriedPicture(card) : null);
    }

    /// <summary>The card under the pointer while it is carried: its own face, small, above the finger that holds it.</summary>
    private Control CarriedPicture(CardDefinition card)
    {
        const float scale = .55f;
        var carried = new Control { Name = "CarriedCard", ZIndex = 300, MouseFilter = MouseFilterEnum.Ignore, Theme = UiLook.ControlTheme };
        var face = new CardFace { Scale = Vector2.One * scale, Modulate = Colors.White with { A = .94f } };
        carried.AddChild(face);
        face.Position = new Vector2(-.5f, DeviceUi.IsMobile ? -.95f : -.6f) * CardFace.FaceSize * scale;
        face.SetImageSource(ArtworkGameId, new CardImageKey(card.Name, card.SetCode, card.CollectorNumber));
        face.SetCard(CatalogueCardView(card));
        return carried;
    }

    /// <summary>The deck's column takes a card of the catalogue; what the rules say to it is said as for the plus.</summary>
    private CardDropZone DeckDropZone() => new("DeckDropZone", "deck_workshop.drop_add", MatchStyle.Mint,
        card => card.From == CarriedCard.Catalogue && CanEditDeck(), card => AddCard(card.CardId));

    /// <summary>The catalogue takes a copy of the deck back.</summary>
    private CardDropZone CatalogueDropZone() => new("CatalogueDropZone", "deck_workshop.drop_remove", MatchStyle.Danger,
        card => card.From != CarriedCard.Catalogue && CanEditDeck(), card =>
        {
            if (card.From == CarriedCard.Side) RemoveSideCard(card.CardId);
            else RemoveCard(card.CardId, card.Finish);
        });
}
