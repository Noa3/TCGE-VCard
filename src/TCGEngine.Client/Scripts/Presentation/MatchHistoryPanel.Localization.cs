// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class MatchHistoryPanel
{
    private enum HistoryStatus { None, Page, NewEntries }
    private HistoryStatus _historyStatus;
    private bool _historyLocalizationReady, _historyExited;
    // Caption inputs belong to the current rendered rows, not to a permission cache.
    private readonly Dictionary<Label, MatchHistoryEntry> _batchCaptions = new();
    private readonly Dictionary<Label, long> _deltaCaptions = new();
    // Row titles are formatted from the entry's key and arguments, so a language change rewords the same buttons.
    private readonly Dictionary<Button, MatchHistoryEntry> _rowTitles = new();

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _historyLocalizationReady && !_historyExited)
            CallDeferred(nameof(RefreshHistoryLanguage));
    }

    public override void _ExitTree()
    {
        _historyExited = true;
        _batchCaptions.Clear(); _deltaCaptions.Clear(); _rowTitles.Clear();
    }

    private void RefreshHistoryLanguage()
    {
        if (!_historyLocalizationReady || _historyExited || !IsInsideTree() || IsQueuedForDeletion()) return;
        RefreshHistoryScope(); RefreshHistoryStatus();
        foreach (var (label, entry) in _batchCaptions) label.Text = BatchLabel(entry);
        foreach (var (label, amount) in _deltaCaptions) label.Text = DeltaLabel(amount);
        foreach (var (title, entry) in _rowTitles)
        {
            title.Text = RowTitle(entry);
            title.TooltipText = UiLocalization.Text("match.history.context");
        }
        foreach (var (thumbnail, entry) in _thumbnailCards)
            thumbnail.TooltipText = entry.SeenCard is { } card ? UiLocalization.Text("match.history.preview.help", card.Name) : "";
        UpdateDetails();
        if (_previewCard is { } number && _history.Entries.FirstOrDefault(e => e.Number == number)?.SeenCard is { } seen)
            GetNode<Label>("CardPreview/Content/Details/Heading").Text = UiLocalization.Text("match.history.preview.heading", seen.Name);
    }

    private void RefreshHistoryScope() => GetNode<Label>("Panel/Body/Help").Text = UiLocalization.Text(
        _view?.Outcome is null ? "match.history.scope.running" : "match.history.scope.finished");

    private void SetHistoryStatus(HistoryStatus status)
    {
        _historyStatus = status; RefreshHistoryStatus();
    }

    private void RefreshHistoryStatus() => _status.Text = _historyStatus switch {
        HistoryStatus.NewEntries => UiLocalization.Text("match.history.status.new"),
        HistoryStatus.Page when _history.DroppedEntries > 0 => UiLocalization.Text("match.history.status.dropped", _history.Entries.Count, _page + 1, PageSize, _history.DroppedEntries),
        HistoryStatus.Page => UiLocalization.Text("match.history.status.page", _history.Entries.Count, _page + 1, PageSize),
        _ => "",
    };

    /// <summary>A server message row shows the message itself; every other row its title, in the current language.</summary>
    private static string RowTitle(MatchHistoryEntry entry) =>
        (entry.Kind == MatchHistoryKind.Server ? entry.Explanation : entry.Title).Format(UiLocalization.Text);

    private static string BatchLabel(MatchHistoryEntry entry) => UiLocalization.Text("match.history.batch", entry.Turn, PhaseLabel(entry.Phase), entry.Batch);
    private static string DeltaLabel(long amount) => UiLocalization.Text(amount > 0 ? "match.history.delta.gain" : "match.history.delta.loss",
        amount.ToString("+0;−0;0", System.Globalization.CultureInfo.InvariantCulture));
}
