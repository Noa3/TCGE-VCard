// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class RoomScreen
{
    private Label _mulliganPolicy = null!;

    private void CreateMulliganFeedback(VBoxContainer parent)
    {
        _mulliganPolicy = Wrapped("", 16, Colors.White);
        _mulliganPolicy.Name = "RoomMulligan";
        _mulliganPolicy.MouseFilter = MouseFilterEnum.Pass;
        parent.AddChild(_mulliganPolicy);
    }

    private void RefreshMulliganFeedback()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _mulliganPolicy is null) return;
        _mulliganPolicy.Visible = MulliganPolicyPresentation.HasMulliganRules(_room.GameId, _room.GameFormat);
        if (!_mulliganPolicy.Visible)
        {
            _mulliganPolicy.Text = ""; _mulliganPolicy.TooltipText = ""; return;
        }
        _mulliganPolicy.Text = UiLocalization.Text("room.mulligan.summary",
            UiLocalization.Text(MulliganPolicyPresentation.CaptionKey(_room.MulliganRule)));
        _mulliganPolicy.TooltipText = UiLocalization.Text(MulliganPolicyPresentation.HelpKey(_room.MulliganRule), _room.MulliganRule ?? "");
        _mulliganPolicy.Modulate = _room.MulliganRule is "auto" or "london" ? MatchStyle.Muted : MatchStyle.Gold;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _mulliganPolicy is not null)
        {
            Callable.From(RefreshMulliganFeedback).CallDeferred();
            Callable.From(() => RefreshGameSetupChoice()).CallDeferred();
            Callable.From(RefreshOpeningHandAssistFeedback).CallDeferred();
        }
        if (what == NotificationTranslationChanged && _model is not null)
            Callable.From(() => Apply(_model, string.Empty)).CallDeferred();
    }
}
