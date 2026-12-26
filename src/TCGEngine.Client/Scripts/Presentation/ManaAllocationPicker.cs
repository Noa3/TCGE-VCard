// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Request-only color cells for an already offered generic payment choice.</summary>
public partial class ManaAllocationPicker : VBoxContainer
{
    public ManaAllocationSelection Selection { get; set; } = null!;
    public PlayerViewEntry Player { get; set; } = null!;
    public event Action<string>? ColorRequested;
    public event Action? ResetRequested;
    private ManaPoolPanel _pool = null!;
    private Label _title = null!, _summary = null!, _help = null!;
    private Button _reset = null!;

    public override void _Ready()
    {
        Name = "ManaAllocation"; AddThemeConstantOverride("separation", 4);
        _title = MatchStyle.Label("", 13, MatchStyle.Gold); AddChild(_title);
        _pool = new ManaPoolPanel { RequestsEnabled = true }; AddChild(_pool);
        _pool.PoolColourClicked += key => ColorRequested?.Invoke(key);
        _summary = MatchStyle.Label("", 12, MatchStyle.Mint); AddChild(_summary);
        _help = MatchStyle.Label("", 11, MatchStyle.Muted);
        _help.AutowrapMode = TextServer.AutowrapMode.WordSmart; AddChild(_help);
        _reset = MatchStyle.Button("match.action.reset"); _reset.Name = "ResetAllocation";
        _reset.Pressed += () => {
            if (IsInsideTree() && !IsQueuedForDeletion() && IsVisibleInTree() && !_reset.Disabled) ResetRequested?.Invoke();
        };
        AddChild(_reset); RefreshLanguage();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _pool is not null)
            Callable.From(RefreshLanguage).CallDeferred();
    }

    private void RefreshLanguage()
    {
        if (!IsInsideTree() || IsQueuedForDeletion()) return;
        _title.Text = UiLocalization.Text("match.mana_allocation.title");
        _summary.Text = UiLocalization.Text("match.mana_allocation.progress", Selection.SelectedTotal, Selection.Total);
        _help.Text = UiLocalization.Text("match.mana_allocation.help");
        _reset.Text = UiLocalization.Text("match.action.reset");
        _pool.SetPool(Player, true);
        _pool.SetAllocationRequests(ManaAllocationSelection.Keys.Where(Selection.CanAdd).ToHashSet(StringComparer.Ordinal),
            ManaAllocationSelection.Keys.ToDictionary(key => key, Selection.Amount, StringComparer.Ordinal));
    }
}
