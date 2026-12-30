// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Server;

namespace TCGEngine.Client;

/// <summary>
/// Wires the deck import dialog to the connection.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a separate file.</b> <c>App.cs</c> is large and shared, and this is one self-contained
/// concern: show a dialog, send a message when it asks, show what came back. It follows
/// <c>App.CardBacks.cs</c>, which does the same for card backs.
/// </para>
/// <para>
/// <b>The round trip.</b> <c>ImportDeckMessage</c> carries the deck text; the server parses it
/// through the same loader a startup file goes through and answers <c>DeckImportedMessage</c>.
/// On success the room's deck list is refreshed by the server itself, so the new deck turns up
/// in the room's deck chooser without this file knowing anything about that list.
/// </para>
/// </remarks>
public partial class App
{
    private DeckImportDialog? _deckImport;
    private const ulong DeckImportReplyTimeoutMsec = 30000;
    private sealed record PendingDeckImport(string RequestId, DeckImportDialog Dialog, string LobbyId, ulong StartedMsec);
    private PendingDeckImport? _pendingDeckImport;
    private event Action<DeckImportDialog>? DeckImportReplyDiscarded;

    private void CheckDeckImportReplyTimeout()
    {
        var pending = _pendingDeckImport;
        if (_closing || pending is null || Time.GetTicksMsec() - pending.StartedMsec < DeckImportReplyTimeoutMsec) return;
        if (ReferenceEquals(pending.Dialog, _deckImport) && IsLiveDeckImport(pending.Dialog)
            && pending.LobbyId == _model.Room.LobbyId && pending.Dialog.LobbyId == pending.LobbyId)
            _ = RefreshTimedOutImportOffersAsync();
        // A local deadline cannot undo delivery. Retire only this request and never resend it.
        DeckImportAbgelehnt(pending.RequestId,
            UiLocalization.Text("deck_import.timeout"));
    }

    private static bool IsLiveDeckImport(DeckImportDialog? dialog) => dialog is not null
        && GodotObject.IsInstanceValid(dialog) && dialog.IsInsideTree() && !dialog.IsQueuedForDeletion();

    private DeckImportDialog? TakeDeckImportReply(string requestId)
    {
        var pending = _pendingDeckImport;
        if (pending is null || !string.Equals(pending.RequestId, requestId, StringComparison.Ordinal)) return null;
        // Consume before notifying listeners: duplicate or opposite replies cannot complete it again.
        _pendingDeckImport = null;
        if (ReferenceEquals(pending.Dialog, _deckImport) && IsLiveDeckImport(pending.Dialog)
            && pending.LobbyId == _model.Room.LobbyId && pending.Dialog.LobbyId == pending.LobbyId)
            return pending.Dialog;
        // Do not deliver an obsolete result into the dialog, but release its originating workshop.
        DeckImportReplyDiscarded?.Invoke(pending.Dialog);
        return null;
    }

    /// <summary>Opens the deck import dialog, or brings the open one to the front.</summary>
    public void ShowDeckImportDialog()
        => ShowDeckImportDialogFor(null);

    private void ShowBotDeckImportDialog(int seat)
    {
        var room = _model.Room;
        if (room.Started || room.HostSessionId != _model.SessionId || !room.Seats.Any(s => s.Index == seat && s.Occupied && s.IsBot)) return;
        ShowDeckImportDialogFor(seat);
    }

    private void ShowDeckImportDialogFor(int? targetSeat)
    {
        if (IsLiveDeckImport(_deckImport))
        {
            _deckImport!.Visible = true;
            if (!_deckImport.TrySetTargetSeat(targetSeat))
                _status.Text = UiLocalization.Text("deck_import.target_locked");

            return;
        }

        _deckImport = OpenDeckImport();
        _deckImport.TrySetTargetSeat(targetSeat);
    }

    // Deck-builder and demo handoffs use the same owned dialog and signal gate as file imports.
    private void SendeDeckImport(string name, string text, DeckBuilderScreen? workshop = null)
    {
        ShowDeckImportDialog();
        if (_deckImport is not { } dialog || dialog.TargetSeat is not null || dialog.IsBusy
            || ReferenceEquals(_pendingDeckImport?.Dialog, dialog)) return;
        var completed = false;
        void Finish(bool ok, string message)
        {
            if (completed) return;
            completed = true;
            DeckImportReplyDiscarded -= Discarded;
            if (GodotObject.IsInstanceValid(dialog))
            {
                dialog.ImportAnswered -= Finish;
                dialog.TreeExiting -= Retired;
            }
            // The original editor owns this feedback, never a replacement opened later.
            if (workshop is not null && GodotObject.IsInstanceValid(workshop))
                workshop.CompleteRoomUpload(ok, message);
            // The dialog only carried the workshop's deck to the room; once the room has it, the editor's own feedback
            // says so and the dialog would stay behind over the room. A refusal keeps it open with the text to correct.
            if (ok && workshop is not null && IsLiveDeckImport(dialog) && !dialog.IsBusy)
                dialog.QueueFree();
        }
        void Retired() => Finish(false, UiLocalization.Text("deck_workshop.upload_unknown"));
        void Discarded(DeckImportDialog owner)
        {
            if (ReferenceEquals(owner, dialog)) Retired();
        }
        if (workshop is not null)
        {
            workshop.BeginRoomUpload();
            dialog.ImportAnswered += Finish;
            dialog.TreeExiting += Retired;
            DeckImportReplyDiscarded += Discarded;
        }
        try
        {
            dialog.SetDeck(name, text);
            dialog.Submit();
            if (workshop is not null && !dialog.IsBusy)
                Finish(false, UiLocalization.Text("deck_workshop.upload_not_started"));
        }
        catch
        {
            Finish(false, UiLocalization.Text("deck_workshop.upload_unknown"));
            throw;
        }
    }

    /// <summary>Sends an import only for its still-current owning dialog.</summary>
    private async void SendeDeckImport(DeckImportDialog dialog, string name, string text)
    {
        if (!ReferenceEquals(dialog, _deckImport) || !IsLiveDeckImport(dialog)
            || ReferenceEquals(_pendingDeckImport?.Dialog, dialog))
            return;

        var lobbyId = _model.Room.LobbyId;

        if (string.IsNullOrWhiteSpace(lobbyId))
        {
            dialog.Antworte(false, UiLocalization.Text("deck_import.no_room"));

            return;
        }

        // Imports need a correlated terminal answer even when no server reply can arrive.
        if (dialog.LobbyId != lobbyId)
        {
            dialog.Antworte(false, UiLocalization.Text("deck_import.room_changed"));
            return;
        }
        if (dialog.TargetSeat is { } botSeat && (_model.Room.HostSessionId != _model.SessionId
            || !_model.Room.Seats.Any(s => s.Index == botSeat && s.Occupied && s.IsBot)))
        {
            dialog.Antworte(false, UiLocalization.Text("deck_import.bot_seat_invalid"));
            return;
        }
        var connection = _connection;
        if (connection is null || !connection.IsConnected)
        {
            dialog.Antworte(false, UiLocalization.Text("deck_import.not_connected"));
            return;
        }

        // The room compares a deck's format line with its own; a deck for a format that takes the same decks goes in under the room's.
        text = DeckFormatLine.ForRoom(text, _model.Room.GameFormat);
        var request = new ImportDeckMessage
        {
            RequestId = "deck-" + NewId(),
            Name = name,
            Text = text,
            LobbyId = lobbyId,
            TargetSeat = dialog.TargetSeat,
        };
        // An older HTTP inventory snapshot must not overwrite a newer import's socket update.
        _deckOfferRefreshVersion++;
        _pendingDeckImport = new PendingDeckImport(request.RequestId, dialog, lobbyId, Time.GetTicksMsec());
        RememberImportText(request.RequestId, text);
        try
        {
            if (IsVisualCheck) VisualCommandStarted?.Invoke(request);
            await connection.SendAsync(request).ConfigureAwait(true);
        }
        catch (Exception)
        {
            // Delivery may have happened before a transport failure. Never retry implicitly.
            if (GodotObject.IsInstanceValid(this) && IsInsideTree() && !_closing)
                DeckImportAbgelehnt(request.RequestId,
                    UiLocalization.Text("deck_import.transfer_failed"));
        }

        // The answer arrives as DeckImportedMessage, handled in the message loop.
    }

    /// <summary>
    /// Runs a deck import from a text, the way the dialog does, without a file chooser.
    /// </summary>
    /// <remarks>
    /// <b>Why this exists.</b> The dialog's file half is untestable headlessly - a native
    /// <see cref="FileDialog"/> needs a person. The half that matters is not the chooser, it is
    /// "the client sends the deck text and shows what the server made of it", and that is what a
    /// headless check can drive. It goes through the same <c>SendeDeckImport</c> the dialog's
    /// signal calls, so a check that passes proves the wiring rather than a copy of it.
    /// </remarks>
    public void DemoImportDeck(string name, string text)
    {
        SendeDeckImport(name, text);
    }

    /// <summary>The deck ids the client believes are available, from the last welcome.</summary>
    /// <remarks>
    /// Read from the model rather than from the server, because this is what the room menu lists
    /// - a check that asked the server directly would not notice a client that never stored it.
    /// </remarks>
    public IReadOnlyList<string> DemoDecks => _model.AvailableDecks;

    /// <summary>Chooses a deck for this seat, the way the room's chooser does.</summary>
    public void DemoChooseDeck(string deckId) => _ = SendAsync(new ChooseDeckMessage
    {
        RequestId = NewId(),
        LobbyId = _model.Room.LobbyId,
        DeckId = deckId,
    });

    /// <summary>Whether the last import the server answered succeeded.</summary>
    public bool DemoDeckImportOk { get; private set; }

    /// <summary>What the server said about the last import.</summary>
    public string DemoDeckImportMeldung { get; private set; } = "";

    private DeckImportDialog OpenDeckImport()
    {
        var dialog = new DeckImportDialog
        {
            ZIndex = 100,
            LobbyId = _model.Room.LobbyId,
        };

        dialog.ImportRequested += (name, text) => SendeDeckImport(dialog, name, text);

        _screen.AddChild(dialog);

        return dialog;
    }

    /// <summary>Shows the server's refusal of an import.</summary>
    /// <remarks>
    /// A refusal is not a deck answer - there is no deck - so it arrives as
    /// <c>ErrorMessage</c> and has to be handled as its own case. Without this the dialog
    /// keeps showing the last success, which is how a player ends up believing four unknown
    /// cards had been imported.
    /// </remarks>
    private void DeckImportAbgelehnt(string requestId, string grund)
    {
        var dialog = TakeDeckImportReply(requestId);
        if (dialog is null) return;

        DemoDeckImportOk = false;
        DemoDeckImportMeldung = grund;

        dialog.Antworte(false, grund);
    }

    /// <summary>Handles the server's answer to a deck import.</summary>
    private void DeckImportAntwort(DeckImportedMessage m)
    {
        var dialog = TakeDeckImportReply(m.RequestId);
        if (dialog is null) return;
        var deckId = m.DeckId ?? string.Empty;
        NoteUploadedDeck(m.RequestId, deckId);
        var name = string.IsNullOrWhiteSpace(m.Name) ? UiLocalization.Text("deck_import.unnamed_deck") : m.Name;

        var text = deckId.Length > 0
            ? UiLocalization.Text("deck_import.success", name, deckId)
                // Printings the catalogue does not list: the same cards, dealt in another printing.
                + (m.PrintingsReplaced.Count > 0
                    ? " " + UiLocalization.Text("deck_import.printings_replaced", m.PrintingsReplaced.Count, string.Join(", ", m.PrintingsReplaced.Take(3)))
                        + (m.PrintingsReplaced.Count > 3 ? " …" : string.Empty)
                    : string.Empty)
                // A foil or etched mark of a printing not made in that finish: the deck is there, those copies are ordinary.
                + (m.FinishesNotKept.Count > 0
                    ? " " + UiLocalization.Text("deck_import.finishes_not_kept", m.FinishesNotKept.Count, string.Join(", ", m.FinishesNotKept.Take(3)))
                        + (m.FinishesNotKept.Count > 3 ? " …" : string.Empty)
                    : string.Empty)
            : UiLocalization.Text("deck_import.failed")
                + (m.Unresolved.Count > 0
                    ? UiLocalization.Text("deck_import.unknown_cards", string.Join(", ", m.Unresolved.Take(8)))
                        + (m.Unresolved.Count > 8 ? UiLocalization.Text("deck_import.unknown_cards_more", m.Unresolved.Count - 8) : string.Empty)
                    : string.Empty);

        // Das Angebot ist weg, egal wie es ausgegangen ist: der Raum fragt nicht erneut.
        DemoDeckImportOk = deckId.Length > 0;
        DemoDeckImportMeldung = text;

        dialog.Antworte(deckId.Length > 0, text);
    }
}
