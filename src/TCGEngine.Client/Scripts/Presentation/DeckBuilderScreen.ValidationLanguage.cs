// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    private IReadOnlyList<DeckValidationIssue>? _displayedValidation;
    private int _displayedValidationSize;

    private static string ValidationIssueText(DeckValidationIssue issue) =>
        VCardIssueText(issue) ??
        issue.Code switch {
        DeckValidationCode.MinimumSize => UiLocalization.Text("deck_validation.minimum_size", issue.FormatName, issue.Limit, issue.Count),
        DeckValidationCode.MaximumSize => UiLocalization.Text("deck_validation.maximum_size", issue.FormatName, issue.Limit, issue.Count),
        DeckValidationCode.BannedType => UiLocalization.Text("deck_validation.banned_type", issue.CardName, issue.CardType, issue.FormatName),
        DeckValidationCode.CopyLimit => UiLocalization.Text("deck_validation.copy_limit", issue.FormatName, issue.Limit, issue.CardName, issue.Count),
        DeckValidationCode.SideSize => UiLocalization.Text("deck_validation.side_size", issue.FormatName, issue.Limit, issue.Count),
        DeckValidationCode.UniqueName => UiLocalization.Text("deck_validation.unique_name", issue.FormatName, issue.CardName, issue.Count),
        _ => UiLocalization.Text("deck_validation.source", RulesText(issue.Message)),
    };

    /// <summary>
    /// A sentence the rules module wrote (a refusal of a card, a ban, a copy limit), in the player's language where the
    /// server-text catalogue has its template, and as written where it has none.
    /// </summary>
    /// <remarks>
    /// The same route the match takes for rules prose (<see cref="ServerTextLocalization"/>), so a format's refusal
    /// reads the same in the workshop and at the table; the template list is generated from the modules' sources.
    /// </remarks>
    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(text))]
    private static string? RulesText(string? text) => text is null ? null : ServerTextLocalization.Localize(text);

    private void RefreshDeckValidationLanguage()
    {
        if (!CanAcceptDeckFileCallback() || _displayedValidation is not { } issues) return;
        // Keep the last actual validation pass; a language change must not call source rules again.
        _legale.Text = issues.Count == 0 ? UiLocalization.Text("deck_validation.ready", _displayedValidationSize)
            : UiLocalization.Text("deck_validation.not_ready", _displayedValidationSize,
                string.Join('\n', issues.Select(issue => "  • " + ValidationIssueText(issue))));
        _legale.TooltipText = _legale.Text;
        _legale.AddThemeColorOverride("font_color", issues.Count == 0 ? MatchStyle.Mint : MatchStyle.Danger);
        UpdateFormatArea();
    }
}
