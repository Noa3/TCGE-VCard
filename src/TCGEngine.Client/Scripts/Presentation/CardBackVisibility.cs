// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public static class CardBackVisibility
{
    public static bool Load()
    {
        using var config = new ConfigFile();
        return config.Load(CardDisplaySettings.Path) != Error.Ok
            || config.GetValue("cards", "show_custom_backs", true).AsBool();
    }

    public static Error Save(bool show)
    {
        using var config = new ConfigFile();
        var error = config.Load(CardDisplaySettings.Path);
        if (error is not (Error.Ok or Error.FileNotFound)) return error;
        config.SetValue("cards", "show_custom_backs", show);
        return config.SaveWhole(CardDisplaySettings.Path);
    }
}
