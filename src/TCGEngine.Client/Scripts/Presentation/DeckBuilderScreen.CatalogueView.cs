// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    private const int CatalogueCardsPerPage = 12;
    private OptionButton _catalogueViewMode = null!;
    private VBoxContainer _catalogueGallery = null!;
    private ScrollContainer _catalogueCardScroll = null!;
    private GridContainer _catalogueCardGrid = null!;
    private Button _cataloguePrevious = null!, _catalogueNext = null!;
    private Label _cataloguePageLabel = null!;
    private HSlider _catalogueColumns = null!;
    private Label _catalogueColumnsLabel = null!;
    private IReadOnlyList<CardDefinition> _catalogueCards = Array.Empty<CardDefinition>();
    private int _cataloguePage;
    private string _cataloguePageSignature = "";
    private IDeckSource? _catalogueRenderedSource;
    private readonly List<CardFace> _catalogueFaces = new();

    private Control BuildCatalogueViewChoice()
    {
        _catalogueViewMode = FrontendStyle.Choice("CatalogueViewMode");
        _catalogueViewMode.AddItem(UiLocalization.Text("deck_catalogue.view.names"));
        _catalogueViewMode.AddItem(UiLocalization.Text("deck_catalogue.view.cards"));
        _catalogueViewMode.TooltipText = "deck_catalogue.view.help";
        _catalogueViewMode.ItemSelected += index =>
        {
            if (index is < 0 or > 1) return;
            if (index == 1 && _treffer.GetSelectedItems() is { Length: > 0 } selected)
                _cataloguePage = selected[0] / CatalogueCardsPerPage;
            RefreshCatalogueGallery();
        };
        return _catalogueViewMode;
    }

    private Control BuildCatalogueGallery()
    {
        _catalogueGallery = FrontendStyle.Column(8);
        _catalogueGallery.Name = "CatalogueGallery";
        _catalogueGallery.SizeFlagsVertical = SizeFlags.ExpandFill;
        _catalogueGallery.Visible = false;
        var density = FrontendStyle.Row(8); _catalogueGallery.AddChild(density);
        _catalogueColumnsLabel = FrontendStyle.Text(UiLocalization.Text("deck_catalogue.columns", 3), 13, MatchStyle.Muted);
        density.AddChild(_catalogueColumnsLabel);
        _catalogueColumns = new HSlider { Name = "CatalogueColumns", MinValue = 1, MaxValue = 6,
            Step = 1, Rounded = true, Value = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(120, 26), TooltipText = "deck_catalogue.columns_help" };
        density.AddChild(_catalogueColumns);
        _catalogueColumns.ValueChanged += value =>
        {
            _catalogueColumnsLabel.Text = UiLocalization.Text("deck_catalogue.columns", (int)value);
            UpdateCatalogueGridColumns();
        };
        _catalogueCardScroll = FrontendStyle.Scroll("CatalogueCardScroll");
        _catalogueCardScroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        _catalogueCardScroll.CustomMinimumSize = new Vector2(240, 100);
        _catalogueGallery.AddChild(_catalogueCardScroll);
        _catalogueCardGrid = new GridContainer { Name = "CatalogueCardGrid", Columns = 1,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _catalogueCardGrid.AddThemeConstantOverride("h_separation", 12);
        _catalogueCardGrid.AddThemeConstantOverride("v_separation", 12);
        _catalogueCardScroll.AddChild(_catalogueCardGrid);
        _catalogueCardScroll.Resized += UpdateCatalogueGridColumns;
        var navigation = FrontendStyle.Row(8); _catalogueGallery.AddChild(navigation);
        _cataloguePrevious = MatchStyle.Button("deck_catalogue.page.previous");
        _cataloguePrevious.Name = "CataloguePreviousPage";
        _catalogueNext = MatchStyle.Button("deck_catalogue.page.next");
        _catalogueNext.Name = "CatalogueNextPage";
        _cataloguePageLabel = FrontendStyle.Text("", 13, MatchStyle.Muted);
        _cataloguePageLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cataloguePageLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _cataloguePageLabel.Name = "CataloguePage";
        navigation.AddChild(_cataloguePrevious); navigation.AddChild(_cataloguePageLabel); navigation.AddChild(_catalogueNext);
        _cataloguePrevious.Pressed += () => { if (_cataloguePage > 0) { _cataloguePage--; RefreshCatalogueGallery(); } };
        _catalogueNext.Pressed += () =>
        {
            if ((_cataloguePage + 1) * CatalogueCardsPerPage < _catalogueCards.Count)
            { _cataloguePage++; RefreshCatalogueGallery(); }
        };
        return _catalogueGallery;
    }

    private void UpdateCatalogueGridColumns()
    {
        var columns = (int)_catalogueColumns.Value;
        var availableWidth = Mathf.Max(1, _catalogueCardScroll.Size.X - 20 - (columns - 1) * 12);
        var widthScale = availableWidth / columns / CardFace.FaceSize.X;
        var heightScale = Mathf.Max(.01f, (_catalogueCardScroll.Size.Y - 36) / CardFace.FaceSize.Y);
        var scale = Mathf.Min(1, Mathf.Min(widthScale, heightScale));
        var width = CardFace.FaceSize.X * scale;
        _catalogueCardGrid.Columns = columns;
        foreach (var face in _catalogueFaces)
        {
            face.Scale = Vector2.One * scale;
            var tile = (Button)face.GetParent();
            tile.CustomMinimumSize = new Vector2(width, CardFace.FaceSize.Y * scale + 36);
            var credit = tile.GetChildren().OfType<Label>().Single();
            credit.Position = new Vector2(0, CardFace.FaceSize.Y * scale + 4);
            credit.Size = new Vector2(width, 30);
        }
    }

    private void ClearCatalogueFaces()
    {
        foreach (var child in _catalogueCardGrid.GetChildren())
        {
            _catalogueCardGrid.RemoveChild(child);
            child.QueueFree();
        }
        _catalogueFaces.Clear();
        _cataloguePageSignature = "";
        _catalogueRenderedSource = null;
    }

    private void RefreshCatalogueGallery()
    {
        if (_catalogueGallery is null) return;
        var cardsMode = _catalogueViewMode.Selected == 1;
        ApplyCatalogueFilterViewDefault(cardsMode);
        _treffer.Visible = !cardsMode;
        _catalogueGallery.Visible = cardsMode;
        RefreshCatalogueTiles(cardsMode);
        if (!cardsMode) { ClearCatalogueFaces(); return; }
        var pages = Math.Max(1, (_catalogueCards.Count + CatalogueCardsPerPage - 1) / CatalogueCardsPerPage);
        _cataloguePage = Math.Clamp(_cataloguePage, 0, pages - 1);
        var pageFocus = GetViewport().GuiGetFocusOwner();
        _cataloguePrevious.Disabled = _cataloguePage == 0;
        _catalogueNext.Disabled = _cataloguePage + 1 >= pages;
        // Native disabled buttons can retain focus. Keep keyboard paging usable at either boundary,
        // but never take focus from search, density, card inspection or another live control.
        if (CanAcceptDeckFileCallback() && _catalogueGallery.IsVisibleInTree()
            && (pageFocus == _cataloguePrevious && _cataloguePrevious.Disabled || pageFocus == _catalogueNext && _catalogueNext.Disabled))
        {
            if (!_cataloguePrevious.Disabled) _cataloguePrevious.GrabFocus();
            else if (!_catalogueNext.Disabled) _catalogueNext.GrabFocus();
            else _catalogueViewMode.GrabFocus();
        }
        _cataloguePageLabel.Text = UiLocalization.Text("deck_catalogue.page.summary", _cataloguePage + 1, pages);
        var entries = _catalogueCards.Skip(_cataloguePage * CatalogueCardsPerPage).Take(CatalogueCardsPerPage).ToArray();
        var signature = ArtworkGameId + "|" + string.Join("|", entries.Select(card => card.Id));
        if (_cataloguePageSignature != signature || !ReferenceEquals(_catalogueRenderedSource, _source))
        {
            ClearCatalogueFaces();
            _cataloguePageSignature = signature; _catalogueRenderedSource = _source;
            foreach (var definition in entries)
            {
                var tile = MatchStyle.Button("");
                tile.Name = "CatalogueCard_" + _catalogueFaces.Count;
                tile.SetMeta("card_id", definition.Id);
                tile.ToggleMode = true;
                tile.CustomMinimumSize = new Vector2(240, 372);
                tile.TooltipText = definition.Name;
                _catalogueCardGrid.AddChild(tile);
                var face = new CardFace(); tile.AddChild(face);
                face.SetImageSource(ArtworkGameId, new CardImageKey(definition.Name, definition.SetCode, definition.CollectorNumber));
                face.SetCard(CatalogueCardView(definition));
                var credit = FrontendStyle.Text("", 10, MatchStyle.Muted, true);
                credit.Position = new Vector2(0, 340); credit.Size = new Vector2(240, 30);
                credit.MouseFilter = MouseFilterEnum.Ignore; credit.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
                credit.MaxLinesVisible = 2; tile.AddChild(credit);
                void RefreshCredit()
                {
                    if (!GodotObject.IsInstanceValid(credit)) return;
                    credit.Text = face.ArtworkCredit; credit.TooltipText = credit.Text;
                    credit.Visible = credit.Text.Length > 0;
                }
                face.SurfaceChanged += RefreshCredit; RefreshCredit();
                _catalogueFaces.Add(face);
                tile.Pressed += () =>
                {
                    // Deferred deletion leaves retired tiles alive briefly; their callbacks no longer own selection.
                    if (!GodotObject.IsInstanceValid(tile) || tile.IsQueuedForDeletion() || tile.Disabled
                        || !tile.IsVisibleInTree() || tile.GetParent() != _catalogueCardGrid) return;
                    SelectCatalogueCard(definition.Id);
                };
                if (Modern) CardCarry.Attach(tile, () => CanCarryFromCatalogue && tile.GetParent() == _catalogueCardGrid
                    ? new CarriedCard(definition.Id, "", CarriedCard.Catalogue) : null, () => CarriedPicture(definition));
            }
            _catalogueCardScroll.ScrollVertical = 0;
        }
        UpdateCatalogueGridColumns();
        UpdateCatalogueCardSelection();
    }

    private void SelectCatalogueCard(string id)
    {
        if (!CanAcceptDeckFileCallback()) return;
        for (var index = 0; index < _treffer.ItemCount; index++)
            if (_treffer.GetItemMetadata(index).AsString() == id)
            {
                _treffer.Select(index); _previewSelectionOwner = _treffer;
                InspectCatalogue(id); UpdateCatalogueCardSelection(); return;
            }
    }

    private void UpdateCatalogueCardSelection()
    {
        var selected = SelectedCardId(_treffer);
        foreach (var face in _catalogueFaces)
        {
            var tile = (Button)face.GetParent();
            var active = tile.GetMeta("card_id").AsString() == selected;
            tile.SetPressedNoSignal(active);
            if (face.Selected != active) { face.Selected = active; face.QueueRedraw(); }
        }
        UpdateTileSelection();
    }

    // A game whose cards fight with a level shows it where a match view carries it: in power and toughness.
    private static CardView CatalogueCardView(CardDefinition definition) => new(new CardInstanceId(0),
        definition.Name, definition.OracleText, definition.Types, definition.Keywords, Array.Empty<(string, int)>(),
        DeckSections.VCardPowerLevel(definition) ?? definition.Stats.Power,
        DeckSections.VCardPowerLevel(definition) ?? definition.Stats.Toughness,
        0, false, null, Array.Empty<CardInstanceId>())
        { ManaColors = definition.ManaColors, PrintedManaCost = CardManaCost.FromDefinition(definition) };
}
