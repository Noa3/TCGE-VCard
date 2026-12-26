// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    private Label _formatRules = null!;

    /// <summary>The game's own controls under the deck's size rule (a game whose decks have a leader adds its slot).</summary>
    partial void AddGameFormatArea(Control column);

    /// <summary>Refreshes what <see cref="AddGameFormatArea"/> added, after the deck or the format changed.</summary>
    partial void UpdateGameFormatArea(DeckBuildRules rules);

    /// <summary>The catalogue key ending of the size rule for decks of this format (empty for a plain deck).</summary>
    partial void FormatRulesSuffix(DeckBuildRules rules, ref string suffix);

    private Control BuildFormatArea()
    {
        var column = FrontendStyle.Column(6);
        _formatRules = FrontendStyle.Text("", 14, MatchStyle.Muted, true);
        _formatRules.Name = "DeckFormatRules"; column.AddChild(_formatRules);
        AddGameFormatArea(column);
        return column;
    }

    private void UpdateFormatArea()
    {
        var rules = _source.Rules;
        var suffix = "";
        FormatRulesSuffix(rules, ref suffix);
        _formatRules.Text = rules.MaximumSize is { } maximum
            ? rules.MinimumSize == maximum ? UiLocalization.Text("deck_target.exact" + suffix, maximum)
                : UiLocalization.Text("deck_target.range" + suffix, rules.MinimumSize, maximum)
            : UiLocalization.Text("deck_target.minimum" + suffix, rules.MinimumSize);
        // A format that sets cards aside and keeps cards beside the deck names both limits; the workshop saves all three parts.
        _formatRules.Text += VCardRulesLine();
        UpdateGameFormatArea(rules);
    }
}
