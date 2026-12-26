// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    // Session-only reading layout; never changes saved preferences or gameplay state.
    private bool _compactReading;

    private void InitializePreviewReadingLayout() =>
        _previewPanel.GetNode<CheckButton>("Content/Details/CompactReading").Visible = true;

    private Vector2 PreviewReadingEnvelope()
    {
        if (!_compactReading) return _previewHomeSize;
        var content = _previewPanel.GetNode<HBoxContainer>("Content");
        var width = _previewHomeSize.X - _preview.GetCombinedMinimumSize().X - content.GetThemeConstant("separation");
        return new Vector2(Math.Max(_previewPanel.GetCombinedMinimumSize().X, width), _previewHomeSize.Y);
    }

    public void OnPreviewCompactToggled(bool compact)
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _previewPanel is null || _preview is null) return;
        _compactReading = compact;
        _preview.Visible = !compact;
        ApplyPreviewReadingLayout();
        // Hiding the face invalidates container minimum sizes; settle against the updated layout too.
        Callable.From(ApplyPreviewReadingLayout).CallDeferred();
    }

    private void ApplyPreviewReadingLayout()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _previewPanel is null) return;
        _previewPanel.Size = PreviewReadingEnvelope();
        if (_boardPreview) ClampBoardPreview();
        else if (_handPreview) ClampHandPreview();
    }
}
