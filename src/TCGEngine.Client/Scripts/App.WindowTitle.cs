// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client;

public partial class App
{
    private string? _lastWindowTitle;

    public override void _Process(double delta)
    {
        CheckDeckImportReplyTimeout();
        if (_status is null || _log is null) return;
        var notice = _log.GetChildren().OfType<Label>().LastOrDefault()?.Text;
        var title = ClientEdition.ApplicationName + (string.IsNullOrWhiteSpace(_status.Text) ? "" : " · " + _status.Text)
            + (string.IsNullOrWhiteSpace(notice) ? "" : " · " + notice);
        title = string.Join(" ", title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (title.Length > 320) title = title[..320] + " …";
        if (title == _lastWindowTitle) return;
        GetWindow().Title = title;
        _lastWindowTitle = title;
    }
}
