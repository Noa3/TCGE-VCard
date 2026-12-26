// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    private bool _roomUploadPending;
    private DeckBuilder? _roomUploadOwner;
    private string _roomUploadMessage = "";
    private bool _roomUploadSucceeded;
    private ProgressBar _roomUploadProgress = null!;
    private Label _roomUploadStatus = null!;

    private Control BuildRoomUploadFeedback()
    {
        var feedback = FrontendStyle.Column(6);
        _roomUploadProgress = new ProgressBar
        {
            Name = "DeckRoomUploadProgress", Visible = false, Indeterminate = true,
            ShowPercentage = false, CustomMinimumSize = new Vector2(0, 16),
        };
        _roomUploadProgress.AddThemeStyleboxOverride("background", MatchStyle.Box(MatchStyle.Ink, margin: 0));
        _roomUploadProgress.AddThemeStyleboxOverride("fill", MatchStyle.Box(MatchStyle.Gold, margin: 0));
        _roomUploadStatus = FrontendStyle.Text("", 14, MatchStyle.Muted, true);
        _roomUploadStatus.Name = "DeckRoomUploadStatus";
        _roomUploadStatus.Visible = false;
        feedback.AddChild(_roomUploadProgress);
        feedback.AddChild(_roomUploadStatus);
        return feedback;
    }

    internal void BeginRoomUpload()
    {
        if (!CanAcceptDeckFileCallback()) return;
        _roomUploadPending = true;
        _roomUploadOwner = _builder;
        _roomUploadMessage = "";
        RefreshRoomUploadFeedback();
        _useDeck.Disabled = true;
    }

    internal void CompleteRoomUpload(bool ok, string message)
    {
        if (!CanAcceptDeckFileCallback()) return;
        _roomUploadPending = false;
        _roomUploadSucceeded = ok;
        _roomUploadMessage = message;
        RefreshRoomUploadFeedback();
        _useDeck.Disabled = UseUnavailableReason?.Invoke() is not null;
        // An uploaded copy is not a local save and must not mark newer draft edits as saved.
    }

    private void RefreshRoomUploadFeedback()
    {
        if (_roomUploadProgress is null || _roomUploadStatus is null) return;
        // A context key can be reused by a replacement builder. Only the submitted draft owns this feedback.
        var ownsFeedback = _roomUploadOwner is not null && ReferenceEquals(_roomUploadOwner, _builder);
        _roomUploadProgress.Visible = ownsFeedback && _roomUploadPending;
        _roomUploadStatus.Visible = ownsFeedback;
        if (!ownsFeedback) return;
        _roomUploadStatus.Text = _roomUploadPending ? "deck_workshop.upload_waiting"
            : UiLocalization.Text(_roomUploadSucceeded ? "deck_workshop.upload_accepted" : "deck_workshop.upload_failed", _roomUploadMessage);
        _roomUploadStatus.AddThemeColorOverride("font_color", _roomUploadPending || _roomUploadSucceeded ? MatchStyle.Muted : MatchStyle.Danger);
    }
}
