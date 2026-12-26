// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class CardImageDialog
{
    private Label _sourceLabel = null!, _destinationLabel = null!;
    private Label? _storageNote;
    // The folder the library fell back to (supplied path); the note around it is worded in the current language.
    private string? _storageFallback;
    // A phone's application folder is never writable and the player cannot open the other one: nothing to warn about there.
    private bool ShowStorageNote => _storageFallback is not null && !DeviceUi.IsMobile;
    private CardImagePlan? _displayPlan;
    private bool _localizationReady, _showTerminalDock;
    private bool ShowDockStatus => _showTerminalDock || _checkingStart || _run?.IsCancellationRequested == true;
    private string DockStatusText => _run?.IsCancellationRequested == true
        ? UiLocalization.Text("images.dock.cancelling") : _status.Text;
    private string _statusKey = "images.status.not_started";
    private object[] _statusArguments = [];

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _localizationReady && !_exited)
            CallDeferred(nameof(RefreshLanguage));
    }

    private void SetStatus(string key, params object[] arguments)
    {
        _statusKey = key;
        _statusArguments = arguments;
        RenderStatus();
    }

    private void RenderStatus()
    {
        _dockAction.Text = _showTerminalDock ? "images.action.close" : "images.action.stop";
        _status.Text = UiLocalization.Text(_statusKey, _statusArguments);
        _status.TooltipText = _status.Text;
        if (ShowDockStatus)
        {
            _dockStatus.Text = DockStatusText;
            _dockStatus.TooltipText = _status.Text;
        }
    }

    private void RefreshPlanText()
    {
        var plan = _displayPlan ?? _plan;
        if (plan is null)
        {
            _summary.Text = _preparing ? UiLocalization.Text("images.status.preparing") : string.Empty;
            _have.Text = string.Empty;
            return;
        }
        _summary.Text = plan.Requests == 0
            ? plan.Have == plan.Wanted ? UiLocalization.Text("images.summary.all", plan.Wanted) : UiLocalization.Text("images.summary.not_offered")
            : plan.Requests == 1 ? UiLocalization.Text("images.summary.missing_one") : UiLocalization.Text("images.summary.missing_many", plan.Requests);
        _have.Text = UiLocalization.Text("images.summary.have", plan.Have);
    }

    private void RefreshLanguage()
    {
        if (!_localizationReady || !CanInteract) return;
        // Refresh only existing labels: do not rebuild controls, replan, or touch the worker/token.
        _sourceLabel.Visible = _plan is not null;
        // Named from the provider chain in the current language, not from the plan's joined English provider name.
        _sourceLabel.Text = _plan is null ? string.Empty
            : UiLocalization.Text("images.provider", CardImageSourceNames.Describe(_provider, UiLocalization.Text));
        _sourceLabel.TooltipText = _sourceLabel.Text;
        _destinationLabel.Visible = _store is not null;
        _destinationLabel.Text = _store is null ? string.Empty : UiLocalization.Text("images.destination", _store.Root);
        _destinationLabel.TooltipText = _destinationLabel.Text;
        if (_storageNote is not null)
        {
            _storageNote.Visible = ShowStorageNote;
            _storageNote.Text = _storageFallback is null ? string.Empty
                : UiLocalization.Text("images.storage_note", UiLocalization.Text("images.storage_fallback", _storageFallback));
            _storageNote.TooltipText = _storageNote.Text;
        }
        RefreshPlanText();
        RenderStatus();
        UpdateCounts();
    }
}
