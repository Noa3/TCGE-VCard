// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Platform;
using TCGEngine.Client.Presentation;

namespace TCGEngine.Client;

/// <summary>
/// Android: the deck folder the player grants once.
/// </summary>
/// <remarks>
/// <para>
/// At start the app checks the folder it was given before. When the permission is still held and the folder is
/// still there, nothing is shown. Otherwise one dialog explains that decks need a folder and opens Android's own
/// folder picker; the folder chosen there is the only one the app may read and write (see
/// <see cref="AndroidDeckFolderStore"/>). "Not now" keeps the decks in the app's private storage, as on every
/// earlier start, and the question comes back on the next start.
/// </para>
/// <para>
/// Desktop builds and scripted <c>--visual-check</c> runs never get here: their deck folder stays
/// <c>user://decks</c> exactly as before.
/// </para>
/// </remarks>
public partial class App
{
    private Window? _deckFolderWindow;
    private bool _deckFolderPicking;

    private static bool UsesAndroidDeckFolder => OS.HasFeature("android") && !IsVisualCheck;

    /// <summary>The library the workshop opens: the granted Android folder when there is one, the app's own otherwise.</summary>
    private static DeckLibrary WorkshopLibrary() =>
        UsesAndroidDeckFolder && AndroidDeckFolderSetting.Current is { } store
            ? new DeckLibrary(store)
            : new DeckLibrary(WorkshopPath("decks"));

    private void CheckAndroidDeckFolderAtStart()
    {
        if (!UsesAndroidDeckFolder || _closing) return;
        var saved = AndroidDeckFolderSetting.Load();
        if (saved is not null && AndroidSaf.IsUsableTree(saved))
        {
            AndroidDeckFolderSetting.Current = new AndroidDeckFolderStore(saved);
            GD.Print("[DeckFolder] Using the granted folder.");
            return;
        }
        ShowDeckFolderPrompt(lost: saved is not null);
    }

    /// <summary>The dialog that asks for a deck folder. Also opened from the workshop's deck list to change it.</summary>
    private void ShowDeckFolderPrompt(bool lost = false)
    {
        if (!UsesAndroidDeckFolder || _closing) return;
        if (_deckFolderWindow is { } existing && IsInstanceValid(existing)) { existing.GrabFocus(); return; }
        var size = new Vector2I(680, 400);
        var (window, body) = FrontendStyle.Dialog("AndroidDeckFolder", "deck_folder.title", size, 12);
        _deckFolderWindow = window;
        AddChild(window);
        DimBehind(window);
        body.AddChild(FrontendStyle.Heading("deck_folder.heading", 26, true));
        body.AddChild(FrontendStyle.Text("deck_folder.description", 16, FrontendStyle.Sage, true));
        if (lost) body.AddChild(FrontendStyle.Text("deck_folder.lost", 15, MatchStyle.Gold, true));
        if (AndroidDeckFolderSetting.Current is { } current)
        {
            var now = FrontendStyle.Text(UiLocalization.Text("deck_folder.current", current.DisplayRoot), 14, MatchStyle.Muted, true);
            now.Name = "AndroidDeckFolderCurrent"; now.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
            body.AddChild(now);
        }
        var status = FrontendStyle.Text("", 14, MatchStyle.Danger, true);
        status.Name = "AndroidDeckFolderStatus"; status.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
        body.AddChild(status);
        body.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        var actions = FrontendStyle.Row(8); body.AddChild(actions);
        var choose = FrontendStyle.Action("deck_folder.choose", true); choose.Name = "AndroidDeckFolderChoose";
        choose.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; choose.CustomMinimumSize = new Vector2(0, 56);
        choose.AddThemeFontSizeOverride("font_size", 19);
        UiActionGlyphs.Apply(choose, UiActionGlyph.Decks);
        actions.AddChild(choose);
        var later = FrontendStyle.Action(AndroidDeckFolderSetting.Current is null ? "deck_folder.later" : "common.cancel");
        later.Name = "AndroidDeckFolderLater"; later.CustomMinimumSize = new Vector2(200, 56); actions.AddChild(later);

        void Close()
        {
            if (ReferenceEquals(_deckFolderWindow, window)) _deckFolderWindow = null;
            if (IsInstanceValid(window)) { window.Hide(); window.QueueFree(); }
        }
        window.CloseRequested += Close;
        later.Pressed += () =>
        {
            Close();
            if (AndroidDeckFolderSetting.Current is null) Zeile(UiLocalization.Text("deck_folder.kept_in_app"), MatchStyle.Muted);
        };
        choose.Pressed += () =>
        {
            if (_deckFolderPicking) return;
            _deckFolderPicking = true;
            status.Text = "";
            var error = DisplayServer.FileDialogShow("", "", "", false, DisplayServer.FileDialogMode.OpenDir, Array.Empty<string>(),
                Callable.From<bool, string[], int>((picked, paths, _) =>
                    Callable.From(() => DeckFolderPicked(window, status, choose, later, picked, paths)).CallDeferred()));
            if (error != Error.Ok)
            {
                _deckFolderPicking = false;
                status.Text = UiLocalization.Text("deck_folder.picker_failed", error.ToString());
            }
        };
        window.PopupCentered(size);
        choose.GrabFocus();
    }

    private void DeckFolderPicked(Window window, Label status, Button choose, Button later, bool picked, string[] paths)
    {
        _deckFolderPicking = false;
        if (_closing || !IsInstanceValid(window) || !IsInstanceValid(status) || !IsInstanceValid(choose) || !IsInstanceValid(later)) return;
        if (!picked || paths.Length == 0 || !paths[0].StartsWith("content://", StringComparison.Ordinal))
        {
            status.Text = UiLocalization.Text("deck_folder.nothing_chosen");
            return;
        }
        var treeUri = paths[0];
        var previous = AndroidDeckFolderSetting.Current;
        try
        {
            // The picker's grant lasts until the app ends; taking it as persistable keeps it across restarts.
            var persisted = AndroidSaf.UpdatePersistedPermission(treeUri, persist: true);
            if (!persisted) GD.PushWarning("[DeckFolder] The persistable permission was not taken.");
            if (!persisted || !AndroidSaf.IsUsableTree(treeUri))
            {
                status.Text = UiLocalization.Text("deck_folder.not_usable");
                return;
            }
            var store = new AndroidDeckFolderStore(treeUri);
            // Decks made before a folder was chosen move along: copied, never overwriting, the originals kept.
            var copied = DeckFolderStores.CopyMissing(new FileSystemDeckFolderStore(WorkshopPath("decks")), store, ".txt");
            AndroidDeckFolderSetting.Save(treeUri);
            AndroidDeckFolderSetting.Current = store;
            if (previous is not null && previous.TreeUri != treeUri)
                AndroidSaf.UpdatePersistedPermission(previous.TreeUri, persist: false);
            _deckBuilder?.ReplaceLibrary(new DeckLibrary(store));
            var done = UiLocalization.Text("deck_folder.chosen", store.DisplayRoot, copied);
            GD.Print("[DeckFolder] Folder chosen; decks copied from the app: " + copied);
            // The dialog stays until the player closes it. Closing an exclusive window from code right after
            // the system picker hands the app back left the screen beneath without input on the Android 15 emulator (cause not traced); a
            // press on the dialog's own button closes it as every other path does, and says what happened.
            if (window.FindChild("AndroidDeckFolderCurrent", true, false) is Control stale) stale.Visible = false;
            status.Text = done;
            status.AddThemeColorOverride("font_color", MatchStyle.Mint);
            choose.Visible = false;
            later.Text = "deck_folder.done";
            later.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            later.GrabFocus();
            Zeile(done, MatchStyle.Mint);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            GD.PushError("Deck folder choice failed: " + ex);
            status.Text = UiLocalization.Text("deck_folder.failed", ex.Message);
        }
    }
}
