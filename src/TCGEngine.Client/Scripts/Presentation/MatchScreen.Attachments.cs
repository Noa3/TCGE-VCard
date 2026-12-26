// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private CardInstanceId? _attachmentPreviewId;
    private int _attachmentPage;

    private void RefreshAttachmentNavigation(CardInstanceId? selected)
    {
        _attachmentPreviewId = selected;
        _attachmentPage = 0;
        var navigation = _previewPanel.GetNode<Control>("Content/Details/AttachmentNavigation");
        var host = navigation.GetNode<Button>("Host");
        var toggle = navigation.GetNode<Button>("Members");
        var members = _previewPanel.GetNode<ItemList>("Content/Details/AttachmentList");
        members.Clear(); members.Visible = false; toggle.Disabled = true; host.Disabled = true; navigation.Visible = false;
        _previewPanel.GetNode<Control>("Content/Details/AttachmentPager").Visible = false;
        host.Text = UiLocalization.Text("match.attachments.inspect_host");
        host.Visible = false; toggle.Visible = false;
        if (selected is not { } id || _view is null) return;
        var links = AttachmentPresentation.Resolve(_view, id);
        if (links.Host is null && links.Members.Count == 0) return;
        navigation.Visible = true;
        host.Visible = links.Host is not null;
        toggle.Visible = links.Members.Count > 0;
        host.Disabled = links.Host is null;
        host.TooltipText = links.Host?.Name ?? "";
        toggle.Text = UiLocalization.Text("match.attachments.choose", links.Members.Count);
        PopulateAttachmentPage(links);
        toggle.Disabled = links.Members.Count == 0;
    }

    private void PopulateAttachmentPage(AttachmentRelations links)
    {
        var members = _previewPanel.GetNode<ItemList>("Content/Details/AttachmentList");
        var pager = _previewPanel.GetNode<Control>("Content/Details/AttachmentPager");
        var page = AttachmentPresentation.Page(links, _attachmentPage);
        _attachmentPage = page.Index;
        members.Clear();
        foreach (var card in page.Members)
        {
            var controllers = _view!.Players.Where(player => player.Id == card.Controller).ToArray();
            var controller = controllers.Length == 1 ? controllers[0].DisplayName
                : UiLocalization.Text("match.attachments.unknown_controller");
            members.AddItem(UiLocalization.Text("match.attachments.member", card.Name, controller));
            members.SetItemMetadata(members.ItemCount - 1, card.Id.Value);
        }
        pager.Visible = members.Visible && page.PageCount > 1;
        pager.GetNode<Button>("Previous").Disabled = !page.HasPrevious;
        pager.GetNode<Button>("Next").Disabled = !page.HasNext;
        pager.GetNode<Label>("Page").Text = page.PageCount == 0 ? "" : FormattableString.Invariant($"{page.Index + 1}/{page.PageCount}");
    }

    private void RefreshAttachmentLanguage()
    {
        if (_view is null || !_previewPanel.Visible || _attachmentPreviewId is not { } selected
            || _preview.Card is not { } card || card.Id != selected) return;
        var links = AttachmentPresentation.Resolve(_view, selected);
        var navigation = _previewPanel.GetNode<Control>("Content/Details/AttachmentNavigation");
        navigation.GetNode<Button>("Host").Text = UiLocalization.Text("match.attachments.inspect_host");
        navigation.GetNode<Button>("Members").Text = UiLocalization.Text("match.attachments.choose", links.Members.Count);
        PopulateAttachmentPage(links);
        // Do not call Preview: a language update must not reset page, pin, position or scroll.
        UpdatePreviewDescription(card);
        var notice = _previewPanel.GetNode<Label>("Content/Details/InspectionNotice");
        if (notice.Visible) notice.Text = UiLocalization.Text("match.inspection.private_printed");
        UpdatePreviewArtworkNotice();
    }

    public void OnAttachmentPreviousPagePressed() => ChangeAttachmentPage(-1);
    public void OnAttachmentNextPagePressed() => ChangeAttachmentPage(1);

    private void ChangeAttachmentPage(int direction)
    {
        if (_attachmentPreviewId is not { } selected || _view is null || !_previewPanel.Visible
            || !_previewPanel.GetNode<ItemList>("Content/Details/AttachmentList").Visible) return;
        var links = AttachmentPresentation.Resolve(_view, selected);
        var page = AttachmentPresentation.Page(links, _attachmentPage);
        if (direction < 0 ? !page.HasPrevious : !page.HasNext) return;
        _attachmentPage = page.Index + direction;
        PopulateAttachmentPage(links);
        RefreshViewConnections();
    }

    public void OnAttachmentListPressed()
    {
        if (_attachmentPreviewId is not { } selected || _view is null || !_previewPanel.Visible
            || AttachmentPresentation.Resolve(_view, selected).Members.Count == 0) return;
        var members = _previewPanel.GetNode<ItemList>("Content/Details/AttachmentList");
        members.Visible = !members.Visible;
        PopulateAttachmentPage(AttachmentPresentation.Resolve(_view, selected));
        _boardPreview = true; _previewPin.Visible = true; _previewPin.ButtonPressed = true;
        ClampBoardPreview();
    }

    public void OnAttachmentHostPressed()
    {
        if (_attachmentPreviewId is not { } selected || _view is null || !_previewPanel.Visible) return;
        var target = AttachmentPresentation.Resolve(_view, selected).Host;
        if (target is not null) InspectAttachmentTarget(target);
    }

    public void OnAttachmentMemberSelected(long index)
    {
        if (_attachmentPreviewId is not { } selected || _view is null || !_previewPanel.Visible) return;
        var members = _previewPanel.GetNode<ItemList>("Content/Details/AttachmentList");
        if (!members.Visible || index < 0 || index >= members.ItemCount) return;
        var id = new CardInstanceId(members.GetItemMetadata((int)index).AsInt64());
        var target = AttachmentPresentation.Resolve(_view, selected).Members.SingleOrDefault(card => card.Id == id);
        if (target is not null) InspectAttachmentTarget(target);
    }

    private void InspectAttachmentTarget(CardView target)
    {
        if (!_cards.TryGetValue(target.Id, out var actor) || !actor.IsRevealed) return;
        // Never route inspector navigation through ChooseCard: that path can select gameplay targets.
        Preview(target);
        _boardPreview = true;
        _previewPin.Visible = true;
        _previewPin.ButtonPressed = true;
        PositionBoardPreview(Pointer);
        ClampBoardPreview();
    }
}
