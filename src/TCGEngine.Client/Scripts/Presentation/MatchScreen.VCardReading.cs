// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The reading panel at a VCard table: the effect in the player's language, then every keyword in it explained.
/// </summary>
/// <remarks>
/// <b>Under a finger the effect comes first and largest.</b> The panel of a phone cannot be scrolled (it goes when the finger
/// leaves the card), so the effect takes the large type and what explains it stands below in a smaller one. The picture beside
/// it still shows the card as printed.
/// </remarks>
public partial class MatchScreen
{
    private static string CardTextLocale => UiCatalogue.NormalizeLocale(TranslationServer.GetLocale());

    /// <summary>The panel under a finger: what the card is and does in the large type, everything that explains it below.</summary>
    private void DescribeForTouch(CardView card)
    {
        var effect = VCardCardText.IsEffect(card.OracleText);
        ShowEffectType(VCardEffectPresentation.TypeLine(card, UiLocalization.Text) ?? "");
        var lower = effect ? null : UnderAbilityOf(card);
        _previewText.Text = effect ? VCardCardText.Read(card.OracleText, CardTextLocale)
            : lower is not null ? "" // the panel's own box under the pictures says it, above these lines
            : UiLocalization.Text("match.vcard.no_effect");
        var help = new List<string>();
        if (card.Counters.Count > 0) help.AddRange(card.Counters.Select(counter => VCardEffectPresentation.CounterLine(counter, UiLocalization.Text)).OfType<string>());
        if (effect) help.AddRange(VCardCardText.Explain(card.OracleText, UiLocalization.Text));
        else if (lower is not null) help.AddRange(VCardCardText.Explain(lower.OracleText, UiLocalization.Text));
        if (VCardEffectPresentation.Read(card) is { } state) help.InsertRange(0, VCardEffectPresentation.Describe(state, UiLocalization.Text));
        ShowEffectHelp(help);
        // "Illustration: locally stored card picture" explains nothing about the card; the artist's credit stays.
        if (_preview.ArtworkCredit.Length == 0) _previewPanel.GetNode<Label>("Content/Details/ArtworkNotice").Visible = false;
    }

    /// <summary>What the card is, small between its name and its effect.</summary>
    private void ShowEffectType(string text)
    {
        if (_effectType is null)
        {
            _effectType = new Label { Name = "EffectType", MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
            _effectType.AddThemeFontSizeOverride("font_size", 18); _effectType.AddThemeColorOverride("font_color", MatchStyle.Muted);
            var details = _previewPanel.GetNode<VBoxContainer>("Content/Details"); details.AddChild(_effectType);
            details.MoveChild(_effectType, details.GetNode("Heading").GetIndex() + 1);
        }
        _effectType.Text = text; _effectType.Visible = text.Length > 0;
    }

    private Label? _effectType;

    /// <summary>The explanations below the effect, one line each; how many stand and how large is the layout's to say.</summary>
    private void ShowEffectHelp(IReadOnlyList<string> lines)
    {
        _effectHelpLines = lines.ToArray();
        if (_effectHelp is null)
        {
            if (lines.Count == 0) return;
            _effectHelp = new Label
            {
                Name = "EffectHelp", AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore,
                AutoTranslateMode = AutoTranslateModeEnum.Disabled,
            };
            _effectHelp.AddThemeColorOverride("font_color", MatchStyle.Mint);
            var details = _previewPanel.GetNode<VBoxContainer>("Content/Details"); details.AddChild(_effectHelp);
            details.MoveChild(_effectHelp, details.GetNode("Scroll").GetIndex() + 1);
        }
        SetEffectHelp(TouchSmallestHelp, lines.Count);
    }

    private void SetEffectHelp(int font, int lines)
    {
        if (_effectHelp is null) return;
        var text = string.Join('\n', _effectHelpLines.Take(lines));
        _effectHelp.Visible = text.Length > 0;
        if (_effectHelp.Text != text)
        {
            // Shaped at the column's width at once: a label that was never laid out asks for one letter per line.
            _effectHelp.Size = new Vector2(TouchDetails, _effectHelp.Size.Y); _effectHelp.Text = text;
        }
        if (_effectHelp.GetThemeFontSize("font_size") != font) _effectHelp.AddThemeFontSizeOverride("font_size", font);
    }

    private Label? _effectHelp;
    private string[] _effectHelpLines = [];
}
