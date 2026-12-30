// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    private string _savedDeckText = "";
    private ConfirmationDialog? _closeConfirmation;
    private bool _closing;

    private bool CanAcceptDeckFileCallback() => GodotObject.IsInstanceValid(this)
        && IsInsideTree() && !IsQueuedForDeletion() && !_closing;

    private bool CanUseWorkshopFileButton(Button button) => CanAcceptDeckFileCallback()
        && GodotObject.IsInstanceValid(button) && button.IsInsideTree() && !button.IsQueuedForDeletion()
        && IsAncestorOf(button) && button.IsVisibleInTree() && !button.Disabled;

    private void RequestClose()
    {
        if (_closing || _closeConfirmation is not null) return;
        if (_loadConfirmation is not null)
        {
            SetzeStatus("deck_local.finish_load", true);
            return;
        }
        // Compare the complete existing serializer, including name and leader card, only on demand.
        if (!HasUnsavedDrafts())
        {
            CompleteClose();
            return;
        }
        var confirmation = new ConfirmationDialog
        {
            Name = "ConfirmDeckClose", Title = "deck_local.close_title", Exclusive = true,
            DialogText = OneRuleSet ? "deck_local.close_text_one" : "deck_local.close_text", DialogAutowrap = true,
        };
        _closeConfirmation = confirmation;
        var original = _builder;
        var draftsUnchanged = CaptureDraftConsent(includeInactiveDrafts: true);
        var completed = false;
        AddChild(confirmation);
        bool CompleteCloseConsent()
        {
            if (completed) return false;
            completed = true;
            var current = ReferenceEquals(_closeConfirmation, confirmation);
            if (current) _closeConfirmation = null;
            if (GodotObject.IsInstanceValid(confirmation)) confirmation.QueueFree();
            return current && CanAcceptDeckFileCallback() && ReferenceEquals(_builder, original)
                && _loadConfirmation is null;
        }
        confirmation.Confirmed += () =>
        {
            if (!CompleteCloseConsent()) return;
            if (!draftsUnchanged())
            {
                SetzeStatus(UiLocalization.Text("deck_local.consent_changed"), true);
                return;
            }
            CompleteClose();
        };
        confirmation.Canceled += () =>
        {
            CompleteCloseConsent();
        };
        confirmation.GetOkButton().Text = "deck_local.discard";
        confirmation.GetCancelButton().Text = "deck_local.keep_editing";
        confirmation.PopupCentered(new Vector2I(600, 210));
        // Destructive consent must not be the initial keyboard default.
        confirmation.GetCancelButton().GrabFocus();
    }

    private void CompleteClose()
    {
        if (_closing) return;
        _closing = true;
        // A pending file read must not resurface into a freed screen after the close was consented to.
        _deckFileLoad?.Cancel();
        Geschlossen?.Invoke();
    }

    private void SaveDeckFile(string path)
    {
        // Native file selection can arrive after consent or screen teardown has started.
        if (!CanAcceptDeckFileCallback() || _closeConfirmation is not null || _loadConfirmation is not null) return;
        try
        {
            var text = _builder.ToDeckFile();
            DeckFileWriter.Write(path, text);
            _savedDeckText = text;
            SetzeStatus(UiLocalization.Text("deck_workshop.saved_file", path));
            Gespeichert?.Invoke(path);
        }
        catch (Exception ex)
        {
            SetzeStatus(UiLocalization.Text("deck_workshop.save_file_failed", ex.Message), true);
        }
    }

    /// <summary>Removal is not consent: cancel any pending read so its worker and continuation stop.</summary>
    public override void _ExitTree()
    {
        _deckFileLoad?.Cancel();
        _listFileRead?.Cancel();
        ReleaseModernAssets();
    }
}
