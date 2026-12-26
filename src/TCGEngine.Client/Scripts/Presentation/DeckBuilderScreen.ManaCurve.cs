// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    private PanelContainer _manaCurvePanel = null!;
    private Label _manaCurveEmpty = null!;
    private readonly ProgressBar[] _manaCurveBars = new ProgressBar[8];
    private readonly Button[] _manaCurveFilters = new Button[8];
    private readonly Label[] _manaCurveCounts = new Label[8];
    private readonly Label[] _manaCurveAxes = new Label[8];
    private DeckCatalogueStats? _deckStatisticsSnapshot;
    private bool _deckStatisticsLanguageReady;

    private Control BuildManaCurve()
    {
        _manaCurvePanel = FrontendStyle.Panel(8); _manaCurvePanel.Name = "DeckManaCurve";
        var content = FrontendStyle.Column(4); _manaCurvePanel.AddChild(content);
        var title = FrontendStyle.Text("deck_curve.title", 14, MatchStyle.Gold);
        title.Name = "ManaCurveTitle"; content.AddChild(title);
        var columns = FrontendStyle.Row(4); content.AddChild(columns);
        var clear = new Color(0, 0, 0, 0);
        using var normal = MatchStyle.Box(clear, clear, 0);
        using var hover = MatchStyle.Box(new Color(.5f, .87f, .78f, .08f), MatchStyle.Muted, 0);
        using var selected = MatchStyle.Box(new Color(.5f, .87f, .78f, .16f), MatchStyle.Gold, 0);
        using var focus = MatchStyle.Box(clear, MatchStyle.Gold, 0);
        for (var bucket = 0; bucket < _manaCurveBars.Length; bucket++)
        {
            var column = FrontendStyle.Column(2); column.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            columns.AddChild(column);
            var count = _manaCurveCounts[bucket] = FrontendStyle.Text("0", 14);
            count.HorizontalAlignment = HorizontalAlignment.Center; column.AddChild(count);
            var bar = _manaCurveBars[bucket] = new ProgressBar {
                Name = "ManaBucket" + bucket, CustomMinimumSize = new Vector2(22, 40),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, ShowPercentage = false,
                FillMode = (int)ProgressBar.FillModeEnum.BottomToTop, MaxValue = 1,
            };
            MatchStyle.AddBox(bar, "background", MatchStyle.Ink, null, 0);
            MatchStyle.AddBox(bar, "fill", MatchStyle.Mint, MatchStyle.Mint, 0);
            column.AddChild(bar);
            var filter = _manaCurveFilters[bucket] = new Button {
                Name = "ManaCurveFilter" + bucket, ToggleMode = true,
                MouseDefaultCursorShape = CursorShape.PointingHand
            };
            filter.AddThemeStyleboxOverride("normal", normal);
            filter.AddThemeStyleboxOverride("disabled", normal);
            filter.AddThemeStyleboxOverride("hover", hover);
            filter.AddThemeStyleboxOverride("pressed", selected);
            filter.AddThemeStyleboxOverride("hover_pressed", selected);
            filter.AddThemeStyleboxOverride("focus", focus);
            bar.AddChild(filter); filter.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var index = bucket;
            filter.Pressed += () => ApplyManaCurveFilter(index, filter);
            var axis = _manaCurveAxes[bucket] = FrontendStyle.Text(bucket == 7 ? "7+" : bucket.ToString(CultureInfo.InvariantCulture), 14, MatchStyle.Muted);
            axis.HorizontalAlignment = HorizontalAlignment.Center; column.AddChild(axis);
        }
        _manaCurveEmpty = FrontendStyle.Text("deck_curve.empty", 13, MatchStyle.Muted, true);
        _manaCurveEmpty.Name = "ManaCurveEmpty"; content.AddChild(_manaCurveEmpty);
        _deckStatisticsLanguageReady = true;
        return _manaCurvePanel;
    }

    private void UpdateManaCurve(DeckCatalogueStats stats)
    {
        _manaCurvePanel.Visible = false;
        RefreshManaCurveFilterSelection();
        _deckStatisticsSnapshot = _manaCurvePanel.Visible ? stats : null;
        if (!_manaCurvePanel.Visible) return;
        // One shared count scale; zero columns remain zero, including the empty-deck state.
        var maximum = Math.Max(1, stats.ManaCurve.Values.Max());
        for (var bucket = 0; bucket < _manaCurveBars.Length; bucket++)
        {
            var copies = stats.ManaCurve.GetValueOrDefault(bucket);
            _manaCurveBars[bucket].MaxValue = maximum; _manaCurveBars[bucket].Value = copies;
            _manaCurveCounts[bucket].Text = copies.ToString(CultureInfo.InvariantCulture);
        }
        _manaCurveEmpty.Visible = stats.Nonlands == 0;
        RefreshDeckStatisticsLanguage();
    }

    private void RefreshDeckStatisticsLanguage()
    {
        return;
    }

    private void RefreshManaCurveFilterSelection()
    {
        if (!_deckStatisticsLanguageReady) return;
        var available = false;
        for (var bucket = 0; bucket < _manaCurveFilters.Length; bucket++)
        {
            _manaCurveFilters[bucket].Disabled = !available;
            _manaCurveFilters[bucket].SetPressedNoSignal(available && _valueFilter.Selected == bucket + 1);
            _manaCurveCounts[bucket].AddThemeColorOverride("font_color", _manaCurveFilters[bucket].ButtonPressed ? MatchStyle.Gold : MatchStyle.Text);
            _manaCurveAxes[bucket].AddThemeColorOverride("font_color", _manaCurveFilters[bucket].ButtonPressed ? MatchStyle.Gold : MatchStyle.Muted);
        }
    }

    private void ApplyManaCurveFilter(int bucket, Button button)
    {
        if (!CanUseWorkshopFileButton(button) || _loadConfirmation is not null || _closeConfirmation is not null
            || !GodotObject.IsInstanceValid(_manaCurvePanel) || !IsAncestorOf(_manaCurvePanel)
            || !_manaCurvePanel.IsAncestorOf(button) || !_valueFilter.Visible || !_manaCurvePanel.Visible) return;
        // Deferred deletion does not mark descendants; reject a retired curve subtree too.
        for (var owner = button.GetParent(); owner != this; owner = owner.GetParent())
            if (owner.IsQueuedForDeletion()) return;
        // Reuse the canonical filter; a second click clears only this criterion, never the draft.
        _valueFilter.Select(_valueFilter.Selected == bucket + 1 ? 0 : bucket + 1);
        SucheZeichnen();
    }
}
