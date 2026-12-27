// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard effect state on a card face: the effect-type badge, the "not supported yet" marker, the locked state
/// and the tokens on a VTuber, drawn as small chips instead of the module's raw <c>vcard:</c> keys.
/// </summary>
/// <remarks>
/// <para>
/// <b>Where.</b> In the place every face already keeps for current keywords and counters, so the hand, the table,
/// the large card display and the history thumbnails all draw it, and no new region competes with the art. The
/// badge is gold like the printed label, the marker is red, the locked chip is cyan like the Backstage light.
/// </para>
/// <para>
/// <b>What is read.</b> <see cref="VCardEffectPresentation"/> reads the tags and counters the view carries; the
/// face draws them and decides nothing. The words come from the catalogue (the marker, "Locked") or are the
/// publisher's (SNAP, ALLY, Food, PL).
/// </para>
/// </remarks>
public partial class CardFace
{
    internal static readonly Color VCardBadgeFill = new("e8c46c");
    internal static readonly Color VCardRefusedFill = new("b8423f");
    internal static readonly Color VCardLockedFill = new("2d8fb3");
    internal static readonly Color VCardGainFill = new("2f8a5b");
    internal static readonly Color VCardLossFill = new("a8433f");

    /// <summary>The chips drawn in the keyword area by the last draw, for checks: (text, fill colour).</summary>
    internal IReadOnlyList<string> RenderedVCardChips { get; private set; } = Array.Empty<string>();

    /// <summary>The token chips drawn by the last draw, for checks.</summary>
    internal IReadOnlyList<string> RenderedVCardTokens { get; private set; } = Array.Empty<string>();

    /// <summary>
    /// Draws the VCard badges into <paramref name="area"/> when the card carries VCard tags; false otherwise, so the
    /// caller draws its ordinary keyword plate.
    /// </summary>
    private bool DrawVCardKeywordPlate(Font font, Rect2 area, int fontSize)
    {
        if (Card is null || VCardEffectPresentation.Read(Card) is not { } state)
        {
            RenderedVCardChips = Array.Empty<string>();
            return false;
        }
        var chips = new List<(string Text, Color Fill, Color Ink)>();
        if (VCardEffectPresentation.Badge(state) is { } badge) chips.Add((badge, VCardBadgeFill, VCardStageStyle.Navy));
        if (state.Refused) chips.Add(("⚠ " + VCardEffectPresentation.RefusedMarker(UiLocalization.Text), VCardRefusedFill, Colors.White));
        if (state.Locked) chips.Add((UiLocalization.Text("match.vcard.locked"), VCardLockedFill, Colors.White));
        var others = CardKeywordLabels.Names(Card with { Keywords = Card.Keywords.Where(keyword => !VCardEffectPresentation.IsVCardKey(keyword)).ToArray() },
            UiLocalization.Text);
        if (others.Length > 0) chips.Add((others, MatchStyle.Ink, Colors.White));
        RenderedVCardChips = chips.Select(chip => chip.Text).ToArray();
        DrawChipRow(font, area, fontSize, chips);
        return true;
    }

    /// <summary>
    /// Draws a VTuber's tokens as chips into <paramref name="area"/> ("PL +1", "Food 2"), with the counters of no
    /// VCard key after them; false when the card carries no VCard token.
    /// </summary>
    private bool DrawVCardTokenChips(Font font, Rect2 area, int fontSize)
    {
        if (Card is null || !Card.Counters.Any(counter => VCardEffectPresentation.IsVCardKey(counter.Type)))
        {
            RenderedVCardTokens = Array.Empty<string>();
            return false;
        }
        var chips = VCardEffectPresentation.Chips(Card.Counters).Select(chip => (chip.Text,
                chip.Tone switch { VCardEffectPresentation.ChipTone.Gain => VCardGainFill, VCardEffectPresentation.ChipTone.Loss => VCardLossFill, _ => MatchStyle.Ink },
                Colors.White))
            .Concat(VCardEffectPresentation.OtherCounters(Card.Counters).Select(counter => ($"{counter.Type} ×{counter.Amount}", MatchStyle.Ink, Colors.White)))
            .ToList();
        RenderedVCardTokens = chips.Select(chip => chip.Item1).ToArray();
        if (chips.Count == 0) return true;
        DrawChipRow(font, area, fontSize, chips);
        return true;
    }

    /// <summary>The labels a held card shows about its effect, drawn by the last draw, for checks.</summary>
    internal IReadOnlyList<string> RenderedVCardHints { get; private set; } = Array.Empty<string>();

    /// <summary>
    /// What the card does in one or two words, on the lowest strip of a phone's hand: the printed text lies below the
    /// screen's edge there, so without them every card has to be held to know it. A card without an effect shows none.
    /// </summary>
    private void DrawVCardHints(Font font)
    {
        if (!InHand || !DeviceUi.IsMobile) { RenderedVCardHints = Array.Empty<string>(); return; }
        var hints = VCardCardText.Hints(Card!.OracleText, UiLocalization.Text);
        RenderedVCardHints = hints.Select(hint => hint.Text).ToArray();
        if (hints.Count == 0) return;
        const float top = 116, height = 27;
        DrawChipRow(font, new Rect2(9, top, ReadableWidth(9, top, 222), height), 19, hints.Select(hint => (hint.Text,
            hint.Tone switch { VCardCardText.HintTone.Gain => VCardGainFill, VCardCardText.HintTone.Attack => VCardLossFill, _ => MatchStyle.Ink }, Colors.White)).ToList());
    }

    /// <summary>One or two rows of rounded chips inside the area; what does not fit ends in an explicit "…".</summary>
    private void DrawChipRow(Font font, Rect2 area, int fontSize, IReadOnlyList<(string Text, Color Fill, Color Ink)> chips)
    {
        const float gap = 4, padding = 6;
        var height = fontSize + 8f;
        var rows = Math.Max(1, (int)((area.Size.Y + gap) / (height + gap)));
        var x = area.Position.X; var y = area.Position.Y; var row = 0;
        for (var index = 0; index < chips.Count; index++)
        {
            var (text, fill, ink) = chips[index];
            var available = area.End.X - x;
            var width = font.GetStringSize(text, fontSize: fontSize).X + padding * 2;
            if (width > available && x > area.Position.X && row + 1 < rows)
            {
                row++; x = area.Position.X; y += height + gap; available = area.Size.X;
            }
            if (width > available)
            {
                // Never let DrawString clip silently: shorten whole characters and mark the cut.
                var fitted = text;
                while (fitted.Length > 1 && font.GetStringSize(fitted + "…", fontSize: fontSize).X + padding * 2 > available)
                    fitted = fitted[..^1];
                text = fitted.Length < text.Length ? fitted.TrimEnd() + "…" : fitted;
                width = Math.Min(available, font.GetStringSize(text, fontSize: fontSize).X + padding * 2);
                if (width < 18) return;
            }
            var chip = new Rect2(x, y, width, height);
            using (var style = new StyleBoxFlat { BgColor = fill with { A = .96f }, BorderColor = MatchStyle.Ink with { A = .8f } })
            {
                style.SetCornerRadiusAll(5); style.SetBorderWidthAll(1);
                DrawStyleBox(style, chip);
            }
            DrawString(font, new Vector2(x + padding, y + height - 5), text, HorizontalAlignment.Left, width - padding * 2 + 2, fontSize, ink);
            x += width + gap;
            if (x >= area.End.X - 10 && index + 1 < chips.Count)
            {
                if (row + 1 >= rows) return;
                row++; x = area.Position.X; y += height + gap;
            }
        }
    }
}
