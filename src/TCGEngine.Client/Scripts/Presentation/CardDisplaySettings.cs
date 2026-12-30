// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public enum CardDisplayMode { Compact, Full }

/// <summary>Local presentation preference only; never serialized into a game command.</summary>
public static class CardDisplaySettings
{
    public static string Path => OS.GetCmdlineUserArgs().Any(a => a is "--visual-check" or "--card-view-check" or "--card-back-check")
        ? "user://presentation-check.cfg" : "user://presentation.cfg";

    public static CardDisplayMode Load(string? path = null)
    {
        using var config = new ConfigFile();
        var error = config.Load(path ?? Path);
        if (error != Error.Ok && error != Error.FileNotFound)
            GD.PushWarning($"Cannot load card display preference: {error}");
        return error == Error.Ok && config.GetValue("cards", "battlefield_mode", "compact").AsString() == "full"
            ? CardDisplayMode.Full : CardDisplayMode.Compact;
    }

    public static Error Save(CardDisplayMode mode, string? path = null)
    {
        if (mode is not (CardDisplayMode.Compact or CardDisplayMode.Full)) return Error.InvalidParameter;
        using var config = new ConfigFile();
        var target = path ?? Path;
        var error = config.Load(target);
        // Do not overwrite an existing unreadable file (or unrelated future preference keys).
        if (error != Error.Ok && error != Error.FileNotFound) return error;
        config.SetValue("cards", "battlefield_mode", mode == CardDisplayMode.Full ? "full" : "compact");
        return config.SaveWhole(target);
    }
}
