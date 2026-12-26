// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private MatchHistoryPanel _historyPanel = null!;
    // Whether the classic rail's history button was framed for the keyboard when it opened the history.
    private bool _historyOpenedFramed = true;
    public bool HistoryOpen => _historyPanel is not null && _historyPanel.IsOpen;

    private void CreateHistory()
    {
        _historyPanel = GetNode<MatchHistoryPanel>("HistoryLayer/History");
        GetNode<CanvasLayer>("HistoryLayer").Visible = IsVisibleInTree();
        var button = GetNode<Button>("Rail/Content/HistoryButton"); MatchHistoryPanel.StyleButton(button);
        _historyPanel.OpenChanged += opened =>
        {
            _hand.SetInteractionBlocked(GameplayBlocked);
            if (opened)
            {
                var player = _focusedPlayer;
                Cancel();
                if (player is { } focused) FocusPlayer(focused);
            }
            else if (button.IsVisibleInTree()) ReturnRailFocus(button, _historyOpenedFramed);
            else ReturnTableFocus(_tableHistoryButton);
        };
    }
    public void CopyHistoryFrom(MatchScreen source) => _historyPanel.CopyFrom(source._historyPanel);
    public void ClearHistory() => _historyPanel.Clear();
    public void OnHistoryClosed(Action callback) => _historyPanel.OpenChanged += opened => { if (!opened) callback(); };

    public void OpenHistory()
    {
        if (MenuOpen) _menu.Close();
        _historyOpenedFramed = OpenedFramed(GetNode<Button>("Rail/Content/HistoryButton"));
        _historyPanel.Open();
    }
}
