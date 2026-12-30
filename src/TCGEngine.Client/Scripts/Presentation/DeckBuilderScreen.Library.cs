// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// "My decks": the player's deck folder as the shelf of the workshop, and saving to it without a file dialog.
/// </summary>
/// <remarks>
/// <para>
/// <b>The same deck files, kept in one place.</b> A deck saved here is the text the editor always wrote. Opening
/// one goes through the transactional load every other source uses, so an unsaved draft is asked about before
/// it is replaced, and a deck of another format opens that format's draft.
/// </para>
/// <para>
/// <b>What a row says about legality is asked, not kept.</b> The size on a row is read from the file; whether
/// the deck is valid is asked of its format's deck source, one deck per frame, with the list in force when the
/// deck belongs to the draft that is open.
/// </para>
/// </remarks>
public partial class DeckBuilderScreen
{
    /// <summary>The player's deck folder. Without it the arrangement saves and loads through file dialogs only.</summary>
    public DeckLibrary? Library { get => _library; init => _library = value; }
    private DeckLibrary? _library;

    /// <summary>Asks for another deck folder (Android); null where the folder is fixed. The deck list then offers it.</summary>
    public Action? ChangeLibraryFolder { get; init; }

    /// <summary>
    /// The player chose another deck folder. Drafts keep their text but no longer belong to a file of the old
    /// folder: their next save makes a file in the new one. An open deck list lists the new folder's decks.
    /// </summary>
    public void ReplaceLibrary(DeckLibrary library)
    {
        ArgumentNullException.ThrowIfNull(library);
        if (_library is null) return;
        _library = library;
        foreach (var context in _libraryPaths.Keys.ToArray())
        {
            _libraryPaths.Remove(context);
            if (context == ContextKey) _savedDeckText = "";
            else if (_drafts.TryGetValue(context, out var draft)) _drafts[context] = draft with { SavedText = "" };
        }
        if (LibraryDialogOpen) RefreshLibraryRows();
    }

    /// <summary>The game and format of the room the player is in, when there is one.</summary>
    public Func<(string GameId, string FormatName)?>? RoomContext { get; init; }

    // The deck file each open draft was opened from or saved to.
    private readonly Dictionary<string, string> _libraryPaths = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IDeckSource?> _librarySources = new(StringComparer.Ordinal);
    private sealed record LibraryItem(DeckLibrary.Entry Entry, Control Row, string SearchText, Label Status, Button Open, Window Owner)
    {
        public bool Checked { get; set; }
    }
    private readonly Queue<LibraryItem> _libraryPending = new();
    private Window? _libraryDialog;
    private VBoxContainer? _libraryRows;
    private LineEdit? _librarySearch;
    private Label? _libraryNoMatches;
    private readonly List<LibraryItem> _libraryIndex = new();
    private Label? _libraryStatus;
    private Button? _saveLibrary, _moreActions;
    private Control? _moreRow;

    private bool LibraryOffered => Modern && Library is not null;
    private bool LibraryDialogOpen => _libraryDialog is { } window && GodotObject.IsInstanceValid(window) && !window.IsQueuedForDeletion();

    // ---------------------------------------------------------------- footer

    /// <summary>
    /// One row of what the screen is for - save, use in the room, the shelf, close - and a second, folded row
    /// for the file actions that are needed now and then.
    /// </summary>
    private Control ArrangeFooter(HFlowContainer flow)
    {
        var column = FrontendStyle.Column(8);
        var row = FrontendStyle.Row(8); column.AddChild(row);
        Button Take(string name)
        {
            var button = flow.GetChildren().OfType<Button>().First(candidate => candidate.Name == name);
            flow.RemoveChild(button); return button;
        }
        var file = Take("DeckSaveLocal"); var upload = Take("DeckUploadRoom"); var close = Take("DeckCloseWorkshop");
        if (LibraryOffered)
        {
            var save = _saveLibrary = FrontendStyle.Action("deck_library.save", primary: true);
            save.Name = "DeckSaveLibrary";
            UiActionGlyphs.Apply(save, UiActionGlyph.Save);
            save.Pressed += () => { if (CanUseWorkshopFileButton(save)) SaveToLibrary(); };
            row.AddChild(save);
        }
        else row.AddChild(file);
        row.AddChild(upload);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        // An empty workshop is where a new player stands: the starter decks are in reach there, not behind "More".
        var starters = Take("DeckLoadVCardStarter"); FrontendStyle.StyleQuiet(starters); row.AddChild(starters);
        if (LibraryOffered)
        {
            var open = FrontendStyle.Action("deck_library.open");
            open.Name = "DeckOpenLibrary";
            FrontendStyle.StyleQuiet(open);
            UiActionGlyphs.Apply(open, UiActionGlyph.Decks);
            open.TooltipText = "deck_library.open_help";
            open.Pressed += () => { if (CanUseWorkshopFileButton(open) && CanEditDeck()) ShowLibrary(); };
            row.AddChild(open);
        }
        var more = _moreActions = FrontendStyle.Action("deck_library.more");
        more.Name = "DeckMoreActions"; more.ToggleMode = true;
        FrontendStyle.StyleQuiet(more);
        UiActionGlyphs.Apply(more, UiActionGlyph.More);
        more.TooltipText = "deck_library.more_help";
        row.AddChild(more);
        FrontendStyle.StyleQuiet(close); row.AddChild(close);

        var rest = new HFlowContainer { Name = "DeckMoreRow", Visible = false };
        rest.AddThemeConstantOverride("h_separation", 8);
        rest.AddThemeConstantOverride("v_separation", 8);
        _moreRow = rest; column.AddChild(rest);
        if (LibraryOffered) { FrontendStyle.StyleQuiet(file); rest.AddChild(file); }
        foreach (var other in flow.GetChildren().OfType<Button>().ToArray())
        {
            flow.RemoveChild(other); FrontendStyle.StyleQuiet(other); rest.AddChild(other);
        }
        rest.AddChild(BuildExportButton());
        more.Toggled += shown => { if (GodotObject.IsInstanceValid(rest)) rest.Visible = shown; };
        flow.Free();
        return column;
    }

    private void RefreshLibrarySave()
    {
        if (_saveLibrary is null) return;
        var empty = _builder.Size == 0 && _builder.Leader is null;
        _saveLibrary.Disabled = empty;
        _saveLibrary.TooltipText = empty ? "deck_library.empty_not_saved" : "deck_library.save_help";
    }

    // ---------------------------------------------------------------- saving

    /// <summary>
    /// Writes the draft to the deck folder: to the file it was opened from or saved to before, otherwise to a
    /// new file named after the deck.
    /// </summary>
    private void SaveToLibrary()
    {
        if (!LibraryOffered || !CanEditDeck()) return;
        if (_builder.Size == 0 && _builder.Leader is null)
        {
            // A deck text without a card line is one the editor refuses to read back.
            SetzeStatus(UiLocalization.Text("deck_library.empty_not_saved"), true);
            return;
        }
        try
        {
            var text = _builder.ToDeckFile();
            var known = _libraryPaths.GetValueOrDefault(ContextKey);
            var path = Library!.Save(Library.Holds(known) ? known : null, _builder.Name, text);
            // A file holds one deck. Another draft that lay in this file lies nowhere now.
            ReleaseLibraryFile(path, keep: ContextKey);
            _libraryPaths[ContextKey] = path;
            _savedDeckText = text;
            SetzeStatus(UiLocalization.Text("deck_library.saved", _builder.Name));
            Gespeichert?.Invoke(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            SetzeStatus(UiLocalization.Text("deck_library.save_failed", ex.Message), true);
        }
    }

    /// <summary>
    /// A deck file was overwritten or deleted. Every draft that lay in it, other than <paramref name="keep"/>,
    /// is a deck of its own again: its next save gets a new file, and until then it counts as unsaved work.
    /// </summary>
    private void ReleaseLibraryFile(string path, string? keep)
    {
        foreach (var context in _libraryPaths.Where(pair => pair.Value == path && pair.Key != keep).Select(pair => pair.Key).ToArray())
        {
            _libraryPaths.Remove(context);
            if (context == ContextKey) _savedDeckText = "";
            else if (_drafts.TryGetValue(context, out var draft)) _drafts[context] = draft with { SavedText = "" };
        }
    }

    /// <summary>
    /// Whether a deck file of the folder holds the open draft as it stands now: the very text the draft
    /// writes, or a text that reads into this format as the same deck, as a list without a format line does.
    /// </summary>
    private bool FileHoldsDraft(string path)
    {
        if (Library is null) return false;
        try
        {
            var text = Library.Read(path);
            var draft = _builder.ToDeckFile();
            return string.Equals(text, draft, StringComparison.Ordinal)
                || string.Equals(DeckFileLoadPolicy.Read(_source, text).ToDeckFile(), draft, StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
            or ArgumentException or OverflowException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Whether a deck file says which format it is for. A plain list of cards does not.</summary>
    private static bool StatesFormat(DeckLibrary.Entry entry) =>
        entry.FormatName.Length > 0 && !string.Equals(entry.FormatName, "Unknown", StringComparison.OrdinalIgnoreCase);

    // ---------------------------------------------------------------- the shelf

    private void OfferLibraryAtStart()
    {
        if (!LibraryOffered) return;
        try { if (!Library!.HasDecks()) return; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
        CallDeferred(nameof(ShowLibrary));
    }

    private void ShowLibrary()
    {
        if (LibraryDialogOpen) { _libraryDialog!.GrabFocus(); return; }
        if (!LibraryOffered || !CanEditDeck()) return;
        var size = new Vector2I(940, 640);
        var (window, body) = FrontendStyle.Dialog("DeckLibraryDialog", "deck_library.title", size, 10);
        _libraryDialog = window; AddChild(window); FrontendStyle.Dim(this, window);
        var head = FrontendStyle.Row(12); body.AddChild(head);
        var title = FrontendStyle.Heading("deck_library.title", 26);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill; head.AddChild(title);
        var fresh = DialogButton("DeckLibraryNew", "deck_library.new");
        fresh.CustomMinimumSize = new Vector2(170, 40); head.AddChild(fresh);
        fresh.Pressed += () => { if (ReferenceEquals(window, _libraryDialog) && CanUseWorkshopFileButton(fresh)) NewLibraryDeck(); };
        var folder = FrontendStyle.Text(UiLocalization.Text("deck_library.folder", Library!.Root), 13, MatchStyle.Muted, true);
        folder.Name = "DeckLibraryFolder"; folder.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        if (ChangeLibraryFolder is { } change)
        {
            var folderRow = FrontendStyle.Row(8); body.AddChild(folderRow);
            folder.SizeFlagsHorizontal = SizeFlags.ExpandFill; folder.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            folderRow.AddChild(folder);
            var other = DialogButton("DeckLibraryChangeFolder", "deck_library.change_folder");
            other.CustomMinimumSize = new Vector2(190, 40); folderRow.AddChild(other);
            // The folder dialog is an exclusive window of its own; two at once are refused by Godot, so the deck
            // list closes first. "My decks" shows the new folder when it is opened again.
            other.Pressed += () =>
            {
                if (!ReferenceEquals(window, _libraryDialog) || !CanUseWorkshopFileButton(other)) return;
                CloseLibrary(); change();
            };
        }
        else body.AddChild(folder);
        var search = _librarySearch = FrontendStyle.Input("DeckLibrarySearch", "deck_library.search");
        search.ClearButtonEnabled = true;
        body.AddChild(search);
        var scroll = FrontendStyle.Scroll("DeckLibraryScroll"); body.AddChild(scroll);
        search.TextChanged += _ =>
        {
            if (!ReferenceEquals(window, _libraryDialog)) return;
            FilterLibraryRows();
            scroll.ScrollVertical = 0;
        };
        search.TextSubmitted += _ =>
        {
            if (!ReferenceEquals(window, _libraryDialog)) return;
            foreach (var item in _libraryIndex)
                if (CanUseWorkshopFileButton(item.Open)) { item.Open.GrabFocus(); break; }
        };
        _libraryRows = FrontendStyle.Column(6);
        _libraryRows.Name = "DeckLibraryRows"; _libraryRows.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(_libraryRows);
        var bottom = FrontendStyle.Row(8); body.AddChild(bottom);
        _libraryStatus = FrontendStyle.Text("", 14, MatchStyle.Muted, true); _libraryStatus.Name = "DeckLibraryStatus";
        _libraryStatus.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _libraryStatus.SizeFlagsHorizontal = SizeFlags.ExpandFill; _libraryStatus.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        bottom.AddChild(_libraryStatus);
        var close = DialogButton("DeckLibraryClose", "common.close");
        close.CustomMinimumSize = new Vector2(150, 40); bottom.AddChild(close);
        void CloseCurrent() { if (ReferenceEquals(window, _libraryDialog)) CloseLibrary(); }
        close.Pressed += CloseCurrent;
        window.CloseRequested += CloseCurrent;
        RefreshLibraryRows();
        window.PopupCentered(size);
        if (_libraryIndex.Count > 0) search.GrabFocus(); else fresh.GrabFocus();
    }

    private void FilterLibraryRows()
    {
        if (_librarySearch is null || _libraryNoMatches is null) return;
        var query = _librarySearch.Text.Trim();
        var any = false;
        // Defer hidden decks, but keep the results of checks already completed.
        _libraryPending.Clear();
        foreach (var item in _libraryIndex)
        {
            var match = item.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase);
            if (item.Row.Visible != match) item.Row.Visible = match;
            if (match && !item.Checked) _libraryPending.Enqueue(item);
            any |= match;
        }
        _libraryNoMatches.Visible = !any;
    }

    private void CloseLibrary()
    {
        if (_libraryDialog is not { } window) return;
        _libraryDialog = null; _libraryRows = null; _libraryStatus = null;
        _librarySearch = null; _libraryNoMatches = null; _libraryIndex.Clear();
        _libraryPending.Clear();
        _librarySources.Clear();
        if (GodotObject.IsInstanceValid(window)) { window.Hide(); window.QueueFree(); }
    }

    private void LibraryStatus(string text, bool warning = false)
    {
        if (_libraryStatus is null) return;
        _libraryStatus.Text = text;
        _libraryStatus.AddThemeColorOverride("font_color", warning ? MatchStyle.Danger : MatchStyle.Muted);
    }

    /// <summary>The format a deck file names, or the open draft's when the file names none.</summary>
    private DeckWorkshopFormat? LibraryFormat(DeckLibrary.Entry entry)
    {
        var current = AvailableFormats.FirstOrDefault(format => format.GameId == GameKey && format.FormatName == _source.FormatName)
            ?? new DeckWorkshopFormat(GameKey, GameKey, _source.FormatName, _source.DisplayName);
        if (!StatesFormat(entry) || string.Equals(entry.FormatName, current.FormatName, StringComparison.OrdinalIgnoreCase)) return current;
        return AvailableFormats.FirstOrDefault(format => string.Equals(format.FormatName, entry.FormatName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether every format of this entry's game takes the same decks.</summary>
    private bool FormatsSameRules(DeckWorkshopFormat format) =>
        DeckRulesKeys.AllShare(AvailableFormats.Where(f => f.GameId == format.GameId).Select(f => f.FormatName));

    private IDeckSource? LibrarySource(DeckWorkshopFormat format)
    {
        var key = format.GameId + "/" + format.FormatName;
        if (key == ContextKey) return _source;
        if (_drafts.TryGetValue(key, out var draft)) return draft.Source;
        if (!_librarySources.TryGetValue(key, out var source))
            _librarySources[key] = source = SourceFactory?.Invoke(format.GameId, format.FormatName);
        return source;
    }

    private void RefreshLibraryRows()
    {
        if (!LibraryDialogOpen || _libraryRows is null || Library is null) return;
        _libraryIndex.Clear(); _libraryNoMatches = null;
        _libraryPending.Clear();
        foreach (var child in _libraryRows.GetChildren()) { _libraryRows.RemoveChild(child); child.QueueFree(); }
        IReadOnlyList<DeckLibrary.Entry> entries;
        try { entries = Library.Entries(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LibraryStatus(UiLocalization.Text("deck_library.failed", ex.Message), true);
            return;
        }
        if (entries.Count == 0)
        {
            var empty = FrontendStyle.Text("deck_library.empty", 15, MatchStyle.Muted, true);
            empty.Name = "DeckLibraryEmpty"; _libraryRows.AddChild(empty);
            return;
        }
        var room = RoomContext?.Invoke();
        var locale = UiCatalogue.NormalizeLocale(TranslationServer.GetLocale());
        var window = _libraryDialog!;
        var number = 0;
        foreach (var entry in entries)
        {
            var format = LibraryFormat(entry);
            var row = FrontendStyle.Surface(10); row.Name = "DeckLibraryRow_" + number++;
            var line = FrontendStyle.Row(10); row.AddChild(line);
            var text = FrontendStyle.Column(2); text.SizeFlagsHorizontal = SizeFlags.ExpandFill; line.AddChild(text);
            var name = FrontendStyle.Heading(entry.Name, 18); name.Name = "Name";
            var parts = new List<string>();
            // A file without a format line opens in whatever format is open; the row does not say it is that format's.
            var stated = StatesFormat(entry);
            if (!stated && entry.Problem is null) parts.Add(UiLocalization.Text("deck_library.row.no_format"));
            // A format is named in the player's language where the catalogue has its name.
            // Where the formats take the same decks, a deck belongs to the game and says no match length.
            else if (stated && format is not null)
                parts.Add(FormatsSameRules(format) ? format.GameName : $"{format.GameName} · {FormatCaption(format)}");
            else if (stated) parts.Add(entry.FormatName);
            if (entry.Problem is null) parts.Add(UiLocalization.Text("deck_library.row.cards", entry.Cards));
            parts.Add(UiLocalization.Text("deck_library.row.changed", UiFormats.Date(entry.ModifiedUtc.ToLocalTime(), locale)));
            if (stated && room is { } here && format is not null && string.Equals(here.GameId, format.GameId, StringComparison.OrdinalIgnoreCase)
                && (string.Equals(here.FormatName, format.FormatName, StringComparison.OrdinalIgnoreCase) || FormatsSameRules(format) && DeckRulesKeys.Share(here.FormatName, format.FormatName)))
                parts.Add(UiLocalization.Text("deck_library.row.room"));
            var meta = FrontendStyle.Text(string.Join(" · ", parts), 14, FrontendStyle.Sage); meta.Name = "Meta";
            var status = FrontendStyle.Text(UiLocalization.Text("deck_library.row.checking"), 14, MatchStyle.Muted); status.Name = "Status";
            foreach (var label in new[] { name, meta, status })
            {
                label.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
                label.ClipText = true; label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                text.AddChild(label);
            }
            var open = DialogButton("Open", "deck_library.row.open", primary: true);
            var copy = DialogButton("Copy", "deck_library.row.copy");
            var delete = DialogButton("Delete", "deck_library.row.delete");
            FrontendStyle.StyleQuiet(copy); FrontendStyle.StyleQuiet(delete);
            // Until the deck was looked at, nothing says it can be opened.
            open.Disabled = true;
            copy.Disabled = entry.Problem is not null;
            foreach (var button in new[] { open, copy, delete }) { button.SizeFlagsVertical = SizeFlags.ShrinkCenter; line.AddChild(button); }
            bool Active(Button button) => ReferenceEquals(_libraryDialog, window) && CanUseWorkshopFileButton(button);
            open.Pressed += () => { if (Active(open)) OpenLibraryDeck(entry); };
            copy.Pressed += () => { if (Active(copy)) CopyLibraryDeck(entry); };
            delete.Pressed += () => { if (Active(delete)) AskDeleteLibraryDeck(entry); };
            name.MouseFilter = meta.MouseFilter = status.MouseFilter = MouseFilterEnum.Pass;
            name.TooltipText = entry.Name + "\n" + entry.FileName;
            meta.TooltipText = meta.Text;
            var searchText = $"{entry.Name}\n{entry.FileName}\n{entry.FormatName}\n{meta.Text}";
            _libraryIndex.Add(new LibraryItem(entry, row, searchText, status, open, window));
            _libraryRows.AddChild(row);
        }
        _libraryNoMatches = FrontendStyle.Text("deck_library.no_matches", 15, MatchStyle.Muted, true);
        _libraryRows.AddChild(_libraryNoMatches);
        FilterLibraryRows();
        if (window.Visible) _librarySearch?.GrabFocus();
    }

    /// <summary>Looks at one waiting deck per frame, so a long shelf opens at once and fills in.</summary>
    private void PumpLibraryStatus()
    {
        if (_libraryPending.Count == 0) return;
        var item = _libraryPending.Dequeue();
        var (entry, _, _, status, open, owner) = item;
        if (!ReferenceEquals(_libraryDialog, owner) || !LibraryDialogOpen
            || !GodotObject.IsInstanceValid(status) || !GodotObject.IsInstanceValid(open)) return;
        var (text, level, canOpen) = DescribeLibraryDeck(entry);
        item.Checked = true;
        status.Text = text; status.TooltipText = text;
        status.AddThemeColorOverride("font_color", level switch { 0 => MatchStyle.Mint, 1 => MatchStyle.Gold, _ => MatchStyle.Danger });
        open.Disabled = !canOpen;
    }

    /// <returns>The status line, 0 for valid, 1 for open points, 2 for a deck that cannot be opened, and whether it can.</returns>
    private (string Text, int Level, bool CanOpen) DescribeLibraryDeck(DeckLibrary.Entry entry)
    {
        if (entry.TooLarge) return (UiLocalization.Text("deck_library.row.too_large"), 2, false);
        if (entry.Problem is { } problem) return (UiLocalization.Text("deck_library.row.unreadable", problem), 2, false);
        if (LibraryFormat(entry) is not { } format || LibrarySource(format) is not { } source)
            return (UiLocalization.Text("deck_library.row.format_unknown", entry.FormatName), 2, false);
        try
        {
            var open = DraftIssues(source, DeckFileLoadPolicy.Read(source, Library!.Read(entry))).Count;
            return open == 0 ? (UiLocalization.Text("deck_workshop.status.ready"), 0, true)
                : (UiLocalization.Text("deck_workshop.status.open", open), 1, true);
        }
        catch (DeckLibrary.FileTooLargeException)
        {
            return (UiLocalization.Text("deck_library.row.too_large"), 2, false);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException
            or ArgumentException or OverflowException or InvalidOperationException)
        {
            return (UiLocalization.Text("deck_library.row.unreadable", ex.Message), 2, false);
        }
    }

    // ---------------------------------------------------------------- what a row does

    private void OpenLibraryDeck(DeckLibrary.Entry entry)
    {
        if (!LibraryDialogOpen || Library is null || !CanAcceptDeckFileCallback()) return;
        if (LibraryFormat(entry) is not { } format)
        {
            LibraryStatus(UiLocalization.Text("deck_library.row.format_unknown", entry.FormatName), true);
            return;
        }
        string text;
        try { text = Library.Read(entry); }
        catch (DeckLibrary.FileTooLargeException)
        {
            LibraryStatus(UiLocalization.Text("deck_library.row.too_large"), true);
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            LibraryStatus(UiLocalization.Text("deck_library.failed", ex.Message), true);
            return;
        }
        CloseLibrary();
        var key = format.GameId + "/" + format.FormatName;
        // A deck of a format built by the same rules opens in the open draft's format, unless a draft of its own waits under it.
        var covered = format.GameId == (ArtworkGameId ?? DefaultGame) && DeckRulesKeys.Share(format.FormatName, _source.FormatName) && !_drafts.ContainsKey(key) && OneRuleSet;
        if (key != ContextKey && !covered) SwitchDraft(format.GameId, format.FormatName);
        // A refused switch leaves the open draft alone; loading into it would be the wrong format.
        if (key != ContextKey && !covered) return;
        // The file name, not the path: on Android the path is a document URI.
        LoadDeckCandidate(text, entry.FileName ?? entry.Path, markAsSaved: true, libraryPath: entry.Path);
    }

    private void NewLibraryDeck()
    {
        if (!LibraryDialogOpen || !CanAcceptDeckFileCallback()) return;
        CloseLibrary();
        if (!CanEditDeck()) return;
        OfferReplacement(FreshDeck(_source), "", markAsSaved: true, "deck_clipboard.loaded", libraryPath: null, fromShelf: true);
    }

    private void CopyLibraryDeck(DeckLibrary.Entry entry)
    {
        if (!LibraryDialogOpen || Library is null || !CanAcceptDeckFileCallback()) return;
        try
        {
            var name = UiLocalization.Text("deck_library.copy_name", entry.Name);
            Library.Duplicate(entry, name);
            RefreshLibraryRows();
            LibraryStatus(UiLocalization.Text("deck_library.copied", name));
        }
        catch (DeckLibrary.FileTooLargeException)
        {
            LibraryStatus(UiLocalization.Text("deck_library.row.too_large"), true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            LibraryStatus(UiLocalization.Text("deck_library.failed", ex.Message), true);
        }
    }

    private void AskDeleteLibraryDeck(DeckLibrary.Entry entry)
    {
        if (!LibraryDialogOpen) return;
        var window = _libraryDialog!;
        var confirmation = new ConfirmationDialog
        {
            Name = "ConfirmDeckLibraryDelete", Title = "deck_library.delete_title", Exclusive = true, DialogAutowrap = true,
            DialogText = UiLocalization.Text("deck_library.delete_text", entry.Name),
        };
        window.AddChild(confirmation);
        var done = false;
        confirmation.Confirmed += () =>
        {
            if (done) return;
            done = true;
            if (GodotObject.IsInstanceValid(confirmation)) confirmation.QueueFree();
            if (ReferenceEquals(_libraryDialog, window)) DeleteLibraryDeck(entry);
        };
        confirmation.Canceled += () =>
        {
            if (done) return;
            done = true;
            if (GodotObject.IsInstanceValid(confirmation)) confirmation.QueueFree();
        };
        confirmation.GetOkButton().Text = "deck_library.delete_confirm";
        confirmation.GetCancelButton().Text = "common.cancel";
        confirmation.PopupCentered(new Vector2I(540, 190));
        // Deleting is not the answer a stray Enter gives.
        confirmation.GetCancelButton().GrabFocus();
    }

    private void DeleteLibraryDeck(DeckLibrary.Entry entry)
    {
        if (!LibraryDialogOpen || Library is null || !CanAcceptDeckFileCallback()) return;
        try { Library.Delete(entry); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            LibraryStatus(UiLocalization.Text("deck_library.failed", ex.Message), true);
            return;
        }
        // A draft that lay in that file is the only copy of its deck now.
        ReleaseLibraryFile(entry.Path, keep: null);
        RefreshLibraryRows();
        LibraryStatus(UiLocalization.Text("deck_library.deleted", entry.Name));
    }
}
