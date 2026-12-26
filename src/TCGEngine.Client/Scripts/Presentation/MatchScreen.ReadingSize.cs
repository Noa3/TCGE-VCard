// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private bool _previewReadingInitialized;

    private void InitializePreviewReadingSize()
    {
        var size = _preferences.PreviewTextSize;
        GetNode<HSlider>("CardPreview/Content/Details/TextSize/Value").Value = size;
        _previewText.AddThemeFontSizeOverride("font_size", size);
        UpdatePreviewTextSizeLabel();
        _previewReadingInitialized = true;
    }

    private void UpdatePreviewTextSizeLabel() =>
        GetNode<Label>("CardPreview/Content/Details/TextSize/Label").Text =
            UiLocalization.Text("preview.reading.size", _previewText.GetThemeFontSize("font_size"));

    public void OnPreviewTextSizeChanged(double value)
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _previewText is null || !double.IsFinite(value)) return;
        var size = (int)Math.Round(Math.Clamp(value, 14, 28));
        _previewText.AddThemeFontSizeOverride("font_size", size);
        UpdatePreviewTextSizeLabel();
        if (!_previewReadingInitialized) return;
        // Read current settings before saving; another local control may have updated unrelated preferences.
        _preferences = ClientPreferences.Load() with { PreviewTextSize = size };
        var error = _preferences.Save();
        var status = GetNode<Label>("CardPreview/Content/Details/TextSizeStatus");
        status.Visible = error != Error.Ok;
        status.Text = error == Error.Ok ? "" : UiLocalization.Text("preview.reading.save_failed", error);
    }
}
