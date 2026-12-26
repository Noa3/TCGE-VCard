// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    private sealed record PrintedBadgeLayout(string[] Lines, int FontSize, Rect2 Stats, Rect2 Counters)
    {
        public Rect2 Protected => Stats.HasArea() && Counters.HasArea() ? Stats.Merge(Counters)
            : Stats.HasArea() ? Stats : Counters;
    }
    private PrintedBadgeLayout? _printedBadgeLayout;
    private Font? _printedBadgeFont;
    private sealed record CompactBadgeLayout(string DamageText, Rect2 Damage, string CounterText, Rect2 Counters)
    {
        public Rect2 Protected => Damage.HasArea() && Counters.HasArea() ? Damage.Merge(Counters)
            : Damage.HasArea() ? Damage : Counters;
    }
    private CompactBadgeLayout? _compactBadgeLayout;
    private Font? _compactBadgeFont;

    private void InvalidateLiveBadgeLayout()
    {
        _printedBadgeLayout = null;
        _printedBadgeFont = null;
        _compactBadgeLayout = null;
        _compactBadgeFont = null;
    }

    // Compute from the current authorized card, not last frame's _Draw observation.
    // Cache native font measurements until SetCard changes the visible appearance.
    internal Rect2 LiveBadgeProtectionBounds
    {
        get
        {
            if (!Revealed || Card is null) return default;
            if (DisplayMode == CardDisplayMode.Compact) return CompactBadges(ThemeDB.FallbackFont).Protected;
            var stats = PreservesPrintedLayout ? PrintedBadges(ThemeDB.FallbackFont).Protected : default;
            var keywords = FullKeywordBounds;
            return stats.HasArea() && keywords.HasArea() ? stats.Merge(keywords) : stats.HasArea() ? stats : keywords;
        }
    }

    private PrintedBadgeLayout PrintedBadges(Font font)
    {
        if (_printedBadgeLayout is not null && ReferenceEquals(_printedBadgeFont, font)) return _printedBadgeLayout;
        var lines = Array.Empty<string>();
        var fontSize = 16;
        var statsBounds = default(Rect2);
        if (CardCombatStats.Text(Card) is { } stats)
        {
            // In a fan the badge stands left, inside what the next card leaves visible; out of a fan as before.
            var maximumWidth = Math.Min(212, ReadableRight(60) - 18);
            var detail = Card!.Damage > 0 ? $"−{Card.Damage}" : null;
            var live = detail is null ? stats : $"{stats}  {detail}";
            while (fontSize > 12 && font.GetStringSize(live, fontSize: fontSize).X > maximumWidth) fontSize--;
            // Preserve every digit and the separate damage row when the combined value cannot fit.
            lines = font.GetStringSize(live, fontSize: fontSize).X <= maximumWidth ? new[] { live }
                : (Fanned && stats.Contains(" · ", StringComparison.Ordinal) ? stats.Split(" · ", 2, StringSplitOptions.TrimEntries) : new[] { stats })
                    .Concat(detail is null ? [] : new[] { detail }).ToArray();
            var width = Math.Min(Math.Max(94, maximumWidth), Math.Max(Fanned ? 40 : 94, lines.Max(line => font.GetStringSize(line, fontSize: fontSize).X) + 8));
            statsBounds = new Rect2(Fanned || PictureIsWholeCard ? 10 : RenderSize.X - 10 - width, 42, width, 8 + 18 * lines.Length);
        }
        var counters = Card!.Counters.Count > 0
            ? new Rect2(10, Math.Max(72, statsBounds.End.Y + 4), RenderSize.X - 20, 22) : default;
        _printedBadgeFont = font;
        return _printedBadgeLayout = new PrintedBadgeLayout(lines, fontSize, statsBounds, counters);
    }

    private CompactBadgeLayout CompactBadges(Font font)
    {
        if (_compactBadgeLayout is not null && ReferenceEquals(_compactBadgeFont, font)) return _compactBadgeLayout;
        return CreateCompactBadges(font);
    }

    private CompactBadgeLayout CreateCompactBadges(Font font)
    {
        // Keep the measuring lambda's captured font off the warmed cache-hit path.
        var damageText = Card!.Damage > 0 ? $"−{Card.Damage}" : "";
        var damage = default(Rect2);
        if (damageText.Length > 0)
        {
            var width = Mathf.Max(50, font.GetStringSize(damageText, fontSize: 17).X + 6);
            damage = new Rect2(219 - width, 42, width, 27);
        }
        var counterText =
            VCardEffectPresentation.IsVCardCard(Card) && Card.Counters.Any(counter => VCardEffectPresentation.IsVCardKey(counter.Type))
            ? VCardEffectPresentation.CounterSummary(Card.Counters) :
            CardCounterLabels.Compact(Card.Counters, value => font.GetStringSize(value, fontSize: 14).X);
        var counters = counterText.Length == 0 ? default : new Rect2(16, 73,
            Math.Clamp(MathF.Ceiling(font.GetStringSize(counterText, fontSize: 14).X) + 18, 64, 208), 24);
        _compactBadgeFont = font;
        return _compactBadgeLayout = new CompactBadgeLayout(damageText, damage, counterText, counters);
    }
}
