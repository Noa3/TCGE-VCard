// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The workshop's dealings with other tools: reading their deck lists, and writing a deck for them.
/// </summary>
/// <remarks>
/// <para>
/// <b>Reading is a second look, never the first.</b> A file or a clipboard text goes to the workshop's own reader
/// as before. Only when that refuses it may a game read the text as another tool's list
/// (<see cref="ReadOtherToolsList"/>), and what that gives is loaded through the same reader again. So nothing that
/// loads today loads differently, and what a deck may hold is still decided in one place. The second look
/// belongs to the players' arrangement (<see cref="Modern"/>).
/// </para>
/// <para>
/// <b>Writing is beside saving.</b> Save, My decks and the upload to a room keep the application's own deck text.
/// Export offers what the open game's deck can be written as (<see cref="AddOtherToolExports"/>), and says how many
/// cards it could not write.
/// </para>
/// </remarks>
public partial class DeckBuilderScreen
{
    private const int ExportDeckText = 3;

    /// <summary>Written only on the player's explicit export action.</summary>
    public Action<string> ClipboardTextWriter { get; set; } = DisplayServer.ClipboardSet;

    /// <summary>A game's reader of other tools' lists: sets <paramref name="deck"/> when the text is one.</summary>
    /// <param name="fileName">The file the text was read from, or empty for the clipboard.</param>
    /// <param name="note">What the list held that the deck does not.</param>
    /// <param name="refusal">Why the list could not be loaded although it was read; null when it is no list at all.</param>
    partial void ReadOtherToolsList(string text, string fileName, ref DeckBuilder? deck, ref string? note, ref string? refusal);

    /// <summary>The file types of other tools the game reads, added to the chooser of Load.</summary>
    partial void AddOtherToolFilters(List<string> filters);

    /// <summary>The export entries for other tools that the open game offers.</summary>
    partial void AddOtherToolExports(PopupMenu menu);

    /// <summary>Exports for another tool (any kind other than the workshop's own deck text).</summary>
    partial void ExportForOtherTool(int kind);

    /// <summary>The deck of a text the workshop's own reader refused, where a game reads it as another tool's list.</summary>
    private DeckBuilder? ReadAnotherToolsList(string text, string fileName, out string? note, out string? refusal)
    {
        DeckBuilder? deck = null; string? said = null, refused = null;
        ReadOtherToolsList(text, fileName, ref deck, ref said, ref refused);
        note = said; refusal = refused;
        return deck;
    }

    /// <summary>What the file chooser of Load offers: deck texts, and in the players' arrangement the other tools' own files.</summary>
    private string[] DeckFileFilters()
    {
        var filters = new List<string> { "*.txt;Deckliste;text/plain", "*.text;Deckliste;text/plain", "*.deck;Deckliste;text/plain" };
        if (Modern) AddOtherToolFilters(filters);
        return filters.ToArray();
    }

    /// <summary>The most the feedback box grows to for a status that says what a load left out.</summary>
    private const float FeedbackAtMost = 260;

    /// <summary>
    /// Shows the status whole. The status stands below the deck's open points in a box that follows its content
    /// up to five lines or so; what a load left out can be more than that. So the box is scrolled to the status
    /// and grows to it, up to a height that leaves the deck its rows. The handler the box always had puts it
    /// back: its height is set from its content again whenever that content changes its height.
    /// </summary>
    private async Task BringStatusIntoViewAsync()
    {
        // The tree owns the awaiter; two frames let the new texts be laid out.
        var tree = GetTree();
        for (var frame = 0; frame < 2; frame++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree() || !GodotObject.IsInstanceValid(_status)
            || _status.GetParent()?.GetParent() is not ScrollContainer box)
            return;
        var whole = Math.Min(_status.Size.Y + 8, FeedbackAtMost);
        if (whole > box.CustomMinimumSize.Y) box.CustomMinimumSize = new Vector2(0, whole);
        for (var frame = 0; frame < 2; frame++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree() || !GodotObject.IsInstanceValid(_status) || !GodotObject.IsInstanceValid(box)) return;
        box.ScrollVertical = (int)_status.Position.Y;
    }

    // ---------------------------------------------------------------- export

    private MenuButton BuildExportButton()
    {
        var button = new MenuButton
        {
            Name = "DeckExport", Text = "deck_export.open", TooltipText = "deck_export.help", Flat = false,
            CustomMinimumSize = new Vector2(0, 42), MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        FrontendStyle.StyleQuiet(button);
        var menu = button.GetPopup();
        menu.Name = "DeckExportMenu";
        // What is offered follows the game that is open at the moment the menu opens.
        menu.AboutToPopup += () =>
        {
            menu.Clear();
            // No other tool reads VCard decks: the export is the workshop's own deck text, which a room and the
            // workshop's own import read back card for card.
            if (VCardSource is not null) { menu.AddItem("deck_vcard.export_copy", ExportDeckText); return; }
            AddOtherToolExports(menu);
        };
        menu.IdPressed += id => { if (CanUseWorkshopFileButton(button)) Export((int)id); };
        return button;
    }

    private void Export(int kind)
    {
        if (!CanAcceptDeckFileCallback() || _closeConfirmation is not null || _loadConfirmation is not null) return;
        if (_builder.Size == 0 && _builder.Leader is null)
        {
            SetzeStatus(UiLocalization.Text("deck_export.empty"), true);
            return;
        }
        if (kind == ExportDeckText)
        {
            try { ClipboardTextWriter(_builder.ToDeckFile()); }
            catch (Exception)
            {
                SetzeStatus(UiLocalization.Text("deck_export.clipboard_failed"), true);
                return;
            }
            SetzeStatus(UiLocalization.Text("deck_vcard.export_copied", _builder.Size));
            return;
        }
        ExportForOtherTool(kind);
    }
}
