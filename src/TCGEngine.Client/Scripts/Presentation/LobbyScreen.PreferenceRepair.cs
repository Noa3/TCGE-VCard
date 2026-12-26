// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class LobbyScreen
{
    private Button _repairPreferences = null!;
    private ConfirmationDialog _repairPreferencesDialog = null!;
    private bool _repairPreferencesArmed;
    private string? _preferencesBackup;

    private void InitializeRoomPreferencesRecovery(VBoxContainer fields)
    {
        _repairPreferences = MatchStyle.Button("lobby.preferences.repair");
        _repairPreferences.Name = "RepairRoomPreferences"; fields.AddChild(_repairPreferences);
        _repairPreferencesDialog = new ConfirmationDialog
        {
            Name = "RepairRoomPreferencesDialog", Exclusive = true, DialogHideOnOk = false, DialogAutowrap = true
        };
        AddChild(_repairPreferencesDialog);
        _repairPreferences.Pressed += () =>
        {
            if (!CanUseLobbyButton(_repairPreferences) || _pending is not null || _preferencesGame.Length == 0
                || RoomPreferencesPath is null || _roomPreferencesError == Error.Ok) return;
            _repairPreferencesArmed = true;
            _repairPreferencesDialog.PopupCentered(new Vector2I(540, 250));
        };
        _repairPreferencesDialog.Canceled += CancelRoomPreferencesRecovery;
        _repairPreferencesDialog.VisibilityChanged += () =>
        {
            if (!_repairPreferencesDialog.Visible) _repairPreferencesArmed = false;
        };
        _repairPreferencesDialog.Confirmed += () =>
        {
            if (!_repairPreferencesArmed || _repairPreferencesDialog.IsQueuedForDeletion() || !_repairPreferencesDialog.Visible || _pending is not null
                || !CanUseLobbyButton(_repairPreferences) || !CanUseLobbyButton(_repairPreferencesDialog.GetOkButton())) return;
            CancelRoomPreferencesRecovery();
            SaveRoomCreationPreferences(force: true, recover: true);
        };
    }

    private void CancelRoomPreferencesRecovery()
    {
        _repairPreferencesArmed = false;
        if (_repairPreferencesDialog is not null && IsInstanceValid(_repairPreferencesDialog)) _repairPreferencesDialog.Hide();
    }

    private void RefreshRoomPreferencesRecovery()
    {
        if (_repairPreferences is null || !IsInstanceValid(_repairPreferences)) return;
        _repairPreferences.Text = UiLocalization.Text("lobby.preferences.repair");
        _repairPreferences.Visible = RoomPreferencesPath is not null && _roomPreferencesError != Error.Ok && !_roomPreferencesConflict;
        _repairPreferences.Disabled = _pending is not null || _preferencesGame.Length == 0;
        _repairPreferencesDialog.Title = UiLocalization.Text("lobby.preferences.repair_title");
        _repairPreferencesDialog.DialogText = UiLocalization.Text("lobby.preferences.repair_confirm");
        _repairPreferencesDialog.OkButtonText = UiLocalization.Text("lobby.preferences.repair_accept");
        _repairPreferencesDialog.CancelButtonText = UiLocalization.Text("lobby.preferences.repair_cancel");
        if (!_repairPreferences.Visible || _repairPreferences.Disabled) CancelRoomPreferencesRecovery();
    }
}
