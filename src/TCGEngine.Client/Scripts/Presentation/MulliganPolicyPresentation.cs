// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.


namespace TCGEngine.Client.Presentation;

/// <summary>Labels only the public room policy, without resolving or changing the server's opening procedure.</summary>
public static class MulliganPolicyPresentation
{
    public static bool HasMulliganRules(string? gameId, string? gameFormat) =>
        false;

    public static string CaptionKey(string? policy) => policy switch {
        "auto" => "mulligan.name.auto", "london" => "mulligan.name.london",
        "vancouver" => "mulligan.name.vancouver", "paris" => "mulligan.name.paris",
        "none" => "mulligan.name.none", _ => "mulligan.name.unknown"
    };

    public static string HelpKey(string? policy) => policy switch {
        "vancouver" or "paris" => "mulligan.help.historical",
        "none" => "mulligan.help.none", _ => "mulligan.help.unknown"
    };
}
