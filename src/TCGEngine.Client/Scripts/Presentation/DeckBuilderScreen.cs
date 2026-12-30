// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The deck editor: build a deck, save it to a text file, load one back.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this screen exists at all.</b> The engine's <see cref="DeckBuilder"/> already reads and
/// writes deck files - <c>FromDeckFile</c> and <c>ToDeckFile</c> - and it has tests for both. What
/// did not exist was a screen that calls them, so a player could not build a deck and keep it.
/// Everything here is presentation over logic that was already there; no rule was added.
/// </para>
///
/// <para>
/// <b>Save and load are on the player's disk, not the server's.</b> The server is a remote process
/// and may not be able to reach the player's files. The dialog that imports a deck reads locally
/// for the same reason. Saving writes a <c>.txt</c> deck list that <c>DeckListLoader</c> on the
/// server can parse - the same parser that loads it back here, so the round trip is not two
/// formats that happen to look alike.
/// </para>
///
/// <para>
/// <b>Legality is shown while building, not only at the end.</b> <see cref="DeckBuilder.Validate"/>
/// returns every reason the deck is not legal, so the screen lists them rather than counting them:
/// "12 Karten" is not actionable, "weniger als 60 Karten" and "mehr als 4 Kopien von Forest" are.
/// </para>
///
/// <para>
/// <b>The screen never refuses to save.</b> An illegal deck is a legitimate thing to want to keep -
/// work in progress, or a deck to test. The file is written and the reasons are shown; only sending
/// it to a table is something the rules decide.
/// </para>
/// </remarks>
public partial class DeckBuilderScreen : PanelContainer, ICardArtworkContext
{
    /// <summary>The game a draft without a chosen game is built for.</summary>
    private const string DefaultGame = "vcard";

    /// <summary>Raised when the player asks to use this deck at a table.</summary>
    public delegate void DeckVerwendetEventHandler(string name, string text);

    /// <summary>Raised when the player closes the screen.</summary>
    public event Action? Geschlossen;

    /// <summary>Raised when a deck was written to disk, with the file path.</summary>
    public event Action<string>? Gespeichert;

    /// <summary>Raised with the deck text after the player asks to play this deck.</summary>
    public event DeckVerwendetEventHandler? DeckVerwendet;

    public string? ArtworkGameId { get; set; }
    private IDeckSource _source;
    private DeckBuilder _builder;
    private ConfirmationDialog? _loadConfirmation;
    private CancellationTokenSource? _deckFileLoad;

    // A network or removable drive can stall the open/stat call; the read never blocks the scene thread.
    private static readonly TimeSpan DeckFileReadTimeout = TimeSpan.FromSeconds(10);

    private LineEdit _name = null!;
    private LineEdit _suche = null!;
    private ItemList _treffer = null!;
    private ItemList _deck = null!;
    private Button _addDeckCard = null!, _removeDeckCard = null!;
    private Label _status = null!;
    private bool _useValidationError;
    private Label _legale = null!;
    private CardFace _cataloguePreview = null!;
    private Label _catalogueDetails = null!;
    private Label _catalogueFinish = null!;
    private ItemList? _previewSelectionOwner;

    /// <summary>
    /// Creates the screen over a fresh, empty deck for whichever game is being played.
    /// </summary>
    /// <remarks>
    /// <b>The game is a parameter now, not an assumption.</b> This screen used to name
    /// one game's card pool and format types, so that game was the only one a player could build a deck
    /// for - and the deck rules were read off one game's format object. It asks an
    /// <see cref="IDeckSource"/> for its cards and its rules instead, so the caller decides which
    /// TCG is being edited and this file has no opinion.
    /// </remarks>
    public DeckBuilderScreen(IDeckSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
        _builder = FreshDeck(source);
        _savedDeckText = _builder.ToDeckFile();
    }

    /// <summary>
    /// Adds the selected search result, the way the add button does.
    /// </summary>
    /// <remarks>
    /// <b>Public for one reason.</b> A headless check cannot press a button: emitting Godot's
    /// native <c>pressed</c> signal runs past the C# handler - measured, not assumed. Calling the
    /// method behind the button lets the check separate two questions that a click would blur:
    /// whether the logic is right, and whether the button is wired to it. The wiring itself is
    /// checked in the source text, and that gap is stated rather than papered over.
    /// </remarks>
    public void VorschauHinzu() => Hinzu();

    /// <summary>Adds whatever is selected in the search results, the way the add button does.</summary>
    /// <remarks>See <see cref="VorschauHinzu"/> for why this exists.</remarks>
    public void VorschauHinzuAuswahl() => Hinzu();

    /// <summary>The deck being edited, so a caller can inspect it without rebuilding it.</summary>
    public DeckBuilder Builder => _builder;

    /// <inheritdoc/>
    public override void _Ready()
    {
        Name = nameof(DeckBuilderScreen);
        FrontendStyle.Skin(this, 18, inset: true);
        if (Modern) BuildModernLayout(); else BuildClassicLayout();

        NeuZeichnen();
        if (!Modern) return;
        RestoreListForContext();
        OfferLibraryAtStart();
    }

    /// <summary>Three equal columns over one row of actions: the arrangement the check scenes drive.</summary>
    private void BuildClassicLayout()
    {
        var content = FrontendStyle.Column(12); AddChild(content);
        content.AddChild(BuildWorkshopHeader());
        var rand = FrontendStyle.Row(12); rand.SizeFlagsVertical = SizeFlags.ExpandFill;
        content.AddChild(rand);
        foreach (var (column, expands) in new[] { (BauKarteLinks(), true), (BauRechteSpalte(), true), (BuildCataloguePreview(), false) })
        {
            var section = FrontendStyle.Surface(10);
            if (expands) section.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            section.AddChild(column); rand.AddChild(section);
        }
        var actionBar = FrontendStyle.Surface(8); actionBar.AddChild(BauFussleiste());
        content.AddChild(actionBar);
        content.AddChild(BuildRoomUploadFeedback());
    }

    // ---------------------------------------------------------------- Aufbau

    private Control BauKarteLinks()
    {
        var spalte = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1,
        };

        var searchTitle = FrontendStyle.Heading("deck_filters.title", 20);
        searchTitle.Name = "CatalogueSearchTitle";
        spalte.AddChild(searchTitle);

        _suche = new LineEdit { Name = "CatalogueSearch", PlaceholderText = "deck_filters.search_placeholder", CustomMinimumSize = new Vector2(0, 34) };
        FrontendStyle.StyleField(_suche);
        _suche.ClearButtonEnabled = true;
        _suche.TextChanged += text =>
        {
            if (_resettingFilters) return;
            if (!Modern || !_tilesChosen || _catalogueViewMode.Selected == 1 || text.Length == 0 || !_suche.HasFocus())
            {
                SucheZeichnen(); return;
            }
            // Retain the last page while typing, without allocating a timer per key.
            if (_searchDue == 0) SetSearchPending(true);
            _searchDue = Time.GetTicksMsec() + 140;
        };
        _suche.TextSubmitted += _ => { if (_searchDue != 0) SucheZeichnen(); };
        spalte.AddChild(_suche);
        spalte.AddChild(BuildCatalogueFilters());
        spalte.AddChild(BuildCatalogueViewChoice());

        _treffer = new ItemList { Name = "CatalogueResults", SizeFlagsVertical = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 100) };
        FrontendStyle.StyleList(_treffer);
        _treffer.AddThemeFontSizeOverride("font_size", 18);
        _treffer.ItemSelected += _ => { _previewSelectionOwner = _treffer; InspectCatalogue(SelectedCardId(_treffer)); UpdateCatalogueCardSelection(); };
        spalte.AddChild(_treffer);
        spalte.AddChild(BuildCatalogueGallery());

        var knoepfe = FrontendStyle.Row(8);

        var dazu = FrontendStyle.Action("deck_filters.add", primary: true);
        _addDeckCard = dazu;
        dazu.Name = "AddDeckCard";
        dazu.Pressed += () => Hinzu();
        knoepfe.AddChild(dazu);

        var weg = FrontendStyle.Action("deck_filters.remove");
        _removeDeckCard = weg;
        weg.Name = "RemoveDeckCard";
        weg.Pressed += () => Weg();
        knoepfe.AddChild(weg);

        spalte.AddChild(knoepfe);

        return spalte;
    }

    private Control BauRechteSpalte()
    {
        var spalte = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1,
        };

        spalte.AddChild(FrontendStyle.Heading("deck_workshop.deck_heading", 20));

        _name = new LineEdit
        {
            Text = _builder.Name,
            PlaceholderText = "Deckname",
            CustomMinimumSize = new Vector2(0, 34),
        };
        FrontendStyle.StyleField(_name);
        _name.TextChanged += wert => _builder.Name = wert;
        spalte.AddChild(_name);
        spalte.AddChild(BuildFormatArea());
        spalte.AddChild(BuildVCardCompleteBlock());

        _deck = new ItemList
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SelectMode = ItemList.SelectModeEnum.Single,
        };
        FrontendStyle.StyleList(_deck);
        _deck.AddThemeFontSizeOverride("font_size", 18);
        _deck.ItemSelected += _ => { _previewSelectionOwner = _deck; InspectCatalogue(SelectedCardId(_deck)); };
        spalte.AddChild(_deck);
        _statistics = FrontendStyle.Text("", 14, MatchStyle.Muted, true);
        _statistics.Name = "DeckStatistics";
        spalte.AddChild(_statistics);
        spalte.AddChild(BuildManaCurve());

        var feedback = FrontendStyle.Scroll("DeckFeedbackScroll");
        feedback.SizeFlagsVertical = SizeFlags.Fill;
        feedback.CustomMinimumSize = new Vector2(0, 80);
        feedback.GetVScrollBar().FocusMode = FocusModeEnum.All;
        var details = FrontendStyle.Column(8);
        details.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        feedback.AddChild(details);
        spalte.AddChild(feedback);

        _legale = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _legale.AddThemeFontSizeOverride("font_size", 16);
        details.AddChild(_legale);

        _status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        details.AddChild(_status);
        // Preserve every reason while bounding feedback, not the editable deck or its actions.
        // Short success messages should not reserve the full error-report height.
        details.MinimumSizeChanged += () =>
        {
            if (!GodotObject.IsInstanceValid(feedback) || feedback.IsQueuedForDeletion()) return;
            var height = Math.Clamp(details.GetCombinedMinimumSize().Y, 24, 112);
            if (feedback.CustomMinimumSize.Y != height) feedback.CustomMinimumSize = new Vector2(0, height);
        };

        return spalte;
    }

    /// <summary>With no card picked the preview shows the back of the game that is being built for.</summary>
    private void DressPreviewBack() =>
        _cataloguePreview.SetBackPresentation(ArtworkGameId switch
        {
            "vcard" => MatchPresentationProfile.VCard,
            _ => MatchPresentationProfile.Default,
        });

    private Control BuildCataloguePreview()
    {
        var column = FrontendStyle.Column(12);
        column.CustomMinimumSize = new Vector2(260, 0);
        var title = FrontendStyle.Heading("deck_catalogue.preview_title", 20); title.Name = "CataloguePreviewTitle"; column.AddChild(title);
        var holder = new Control { CustomMinimumSize = CardFace.FaceSize, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        _cataloguePreview = new CardFace { Detailed = true }; _cataloguePreview.SetCard(null); holder.AddChild(_cataloguePreview);
        DressPreviewBack();
        column.AddChild(holder);
        _catalogueFinish = FrontendStyle.Text("", 14, MatchStyle.Gold, true);
        column.AddChild(_catalogueFinish);
        _cataloguePreview.SurfaceChanged += () =>
        {
            if (GodotObject.IsInstanceValid(_catalogueFinish))
                _catalogueFinish.Text = string.Join("\n", new[] { _cataloguePreview.FoilLabel, _cataloguePreview.ArtworkCredit }.Where(s => s.Length > 0));
        };
        var scroll = FrontendStyle.Scroll("CatalogueRules"); column.AddChild(scroll);
        _catalogueDetails = FrontendStyle.Text(UiLocalization.Text("deck_catalogue.preview_help"), 16, MatchStyle.Muted, true);
        _catalogueDetails.SizeFlagsHorizontal = SizeFlags.ExpandFill; scroll.AddChild(_catalogueDetails);
        _cataloguePreviewLanguageReady = true;
        return column;
    }

    /// <summary>
    /// The finish the shown card is drawn with in the players' arrangement: the deck's copies' where the deck holds
    /// the printing, otherwise what a copy of it would be (a printing made only in foil is foil).
    /// </summary>
    private string ShownFinish(CardDefinition definition)
    {
        if (_builder.CountOf(definition.Id) > 0) return _builder.FinishOf(definition.Id);
        var offered = _builder.FinishesOffered(definition.Id);
        return offered.Contains(CardFinish.None) ? CardFinish.None : offered[0];
    }

    private void InspectCatalogue(string? id)
    {
        var definition = id is null ? null : _source.Find(id) ?? _source.All.FirstOrDefault(c => c.Id == id);
        _catalogueSelectionStarted = true; _catalogueInspectedDefinition = definition;
        if (definition is null) { DressPreviewBack(); _cataloguePreview.SetCard(null); RefreshCataloguePreviewLanguage(); return; }
        // Catalogue data is public deck-building data, never a match's remembered hidden face.
        var card = CatalogueCardView(definition);
        // In the players' arrangement the shown card is drawn as the deck's copy of it: foil where the deck's copies
        // of this printing are, and a printing the deck does not hold as a copy of it would be (a printing made only
        // in foil is foil). The earlier arrangement keeps the picture's own record.
        if (Modern)
            card = card with { SetCode = definition.SetCode, CollectorNumber = definition.CollectorNumber, Finish = ShownFinish(definition) };
        _cataloguePreview.SetCard(card);
        _cataloguePreview.SetCatalogueImageKey(new CardImageKey(definition.Name, definition.SetCode, definition.CollectorNumber));
        RefreshCataloguePreviewLanguage();
        var scroll = (ScrollContainer)_catalogueDetails.GetParent(); scroll.ScrollVertical = 0;
    }

    private Control BauFussleiste()
    {
        var leiste = new HFlowContainer();
        leiste.AddThemeConstantOverride("h_separation", 6);
        leiste.AddThemeConstantOverride("v_separation", 6);

        var speichern = FrontendStyle.Action("deck_workshop.save_local", primary: true);
        speichern.Name = "DeckSaveLocal";
        UiActionGlyphs.Apply(speichern, UiActionGlyph.Save);
        speichern.TooltipText = "deck_workshop.save_local_help";
        speichern.Pressed += () => { if (CanUseWorkshopFileButton(speichern)) Speichern(); };
        leiste.AddChild(speichern);

        var laden = FrontendStyle.Action("deck_local.load_file");
        laden.Name = "DeckLoadFile";
        UiActionGlyphs.Apply(laden, UiActionGlyph.Import);
        laden.TooltipText = "deck_local.load_file_help";
        laden.Pressed += () => { if (CanUseWorkshopFileButton(laden)) Laden(); };
        leiste.AddChild(laden);
        leiste.AddChild(BuildClipboardImportButton());
        leiste.AddChild(BuildVCardStarterButton());
        leiste.AddChild(BuildImageDownloadButton());

        var verwenden = FrontendStyle.Action("deck_workshop.upload_room");
        verwenden.Name = "DeckUploadRoom";
        UiActionGlyphs.Apply(verwenden, UiActionGlyph.Upload);
        _useDeck = verwenden;
        verwenden.Pressed += Verwenden;
        leiste.AddChild(verwenden);

        var schliessen = FrontendStyle.Action("common.close");
        schliessen.Name = "DeckCloseWorkshop";
        UiActionGlyphs.Apply(schliessen, UiActionGlyph.Close);
        schliessen.TooltipText = "deck_local.close_help";
        schliessen.Pressed += () => { if (CanUseWorkshopFileButton(schliessen)) RequestClose(); };
        BackKey.Leaves(schliessen, BackKey.Workshop);
        leiste.AddChild(schliessen);

        return leiste;
    }

    // ---------------------------------------------------------------- Verhalten

    private ulong _searchDue;

    private DeckCatalogueFilter? _answeredFilter;
    private string _listedLanguage = "";

    private static void SetTilePending(DeckCardTile tile, bool pending)
    {
        tile.Disabled = tile.Minus.Disabled = pending;
        tile.Plus.Disabled = pending || (tile.Limit is { } cap && tile.Copies >= cap);
    }

    private void SetSearchPending(bool pending)
    {
        // A reused tile must not receive a press on one printing and a release on another.
        foreach (var tile in _tiles) SetTilePending(tile, pending);
        if (pending) _resultCount.Text = UiLocalization.Text("deck_filters.searching");
    }

    private void SucheZeichnen()
    {
        if (_resettingFilters || _treffer is null) return;
        if (_searchDue != 0) { _searchDue = 0; SetSearchPending(false); }
        var selected = SelectedCardId(_treffer);

        // Another question is answered from the top; an edit of the deck or a longer page of the same one stays in place.
        var filter = CurrentCatalogueFilter();
        if (_tileScroll is not null && _answeredFilter is not null && _answeredFilter != filter) { _tileScroll.ScrollVertical = 0; _cataloguePage = 0; _catalogueTake = CatalogueStep; }
        _answeredFilter = filter;
        var take = CatalogueTake;
        // The limits the tiles already asked for answer the legality filter too.
        var matches = DeckCatalogueQuery.Search(_source, _builder, filter, take + 1, Modern ? LimitOf : null);
        var cards = matches.Take(take).ToArray();
        _catalogueMatchCount = matches.Count;
        // Every edit of the deck asks again. While the answer stays the same, the hidden list keeps its thousand lines.
        var language = TranslationServer.GetLocale();
        var unchanged = Modern && _listedLanguage == language && cards.SequenceEqual(_catalogueCards, ReferenceEqualityComparer.Instance);
        _listedLanguage = language;
        if (unchanged) { RefreshCatalogueResultCaption(); RefreshCatalogueGallery(); return; }
        _treffer.Clear();
        _catalogueCards = cards;
        RefreshCatalogueResultCaption();
        foreach (var karte in _catalogueCards)
        {
            var preis =
                // One name may stand for several cards; the list says which one each line is.
                DeckSections.IsVCard(ArtworkGameId) ? $" · {VCardWorkshopText.RowTag(karte)}" : "";

            _treffer.AddItem($"{karte.Name}{preis}");
            _treffer.SetItemMetadata(_treffer.ItemCount - 1, karte.Id);
            _treffer.SetItemTooltip(_treffer.ItemCount - 1, $"{karte.Name}\n{karte.SetCode} {karte.CollectorNumber}\n{string.Join(" · ", karte.Types)}");
        }
        RestoreSelection(_treffer, selected);
        if (ReferenceEquals(_previewSelectionOwner, _treffer) && SelectedCardId(_treffer) is null)
            InspectCatalogue(null);
        RefreshCatalogueGallery();
    }

    private static string? SelectedCardId(ItemList list)
    {
        var selected = list.GetSelectedItems();
        return selected.Length == 0 ? null : list.GetItemMetadata(selected[0]).AsString();
    }

    private static void RestoreSelection(ItemList list, string? cardId)
    {
        if (cardId is null) return;
        for (var i = 0; i < list.ItemCount; i++)
            if (list.GetItemMetadata(i).AsString() == cardId) { list.Select(i); return; }
    }

    private void Hinzu()
    {
        if (_addDeckCard is null || !CanUseWorkshopFileButton(_addDeckCard)
            || _closeConfirmation is not null || _loadConfirmation is not null) return;
        var index = _treffer.GetSelectedItems();
        if (index.Length == 0)
        {
            SetzeStatus(UiLocalization.Text("deck_catalogue.select_before_add"), true);

            return;
        }

        var id = _treffer.GetItemMetadata(_treffer.GetSelectedItems()[0]).AsString();
        var fehler = VCardAddRefusal(id) ?? RulesText(_builder.Add(id, 1));

        if (fehler is not null)
        {
            SetzeStatus(fehler, true);

            return;
        }

        NeuZeichnen();
    }

    private void Weg()
    {
        if (_removeDeckCard is null || !CanUseWorkshopFileButton(_removeDeckCard)
            || _closeConfirmation is not null || _loadConfirmation is not null) return;
        var gewaehlt = _deck.GetSelectedItems();
        if (gewaehlt.Length == 0)
        {
            SetzeStatus(UiLocalization.Text("deck_workshop.select_card_first"), true);

            return;
        }

        var eintrag = (string)_deck.GetItemMetadata(gewaehlt[0]);

        _builder.Remove(eintrag, 1);
        NeuZeichnen();
    }

    private void NeuZeichnen()
    {
        // A use rejection describes the previous draft. Keep other action failures intact.
        if (_useValidationError) SetzeStatus("");
        // Trefferliste neu, falls eine Karte hinzukam, die die Suche eben noch nicht kannte.
        SucheZeichnen();

        var selected = SelectedCardId(_deck);
        _deck.Clear();

        var namen = _builder.CardNames();

        foreach (var id in _builder.Cards)
        {
            if (_builder.Leader?.Id == id) continue;
            var anzahl = _builder.CountOf(id);
            var name = namen.GetValueOrDefault(id)?.Name ?? id;
            // The earlier arrangement has one line per printing; its foil and etched copies are named on it.
            var finishes = _builder.FinishCopies(id).Where(copy => copy.Finish != CardFinish.None)
                .Select(copy => UiLocalization.Text("deck_finish.mixed_part", copy.Count, FinishName(copy.Finish)))
                .ToArray();

            _deck.AddItem($"{anzahl}x {name}" + (finishes.Length == 0 ? string.Empty : " · " + string.Join(", ", finishes)));
            _deck.SetItemMetadata(_deck.ItemCount - 1, id);
        }
        RestoreSelection(_deck, selected);
        if (ReferenceEquals(_previewSelectionOwner, _deck) && SelectedCardId(_deck) is null)
            InspectCatalogue(null);
        RefreshDeckRows(namen);

        _displayedValidation = DraftIssues(_source, _builder);
        _displayedValidationSize = _builder.DrawnSize;
        RefreshDeckValidationLanguage();
        UpdateDeckStatistics();
        RefreshRoomUploadFeedback();
        RefreshVCardComplete();
        RefreshModern();
    }

    // ---------------------------------------------------------------- Datei

    /// <summary>
    /// Writes the deck to a text file the player chooses.
    /// </summary>
    /// <remarks>
    /// <b>The written text is exactly what the server would parse.</b> It comes from
    /// <see cref="DeckBuilder.ToDeckFile"/>, the same call the round-trip test covers, so what the
    /// player saves and what the server later reads cannot drift apart.
    /// </remarks>
    private void Speichern()
    {
        if (!CanAcceptDeckFileCallback() || _closeConfirmation is not null || _loadConfirmation is not null) return;
        var original = _builder;
        var completed = false;
        var chooser = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.SaveFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = "Deckliste speichern",
            Filters = new[] { "*.txt;Deckliste;text/plain" },
            CurrentFile = $"{SanitizeFuerDatei(_builder.Name)}.txt",
        };

        AddChild(chooser);

        chooser.FileSelected += path =>
        {
            // QueueFree is deferred: consume the callback before disk access or user events.
            if (completed) return;
            completed = true;
            try
            {
                if (CanAcceptDeckFileCallback() && ReferenceEquals(_builder, original)) SaveDeckFile(path);
            }
            finally { if (GodotObject.IsInstanceValid(chooser)) chooser.QueueFree(); }
        };

        chooser.Canceled += () =>
        {
            if (completed) return;
            completed = true;
            if (GodotObject.IsInstanceValid(chooser)) chooser.QueueFree();
        };
        chooser.PopupCentered(new Vector2I(900, 620));
    }

    /// <summary>Validates first, then asks before replacing a nonempty working deck.</summary>
    public void LoadDeckText(string text, string fileName) => LoadDeckCandidate(text, fileName, markAsSaved: true, otherTools: Modern);

    /// <param name="otherTools">
    /// The text comes from a file or the clipboard the player chose, so it may be another tool's list: when the
    /// workshop's own reader refuses it, it is read once more as one (<see cref="ReadAnotherToolsList"/>). Only
    /// the players' arrangement asks for that; the earlier one refuses what it refused.
    /// </param>
    private void LoadDeckCandidate(string text, string fileName, bool markAsSaved,
        string draftStatusKey = "deck_clipboard.loaded", string invalidStatusKey = "deck_clipboard.invalid", string? libraryPath = null,
        bool otherTools = false)
    {
        if (!CanAcceptDeckFileCallback()) return;
        if (_closeConfirmation is not null)
        {
            SetzeStatus("deck_local.finish_close", true);
            return;
        }
        if (_loadConfirmation is not null)
        {
            SetzeStatus("deck_local.finish_load", true);
            return;
        }
        DeckBuilder replacement;
        string? note = null;
        // No other tool writes a deck of the stage game: a text the workshop's reader refuses is not translated from one.
        otherTools &= VCardSource is null;
        try
        {
            replacement = DeckFileLoadPolicy.Read(_source, text);
            // A foil or etched marking of a printing that does not exist in that finish: the copies are ordinary, and
            // both arrangements say so.
            if (replacement.FinishesNotKept.Count > 0)
                note = UiLocalization.Text("deck_dialect.finishes", replacement.FinishesNotKept.Count);
            if (replacement.PrintingsReplaced.Count > 0)
                note = UiLocalization.Text("deck_dialect.other_printings", replacement.PrintingsReplaced.Count) + (note is null ? string.Empty : " " + note);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or OverflowException)
        {
            string? refusal = null;
            var other = otherTools ? ReadAnotherToolsList(text, markAsSaved ? fileName : "", out note, out refusal) : null;
            if (other is null)
            {
                // A line that names such a card by its name alone is said as that, with the lines that would work.
                var vcard = VCardLoadRefusal(text);
                SetzeStatus(markAsSaved ? UiLocalization.Text("deck_workshop.load_failed_kept", vcard ?? refusal ?? ex.Message)
                    : vcard ?? UiLocalization.Text(invalidStatusKey), true);
                // The refusal names the lines that would work; it is longer than the feedback box shows at once.
                if (vcard is not null) _ = BringStatusIntoViewAsync();
                return;
            }
            replacement = other;
        }
        OfferReplacement(replacement, fileName, markAsSaved, draftStatusKey, libraryPath, fromShelf: libraryPath is not null, note: note);
    }

    /// <summary>
    /// Installs a complete replacement for the working deck, asking first when that would lose work.
    /// </summary>
    /// <param name="libraryPath">The file of the deck folder the replacement was read from, if it was.</param>
    /// <param name="fromShelf">
    /// The replacement was asked for on the shelf of the deck folder. A working deck that lies in that folder
    /// exactly as it stands is then not asked about: nothing of it is lost. What the file holds at this
    /// moment decides, not what was written to it earlier.
    /// </param>
    /// <param name="note">What a list of another tool held that the loaded deck does not; shown with the status of the load.</param>
    private void OfferReplacement(DeckBuilder replacement, string fileName, bool markAsSaved, string draftStatusKey, string? libraryPath,
        bool fromShelf = false, string? note = null)
    {
        bool Unchanged() => string.Equals(_builder.ToDeckFile(), _savedDeckText, StringComparison.Ordinal);
        // Zero cards does not mean an untouched draft: its name can contain unsaved work.
        if ((_builder.Size == 0 && _builder.Leader is null && Unchanged())
            || (fromShelf && _libraryPaths.TryGetValue(ContextKey, out var stored) && FileHoldsDraft(stored)))
        {
            ApplyLoadedDeck(replacement, fileName, markAsSaved, draftStatusKey, libraryPath, note);
            return;
        }
        var confirmation = new ConfirmationDialog
        {
            Name = "ConfirmDeckReplacement", Title = "deck_local.replace_title", Exclusive = true,
            DialogText = UiLocalization.Text("deck_local.replace_text", _builder.Name, replacement.Name),
        };
        _loadConfirmation = confirmation;
        var original = _builder;
        var draftUnchanged = CaptureDraftConsent(includeInactiveDrafts: false);
        var completed = false;
        AddChild(confirmation);
        bool CompleteLoadConsent()
        {
            if (completed) return false;
            completed = true;
            var current = ReferenceEquals(_loadConfirmation, confirmation);
            if (current) _loadConfirmation = null;
            if (GodotObject.IsInstanceValid(confirmation)) confirmation.QueueFree();
            return current && CanAcceptDeckFileCallback() && ReferenceEquals(_builder, original)
                && _closeConfirmation is null;
        }
        confirmation.Confirmed += () =>
        {
            if (!CompleteLoadConsent()) return;
            if (!draftUnchanged())
            {
                SetzeStatus(UiLocalization.Text("deck_local.consent_changed"), true);
                return;
            }
            ApplyLoadedDeck(replacement, fileName, markAsSaved, draftStatusKey, libraryPath, note);
        };
        confirmation.Canceled += () =>
        {
            if (CompleteLoadConsent()) SetzeStatus(UiLocalization.Text("deck_local.cancelled"));
        };
        confirmation.GetOkButton().Text = "deck_local.replace";
        confirmation.GetCancelButton().Text = "deck_local.cancel";
        confirmation.PopupCentered(new Vector2I(540, 180));
        // Match close consent: replacing work must not be the initial keyboard choice.
        confirmation.GetCancelButton().GrabFocus();
    }

    private void ApplyLoadedDeck(DeckBuilder replacement, string fileName, bool markAsSaved, string draftStatusKey, string? libraryPath = null,
        string? note = null)
    {
        // Installing the complete candidate also clears stale leader/unresolved state.
        _builder = replacement;
        // The draft is another deck now: it belongs to the file it came from, or to none.
        if (libraryPath is null) _libraryPaths.Remove(ContextKey); else _libraryPaths[ContextKey] = libraryPath;
        if (markAsSaved) _savedDeckText = _builder.ToDeckFile();
        _name.Text = _builder.Name;
        DressPreviewBack(); _cataloguePreview.SetCard(null);
        _previewSelectionOwner = null;
        _catalogueDetails.Text = UiLocalization.Text("deck_workshop.no_card_selected");
        // The earlier arrangement keeps its marked result; there the stale card only fed the preview's text.
        if (Modern) ForgetShownCard();
        NeuZeichnen();
        var reasons = DraftReasons();
        string With(string status)
        {
            if (note is null) return status;
            _ = BringStatusIntoViewAsync();
            return status + " " + note;
        }
        if (!markAsSaved)
        {
            SetzeStatus(With(UiLocalization.Text(draftStatusKey, _builder.Size)), reasons.Count > 0);
            return;
        }
        if (fileName.Length == 0)
        {
            SetzeStatus(UiLocalization.Text("deck_library.new_started"));
            return;
        }
        SetzeStatus(With(reasons.Count == 0
            ? UiLocalization.Text("deck_local.loaded_legal", Path.GetFileName(fileName), _builder.Size)
            : UiLocalization.Text("deck_local.loaded_incomplete", Path.GetFileName(fileName), _builder.Size, reasons.Count)),
            reasons.Count > 0);
    }

    /// <summary>Loads a file using the same transactional entry as the rendered fixture.</summary>
    private void Laden()
    {
        if (!CanAcceptDeckFileCallback() || _closeConfirmation is not null || _loadConfirmation is not null) return;
        var original = _builder;
        var completed = false;
        var chooser = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = "Deckliste laden",
            Filters = DeckFileFilters(),
        };

        AddChild(chooser);

        chooser.FileSelected += pfad =>
        {
            // QueueFree is deferred: consume the callback and free the chooser before disk access.
            if (completed) return;
            completed = true;
            if (GodotObject.IsInstanceValid(chooser)) chooser.QueueFree();
            if (!CanAcceptDeckFileCallback() || !ReferenceEquals(_builder, original)
                || _closeConfirmation is not null || _loadConfirmation is not null) return;
            _ = LoadDeckFileAsync(pfad);
        };

        chooser.Canceled += () =>
        {
            if (completed) return;
            completed = true;
            if (GodotObject.IsInstanceValid(chooser)) chooser.QueueFree();
        };
        chooser.PopupCentered(new Vector2I(900, 620));
    }

    /// <summary>
    /// Reads a chosen deck file off the scene thread, then hands the text to the same transactional
    /// entry point. A late result is dropped when the draft, the source or a newer request won.
    /// </summary>
    /// <remarks>
    /// <b>The read never touches the scene tree or the mutable builder.</b> Opening, statting and
    /// decoding run on a worker inside <see cref="DeckTextFileReader"/>; the tree-owned frame wait
    /// only yields the busy status before IO starts. Continuations resume on the scene thread and
    /// re-check the request token, the builder identity and the draft snapshot, so an edit, a format
    /// switch, a close or a second load each win over this one. Cancellation is bounded by
    /// <see cref="DeckFileReadTimeout"/> and by the token that close and tree-removal cancel.
    /// </remarks>
    private async Task LoadDeckFileAsync(string path)
    {
        if (!CanAcceptDeckFileCallback() || _closeConfirmation is not null || _loadConfirmation is not null) return;
        _deckFileLoad?.Cancel();
        var read = new CancellationTokenSource();
        _deckFileLoad = read;
        var builder = _builder;
        var source = _source;
        var context = ContextKey;
        var snapshot = _builder.ToDeckFile();
        var visibleName = _name.Text;
        bool CanApply() => CanAcceptDeckFileCallback() && ReferenceEquals(_deckFileLoad, read);
        bool ContextUnchanged() => ReferenceEquals(_builder, builder) && ReferenceEquals(_source, source)
            && ContextKey == context && _name.Text == visibleName;
        SetzeStatus(UiLocalization.Text("deck_import.status.reading"));
        try
        {
            // The tree owns the awaiter, so removing this screen frees nothing the wait depends on.
            var tree = GetTree();
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!CanApply()) return;
            var contents = await DeckTextFileReader.ReadAsync(path, UserDeckStore.MaxDeckChars, read.Token)
                .WaitAsync(DeckFileReadTimeout, read.Token);
            if (!CanApply()) return;
            if (!ContextUnchanged() || !string.Equals(_builder.ToDeckFile(), snapshot, StringComparison.Ordinal))
            {
                SetzeStatus(UiLocalization.Text("deck_import.status.read_discarded"));
                return;
            }
            LoadDeckText(contents, path);
        }
        catch (OperationCanceledException) when (read.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            if (CanApply() && ContextUnchanged())
                SetzeStatus(ex is InvalidDataException ? UiLocalization.Text("deck_import.status.read_too_large", UserDeckStore.MaxDeckChars)
                    : ex is TimeoutException ? UiLocalization.Text("deck_import.status.read_timeout")
                    : UiLocalization.Text("deck_import.status.read_failed", ex.Message), true);
        }
        finally
        {
            read.Cancel();
            if (ReferenceEquals(_deckFileLoad, read)) _deckFileLoad = null;
            read.Dispose();
        }
    }

    /// <summary>
    /// Hands the deck on, as text, to whoever opened this screen.
    /// </summary>
    /// <remarks>
    /// The deck leaves as text, exactly as it would on disk. That keeps one format on the wire and
    /// one on disk, and it means the import path and the save path produce the same bytes.
    /// </remarks>

    private void Verwenden()
    {
        if (_roomUploadPending) return;
        if (!CanAcceptDeckFileCallback() || _closeConfirmation is not null || _loadConfirmation is not null) return;
        if (UseUnavailableReason?.Invoke() is { } unavailable) { SetzeStatus(unavailable, true); return; }
        var gruende = DraftReasons();

        if (gruende.Count > 0)
        {
            SetzeStatus(
                UiLocalization.Text("deck_workshop.not_playable_yet", string.Join("; ", gruende)), true);
            _useValidationError = true;

            return;
        }

        if (_useValidationError) SetzeStatus("");
        DeckVerwendet?.Invoke(_builder.Name, _builder.ToDeckFile());
    }

    private void SetzeStatus(string text, bool warnung = false)
    {
        _useValidationError = false;
        _status.Text = text;
        _status.AddThemeColorOverride("font_color", warnung ? MatchStyle.Danger : MatchStyle.Muted);
    }

    private static string SanitizeFuerDatei(string name)
    {
        var erlaubt = name.Where(c => Path.GetInvalidFileNameChars().Contains(c) is false).ToArray();

        return erlaubt.Length == 0 ? "deck" : new string(erlaubt);
    }

    /// <summary>A new, empty deck named in the player's language; the rules module names every new deck in German.</summary>
    private static DeckBuilder FreshDeck(IDeckSource source) =>
        new DeckBuilder(source) { Name = UiLocalization.Text("deck_workshop.default_name") };
}
