// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The window that manages the player's own card lists of one game: new, rename, import, export, delete, and
/// what a list holds.
/// </summary>
/// <remarks>
/// <para>
/// <b>Cards are put on a list where cards are.</b> The window shows and removes entries; a card is set on a list
/// from the inspected card of the catalogue, with the list chosen for the draft, where its text and its limit
/// are in view.
/// </para>
/// <para>
/// <b>Every change is written at once</b> to the list's file and, when the current draft is built by that list,
/// applied to the draft, so the window never holds a second, unsaved copy of a list.
/// </para>
/// </remarks>
public partial class DeckBuilderScreen
{
    /// <summary>Lists taken from one imported file; a simulator file holds a handful.</summary>
    private const int MaxImportedLists = 50;

    private Window? _listDialog;
    private ItemList? _dialogLists, _dialogEntries;
    private LineEdit? _dialogName;
    private Label? _dialogSummary, _dialogStatus;
    private Button? _dialogExport, _dialogDelete, _dialogRemoveEntry;
    private string? _dialogSelected;
    private CancellationTokenSource? _listFileRead;

    private bool ListDialogOpen => _listDialog is { } window && GodotObject.IsInstanceValid(window) && !window.IsQueuedForDeletion();

    private DeckCardListStore.Entry? ListDialogEntry() => _lists.FirstOrDefault(entry => entry.Path == _dialogSelected);

    private static Button DialogButton(string name, string text, bool primary = false)
    {
        var button = FrontendStyle.Action(text, primary);
        button.Name = name; button.CustomMinimumSize = new Vector2(0, 40);
        button.AddThemeFontSizeOverride("font_size", 15);
        return button;
    }

    private void ShowListDialog()
    {
        if (ListDialogOpen) { _listDialog!.GrabFocus(); return; }
        if (ListLevels.Count == 0 || !CanAcceptDeckFileCallback()) return;
        // The window shows the folder as it is now, and the draft follows what the folder now says.
        RestoreListForContext();
        var size = new Vector2I(900, 620);
        var (window, body) = FrontendStyle.Dialog("DeckListDialog", "deck_lists.dialog.window", size, 10);
        _listDialog = window; AddChild(window); FrontendStyle.Dim(this, window);
        var gameName = AvailableFormats.FirstOrDefault(format => format.GameId == GameKey)?.GameName ?? GameKey;
        var title = FrontendStyle.Heading(UiLocalization.Text("deck_lists.dialog.title", gameName), 24);
        title.AutoTranslateMode = AutoTranslateModeEnum.Disabled; body.AddChild(title);
        body.AddChild(FrontendStyle.Text("deck_lists.dialog.description", 14, FrontendStyle.Sage, true));
        if (!ListLevels.Contains(1)) body.AddChild(FrontendStyle.Text("deck_lists.dialog.bans_only", 14, MatchStyle.Gold, true));

        var columns = FrontendStyle.Row(12); columns.SizeFlagsVertical = SizeFlags.ExpandFill; body.AddChild(columns);
        var left = FrontendStyle.Column(8); left.CustomMinimumSize = new Vector2(280, 0); columns.AddChild(left);
        var lists = _dialogLists = new ItemList { Name = "DeckListFiles", SizeFlagsVertical = SizeFlags.ExpandFill, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        FrontendStyle.StyleList(lists); left.AddChild(lists);
        lists.ItemSelected += index =>
        {
            if (!ListDialogOpen) return;
            _dialogSelected = lists.GetItemMetadata((int)index).AsString();
            RefreshListDialogDetail();
        };
        var make = FrontendStyle.Row(8); left.AddChild(make);
        var create = DialogButton("DeckListNew", "deck_lists.dialog.new", primary: true);
        var import = DialogButton("DeckListImport", "deck_lists.dialog.import");
        create.SizeFlagsHorizontal = import.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        make.AddChild(create); make.AddChild(import);
        create.Pressed += CreateList;
        import.Pressed += () => ChooseListFile(save: false);

        var right = FrontendStyle.Column(8); right.SizeFlagsHorizontal = SizeFlags.ExpandFill; columns.AddChild(right);
        var name = _dialogName = FrontendStyle.Input("DeckListName", "deck_lists.dialog.name_placeholder");
        name.MaxLength = 80;
        right.AddChild(FrontendStyle.Field("deck_lists.dialog.name", name));
        name.TextSubmitted += _ => RenameSelectedList();
        name.FocusExited += RenameSelectedList;
        _dialogSummary = FrontendStyle.Text("", 14, FrontendStyle.Sage, true); _dialogSummary.Name = "DeckListSummary";
        _dialogSummary.AutoTranslateMode = AutoTranslateModeEnum.Disabled; right.AddChild(_dialogSummary);
        var entries = _dialogEntries = new ItemList { Name = "DeckListEntries", SizeFlagsVertical = SizeFlags.ExpandFill, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        FrontendStyle.StyleList(entries); right.AddChild(entries);
        entries.ItemSelected += _ => RefreshListDialogButtons();
        right.AddChild(FrontendStyle.Text("deck_lists.dialog.how", 13, MatchStyle.Muted, true));
        var edit = FrontendStyle.Row(8); right.AddChild(edit);
        _dialogRemoveEntry = DialogButton("DeckListRemoveEntry", "deck_lists.dialog.remove_entry");
        _dialogExport = DialogButton("DeckListExport", "deck_lists.dialog.export");
        _dialogDelete = DialogButton("DeckListDelete", "deck_lists.dialog.delete");
        edit.AddChild(_dialogRemoveEntry);
        edit.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        edit.AddChild(_dialogExport); edit.AddChild(_dialogDelete);
        _dialogRemoveEntry.Pressed += RemoveSelectedEntry;
        _dialogExport.Pressed += () => ChooseListFile(save: true);
        _dialogDelete.Pressed += AskDeleteSelectedList;

        var bottom = FrontendStyle.Row(8); body.AddChild(bottom);
        _dialogStatus = FrontendStyle.Text("", 14, MatchStyle.Muted, true); _dialogStatus.Name = "DeckListStatus";
        _dialogStatus.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _dialogStatus.SizeFlagsHorizontal = SizeFlags.ExpandFill; _dialogStatus.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        bottom.AddChild(_dialogStatus);
        var close = DialogButton("DeckListClose", "common.close"); close.CustomMinimumSize = new Vector2(150, 40);
        bottom.AddChild(close);
        close.Pressed += CloseListDialog;
        window.CloseRequested += CloseListDialog;

        _dialogSelected = ActiveList?.Path;
        RefreshListDialog();
        // An empty window is otherwise all a folder that cannot be read has to show.
        if (_listFolderProblem is { } problem) DialogStatus(problem, warning: true);
        window.PopupCentered(size);
        if (_lists.Count > 0) lists.GrabFocus(); else create.GrabFocus();
    }

    private void CloseListDialog()
    {
        if (_listDialog is not { } window) return;
        RenameSelectedList();
        _listDialog = null;
        _listFileRead?.Cancel();
        _dialogLists = null; _dialogEntries = null; _dialogName = null; _dialogSummary = null; _dialogStatus = null;
        _dialogExport = null; _dialogDelete = null; _dialogRemoveEntry = null; _dialogSelected = null;
        if (GodotObject.IsInstanceValid(window)) { window.Hide(); window.QueueFree(); }
        if (!CanAcceptDeckFileCallback()) return;
        RestoreListForContext();
        RefreshModern();
    }

    private void DialogStatus(string text, bool warning = false)
    {
        if (_dialogStatus is null) return;
        _dialogStatus.Text = text;
        _dialogStatus.AddThemeColorOverride("font_color", warning ? MatchStyle.Danger : MatchStyle.Muted);
    }

    // ---------------------------------------------------------------- showing

    private void RefreshListDialog()
    {
        if (!ListDialogOpen || _dialogLists is null) return;
        _dialogLists.Clear();
        foreach (var entry in _lists)
        {
            _dialogLists.AddItem(entry.Name);
            var index = _dialogLists.ItemCount - 1;
            _dialogLists.SetItemMetadata(index, entry.Path);
            if (entry.List is null) _dialogLists.SetItemCustomFgColor(index, MatchStyle.Danger);
            if (entry.Path == _dialogSelected) _dialogLists.Select(index);
        }
        if (_dialogLists.GetSelectedItems().Length == 0)
        {
            _dialogSelected = _lists.Count > 0 ? _lists[0].Path : null;
            if (_lists.Count > 0) _dialogLists.Select(0);
        }
        RefreshListDialogDetail();
    }

    private void RefreshListDialogDetail()
    {
        if (_dialogName is null || _dialogSummary is null || _dialogEntries is null) return;
        var entry = ListDialogEntry();
        _dialogEntries.Clear();
        _dialogName.Editable = entry?.List is not null;
        var bad = false;
        if (entry is null)
        {
            _dialogName.Text = "";
            _dialogSummary.Text = UiLocalization.Text("deck_lists.dialog.empty");
        }
        else if (entry.List is not { } list)
        {
            _dialogName.Text = entry.Name;
            _dialogSummary.Text = entry.TooLarge ? UiLocalization.Text("deck_lists.too_large")
                : UiLocalization.Text("deck_lists.problem", entry.Problem ?? "");
            bad = true;
        }
        else
        {
            if (!_dialogName.HasFocus()) _dialogName.Text = list.Name;
            // What this game's rules leave out of the list is said, not shown as if it were in force.
            var ignored = list.IgnoredBy(GameKey);
            var lines = new List<string>
            {
                ListLevels.Contains(1) ? UiLocalization.Text("deck_lists.dialog.summary", list.CountAt(0), list.CountAt(1), list.CountAt(2))
                    : UiLocalization.Text("deck_lists.dialog.summary_bans", list.CountAt(0)),
            };
            if (!ignored.Default && list.DefaultLimit is 0) lines.Add(UiLocalization.Text("deck_lists.dialog.whitelist"));
            else if (!ignored.Default && list.DefaultLimit is { } fallback) lines.Add(UiLocalization.Text("deck_lists.dialog.default", fallback));
            var unresolved = list.Canonical(key => _source.Find(key)).Unresolved.Count;
            if (unresolved > 0) lines.Add(UiLocalization.Text("deck_lists.dialog.unresolved", unresolved));
            if (ignored.Entries > 0) lines.Add(UiLocalization.Text("deck_lists.dialog.ignored", ignored.Entries));
            if (ignored.Default) lines.Add(UiLocalization.Text("deck_lists.dialog.default_ignored"));
            _dialogSummary.Text = string.Join("\n", lines);
            foreach (var (key, copies) in list.Limits.OrderBy(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
            {
                _dialogEntries.AddItem($"{LevelText(copies)} · {key}");
                _dialogEntries.SetItemMetadata(_dialogEntries.ItemCount - 1, key);
            }
        }
        _dialogSummary.AddThemeColorOverride("font_color", bad ? MatchStyle.Danger : FrontendStyle.Sage);
        RefreshListDialogButtons();
    }

    private void RefreshListDialogButtons()
    {
        var entry = ListDialogEntry();
        if (_dialogExport is not null) _dialogExport.Disabled = entry?.List is null;
        if (_dialogDelete is not null) _dialogDelete.Disabled = entry is null;
        if (_dialogRemoveEntry is not null)
            _dialogRemoveEntry.Disabled = entry?.List is null || _dialogEntries is null || _dialogEntries.GetSelectedItems().Length == 0;
    }

    /// <summary>After a list changed on disk: the window, the selector and, through <see cref="SaveList"/>, the draft.</summary>
    private void AfterListChange(string? select, string status, bool warning = false)
    {
        if (select is not null) _dialogSelected = select;
        RefreshListDialog();
        SyncListChoice();
        DialogStatus(status, warning);
    }

    // ---------------------------------------------------------------- changing

    private void CreateList()
    {
        if (!ListDialogOpen || ListStore is null || !CanAcceptDeckFileCallback()) return;
        try
        {
            var saved = ListStore.Save(GameKey, new DeckCardList { Name = UiLocalization.Text("deck_lists.default_name") });
            RestoreListForContext();
            AfterListChange(saved.Path, UiLocalization.Text("deck_lists.created", saved.Name));
            _dialogName?.GrabFocus(); _dialogName?.SelectAll();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            DialogStatus(UiLocalization.Text("deck_lists.save_failed", ex.Message), true);
        }
    }

    private void RenameSelectedList()
    {
        if (!ListDialogOpen || _dialogName is null || ListDialogEntry() is not { List: { } list } entry || !CanAcceptDeckFileCallback()) return;
        var name = string.Join(' ', _dialogName.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (name.Length == 0 || name == list.Name)
        {
            if (!_dialogName.HasFocus()) _dialogName.Text = list.Name;
            return;
        }
        var saved = SaveList(entry, list with { Name = name });
        AfterListChange(entry.Path, saved ? UiLocalization.Text("deck_lists.renamed", name) : _status.Text, !saved);
    }

    private void RemoveSelectedEntry()
    {
        if (!ListDialogOpen || _dialogEntries is null || ListDialogEntry() is not { List: { } list } entry || !CanAcceptDeckFileCallback()) return;
        var selected = _dialogEntries.GetSelectedItems();
        if (selected.Length == 0) return;
        var key = _dialogEntries.GetItemMetadata(selected[0]).AsString();
        var saved = SaveList(entry, list.Without(key));
        AfterListChange(entry.Path, saved ? UiLocalization.Text("deck_lists.level.removed", key) : _status.Text, !saved);
    }

    private void AskDeleteSelectedList()
    {
        if (!ListDialogOpen || ListDialogEntry() is not { } entry) return;
        var window = _listDialog!;
        var confirmation = new ConfirmationDialog
        {
            Name = "ConfirmDeckListDelete", Title = "deck_lists.delete_title", Exclusive = true, DialogAutowrap = true,
            DialogText = UiLocalization.Text("deck_lists.delete_text", entry.Name),
        };
        window.AddChild(confirmation);
        var done = false;
        confirmation.Confirmed += () =>
        {
            if (done) return;
            done = true;
            if (GodotObject.IsInstanceValid(confirmation)) confirmation.QueueFree();
            if (ReferenceEquals(_listDialog, window)) DeleteList(entry);
        };
        confirmation.Canceled += () =>
        {
            if (done) return;
            done = true;
            if (GodotObject.IsInstanceValid(confirmation)) confirmation.QueueFree();
        };
        confirmation.GetOkButton().Text = "deck_lists.delete_confirm";
        confirmation.GetCancelButton().Text = "common.cancel";
        confirmation.PopupCentered(new Vector2I(540, 190));
        // Deleting is not the answer a stray Enter gives.
        confirmation.GetCancelButton().GrabFocus();
    }

    private void DeleteList(DeckCardListStore.Entry entry)
    {
        if (!ListDialogOpen || ListStore is null || !CanAcceptDeckFileCallback()) return;
        try { ListStore.Delete(entry); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            DialogStatus(UiLocalization.Text("deck_lists.save_failed", ex.Message), true);
            return;
        }
        _dialogSelected = null;
        // A draft that was built by this list goes back to the format alone, and the workshop's status says so.
        RestoreListForContext();
        AfterListChange(null, UiLocalization.Text("deck_lists.deleted", entry.Name));
    }

    // ---------------------------------------------------------------- files

    private void ChooseListFile(bool save)
    {
        if (!ListDialogOpen || !CanAcceptDeckFileCallback()) return;
        var entry = ListDialogEntry();
        if (save && entry?.List is null) return;
        var window = _listDialog!;
        var chooser = new FileDialog
        {
            FileMode = save ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = true,
            Title = save ? "deck_lists.export_title" : "deck_lists.import_title",
            Filters = save ? new[] { "*.json;JSON" } : new[] { "*.json, *.conf, *.txt;JSON, lflist.conf" },
        };
        if (save) chooser.CurrentFile = DeckFileNames.Stem(entry!.Name, "list") + ".json";
        window.AddChild(chooser);
        var done = false;
        chooser.FileSelected += path =>
        {
            if (done) return;
            done = true;
            if (GodotObject.IsInstanceValid(chooser)) chooser.QueueFree();
            if (!ReferenceEquals(_listDialog, window) || !ListDialogOpen) return;
            if (save) ExportListFile(path); else _ = ImportListFileAsync(path);
        };
        chooser.Canceled += () =>
        {
            if (done) return;
            done = true;
            if (GodotObject.IsInstanceValid(chooser)) chooser.QueueFree();
        };
        chooser.PopupCentered(new Vector2I(900, 620));
    }

    /// <summary>Writes the selected list to a path the player chose, in the shape it is kept in.</summary>
    private void ExportListFile(string path)
    {
        if (!ListDialogOpen || ListDialogEntry() is not { List: { } list }) return;
        try
        {
            DeckFileWriter.Write(path, list.ToJson());
            DialogStatus(UiLocalization.Text("deck_lists.exported", path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            DialogStatus(UiLocalization.Text("deck_lists.export_failed", ex.Message), true);
        }
    }

    /// <summary>Reads a chosen file off the scene thread and imports what it holds.</summary>
    private async Task ImportListFileAsync(string path)
    {
        if (!ListDialogOpen || ListStore is null || !CanAcceptDeckFileCallback()) return;
        _listFileRead?.Cancel();
        var read = new CancellationTokenSource();
        _listFileRead = read;
        var window = _listDialog;
        var game = GameKey;
        bool Current() => CanAcceptDeckFileCallback() && ReferenceEquals(_listFileRead, read)
            && ReferenceEquals(_listDialog, window) && ListDialogOpen && GameKey == game;
        DialogStatus(UiLocalization.Text("deck_import.status.reading"));
        try
        {
            var text = await DeckTextFileReader.ReadAsync(path, DeckCardListStore.MaxFileBytes, read.Token)
                .WaitAsync(DeckFileReadTimeout, read.Token);
            if (Current()) ImportListText(text, Path.GetFileName(path));
        }
        catch (OperationCanceledException) when (read.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (Current())
                DialogStatus(ex is InvalidDataException ? UiLocalization.Text("deck_lists.too_large")
                    : ex is TimeoutException ? UiLocalization.Text("deck_import.status.read_timeout")
                    : UiLocalization.Text("deck_lists.import_failed", ex.Message), true);
        }
        finally
        {
            read.Cancel();
            if (ReferenceEquals(_listFileRead, read)) _listFileRead = null;
            read.Dispose();
        }
    }

    /// <summary>
    /// Imports the lists of a text: one JSON list in the rules module's shape, or every section of a simulator
    /// <c>lflist.conf</c>. Keys are rewritten to the printed names this catalogue knows; what does not resolve
    /// is kept and counted.
    /// </summary>
    private void ImportListText(string text, string fileName)
    {
        if (!ListDialogOpen || ListStore is null || !CanAcceptDeckFileCallback()) return;
        IReadOnlyList<DeckCardList> lists;
        var skipped = 0;
        try
        {
            if (text.AsSpan().TrimStart().StartsWith("{"))
                lists = new[] { DeckCardList.FromJson(text) };
            else if (!ListLevels.Contains(2))
            {
                DialogStatus(UiLocalization.Text("deck_lists.import_not_json"), true);
                return;
            }
            else
            {
                var import = DeckCardList.FromLflist(text, Path.GetFileNameWithoutExtension(fileName));
                lists = import.Lists; skipped = import.SkippedLines;
            }
        }
        catch (InvalidDataException ex)
        {
            DialogStatus(UiLocalization.Text("deck_lists.import_failed", ex.Message), true);
            return;
        }
        if (lists.Count == 0)
        {
            DialogStatus(UiLocalization.Text("deck_lists.import_empty"), true);
            return;
        }
        var unresolved = 0; var saved = 0;
        string? first = null, failure = null;
        try
        {
            foreach (var list in lists.Take(MaxImportedLists))
            {
                var (canonical, missing) = list.Canonical(key => _source.Find(key));
                var path = ListStore.Save(GameKey, canonical).Path;
                first ??= path;
                unresolved += missing.Count;
                saved++;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            failure = UiLocalization.Text("deck_lists.save_failed", ex.Message);
        }
        RestoreListForContext();
        // A list that was written is shown even when a later one of the same file could not be.
        AfterListChange(first, failure ?? UiLocalization.Text("deck_lists.imported", saved, unresolved, skipped),
            failure is not null || unresolved > 0 || skipped > 0);
    }
}
