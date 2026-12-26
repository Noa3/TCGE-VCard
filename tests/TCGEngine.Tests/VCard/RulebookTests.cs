// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The archived official rulebook text (docs/research/vcard/rules/VCard-Game-Rules-2026-01-15.txt) is
/// kept in the engine repository only; it is not part of the published edition. Tests that check
/// citations against it are skipped, with this reason, where the file is absent.
/// </summary>
internal static class ArchivedRulebook
{
    public const string RelativePath = "docs/research/vcard/rules/VCard-Game-Rules-2026-01-15.txt";

    public const string SkipReason = "The archived rulebook text is not in this tree (" + RelativePath + ").";

    public static string? Find()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, RelativePath);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }
}

/// <summary>A fact that needs the archived rulebook text; skipped where it is absent.</summary>
public sealed class RulebookFactAttribute : FactAttribute
{
    public RulebookFactAttribute()
    {
        if (ArchivedRulebook.Find() is null) Skip = ArchivedRulebook.SkipReason;
    }
}

/// <summary>A theory that needs the archived rulebook text; skipped where it is absent.</summary>
public sealed class RulebookTheoryAttribute : TheoryAttribute
{
    public RulebookTheoryAttribute()
    {
        if (ArchivedRulebook.Find() is null) Skip = ArchivedRulebook.SkipReason;
    }
}
