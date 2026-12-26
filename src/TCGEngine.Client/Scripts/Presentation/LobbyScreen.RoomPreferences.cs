// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class LobbyScreen
{
    // Ordinary visual fixtures must not read or overwrite the user's saved room options.
    internal string? RoomPreferencesPath { get; init; } =
        OS.GetCmdlineUserArgs().Contains("--visual-check") ? null : "user://room-creation.cfg";

    private string _preferencesGame = "";
    private bool _restoringRoomPreferences, _roomPreferencesDirty, _roomPreferencesSaveQueued;
    private Label _preferencesNotice = null!;
    private Error _roomPreferencesError = Error.Ok;
    private bool _roomPreferencesReadFailed;
    private bool _roomPreferencesConflict;
    private readonly Dictionary<string, (RoomCreationPreferences Options, Error Error)> _failedRoomPreferences = new(StringComparer.Ordinal);

    private void InitializeRoomPreferences(VBoxContainer fields)
    {
        _preferencesNotice = FrontendStyle.Text("", 14, MatchStyle.Muted, true);
        _preferencesNotice.Name = "RoomPreferencesNotice"; fields.AddChild(_preferencesNotice);
        InitializeRoomPreferencesRecovery(fields);
        RefreshRoomPreferencesNotice();
        _roomName.TextChanged += _ => QueueRoomPreferencesSave();
        foreach (var choice in new[] { _format, _seats, _clock, _mulligan })
            choice.ItemSelected += _ => QueueRoomPreferencesSave();
        _private.Toggled += _ => QueueRoomPreferencesSave();
        _openingHandAssist.Toggled += _ => QueueRoomPreferencesSave();
        _game.ItemSelected += _ =>
        {
            _roomPreferencesConflict = false; // A new explicit selection resumes ordinary local saving.
            ApplyRoomCreationPreferences();
            // A discrete format choice must not remain behind the typing debounce.
            SaveRoomCreationPreferences(force: true);
        };
    }

    private void ApplyRoomCreationPreferences()
    {
        if (RoomPreferencesPath is null || _game.ItemCount == 0) return;
        if (_preferencesGame.Length == 0)
        {
            var saved = RoomCreationPreferences.LastFormat(RoomPreferencesPath);
            if (Enumerable.Range(0, _game.ItemCount).Any(i => _game.GetItemMetadata(i).AsString() == saved)) SelectId(_game, saved);
        }
        var format = SelectedId(_game);
        if (format == _preferencesGame) return; // Repeated server lists must not overwrite an edited draft.
        CancelRoomPreferencesRecovery();
        SaveRoomCreationPreferences();
        _preferencesGame = format;
        var savedOptions = RoomCreationPreferences.Load(RoomPreferencesPath, format, out var error);
        var hasUnsavedDraft = _failedRoomPreferences.TryGetValue(format, out var retained);
        if (hasUnsavedDraft) { savedOptions = retained.Options; error = retained.Error; }
        _roomPreferencesDirty = hasUnsavedDraft;
        _restoringRoomPreferences = true;
        try
        {
            _roomName.Text = savedOptions.Name;
            SelectId(_format, savedOptions.Arrangement); SelectId(_mulligan, savedOptions.Mulligan);
            SelectNumber(_seats, savedOptions.Seats); SelectNumber(_clock, savedOptions.TurnLimit);
            _private.SetPressedNoSignal(savedOptions.Private);
            _openingHandAssist.SetPressedNoSignal(savedOptions.OpeningHandAssist);
            _password.Text = ""; // Never transfer a secret to another game or restore one from disk.
            RefreshMulliganChoice();
            RefreshOpeningHandAssistChoice();
        }
        finally { _restoringRoomPreferences = false; }
        _roomPreferencesError = error == Error.FileNotFound ? Error.Ok : error;
        _roomPreferencesReadFailed = !hasUnsavedDraft && _roomPreferencesError != Error.Ok;
        RefreshRoomPreferencesNotice();
    }

    private static void SelectNumber(OptionButton choice, int value)
    {
        for (var i = 0; i < choice.ItemCount; i++)
            if (choice.GetItemMetadata(i).AsInt32() == value) { choice.Select(i); return; }
    }

    private async void QueueRoomPreferencesSave()
    {
        if (_restoringRoomPreferences || RoomPreferencesPath is null || _preferencesGame.Length == 0
            || !IsInsideTree() || IsQueuedForDeletion()) return;
        _roomPreferencesConflict = false;
        _roomPreferencesDirty = true;
        if (_roomPreferencesSaveQueued) return;
        _roomPreferencesSaveQueued = true;
        var tree = GetTree();
        await tree.ToSignal(tree.CreateTimer(.35), SceneTreeTimer.SignalName.Timeout);
        _roomPreferencesSaveQueued = false;
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion()) return;
        SaveRoomCreationPreferences();
    }

    private void SaveRoomCreationPreferences(bool force = false, bool recover = false)
    {
        if (_roomPreferencesConflict && !force && !recover) return;
        if (force && !recover) _roomPreferencesConflict = false;
        if (RoomPreferencesPath is null || _preferencesGame.Length == 0
            || (!_roomPreferencesDirty && !force && _failedRoomPreferences.Count == 0)) return;
        var options = new RoomCreationPreferences
        {
            Name = _roomName.Text, Arrangement = SelectedId(_format), Mulligan = SelectedId(_mulligan),
            Seats = _seats.GetItemMetadata(_seats.Selected).AsInt32(),
            TurnLimit = _clock.GetItemMetadata(_clock.Selected).AsInt32(), Private = _private.ButtonPressed,
            OpeningHandAssist = _openingHandAssist.ButtonPressed,
        };
        if (recover)
        {
            _roomPreferencesError = options.Recover(RoomPreferencesPath, _preferencesGame, out var backup);
            if (backup is not null) _preferencesBackup = Path.GetFileName(backup);
            if (_roomPreferencesError != Error.Ok)
            {
                if (_roomPreferencesError == Error.AlreadyInUse)
                {
                    // Freeze existing timers and cached failures too, not only this recovery attempt.
                    _roomPreferencesConflict = true;
                    _failedRoomPreferences[_preferencesGame] = (options, _roomPreferencesError);
                }
                // A rejected recovery is not a new edit to enqueue for an implicit later save.
                _roomPreferencesReadFailed = false;
                RefreshRoomPreferencesNotice();
                return;
            }
        }
        else _roomPreferencesError = options.Save(RoomPreferencesPath, _preferencesGame);
        _roomPreferencesReadFailed = false;
        if (_roomPreferencesError == Error.Ok)
        {
            _roomPreferencesDirty = false;
            _failedRoomPreferences.Remove(_preferencesGame);
            foreach (var (format, draft) in _failedRoomPreferences.ToArray())
            {
                var error = draft.Options.Save(RoomPreferencesPath, format, rememberSelection: false);
                if (error == Error.Ok) _failedRoomPreferences.Remove(format);
                else
                {
                    _failedRoomPreferences[format] = (draft.Options, error);
                    _roomPreferencesError = error;
                }
            }
        }
        else
        {
            // Retain only non-secret options until a later successful save; switching formats must not discard them.
            _failedRoomPreferences[_preferencesGame] = (options, _roomPreferencesError);
        }
        RefreshRoomPreferencesNotice();
    }

    private void RefreshRoomPreferencesNotice()
    {
        if (_preferencesNotice is null || !IsInstanceValid(_preferencesNotice)) return;
        _preferencesNotice.Visible = RoomPreferencesPath is not null;
        _preferencesNotice.Text = _roomPreferencesConflict ? UiLocalization.Text("lobby.preferences.conflict")
            : _roomPreferencesError == Error.Ok ? UiLocalization.Text("lobby.preferences.local")
            : UiLocalization.Text(_roomPreferencesReadFailed ? "lobby.preferences.load_failed" : "lobby.preferences.save_failed", _roomPreferencesError);
        _preferencesNotice.Modulate = _roomPreferencesError == Error.Ok ? Colors.White : MatchStyle.Danger;
        if (_preferencesBackup is not null)
            _preferencesNotice.Text += "\n" + UiLocalization.Text("lobby.preferences.backup", _preferencesBackup);
        RefreshRoomPreferencesRecovery();
    }
}
