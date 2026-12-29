// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using System.Globalization;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Shared fallback surface. The battlefield can omit rules; the hand and preview stay full.</summary>
public partial class CardFace : Control
{
    public CardView? Card { get; private set; }
    public bool Revealed { get; private set; }
    public bool Playable { get; set; }
    public bool Selected { get; set; }
    public bool Targetable { get; set; }
    public static readonly Vector2 FaceSize = new(240, 336);
    public CardDisplayMode DisplayMode { get; private set; } = CardDisplayMode.Full;
    public Vector2 RenderSize => DisplayMode == CardDisplayMode.Compact ? new Vector2(240, 240) : FaceSize;

    public void SetDisplayMode(CardDisplayMode mode)
    {
        DisplayMode = mode;
        Size = RenderSize;
        QueueRedraw();
        SurfaceChanged?.Invoke();
    }

    public void SetCard(CardView? card, bool revealed = true)
    {
        InvalidateLiveBadgeLayout();
        RenderedTitle = "";
        RenderedArtworkStatus = "";
        RenderedTitleSize = 0;
        RenderedFullKeywordLines = Array.Empty<string>();
        RenderedManaCost = ""; RenderedManaCostBounds = default;
        RenderedTypeLine = ""; RenderedTypeSize = 0;
        if (!revealed || card is null) { _parsedManaCost = null; _manaSymbols = Array.Empty<string>(); }
        Card = revealed ? card : null;
        Revealed = revealed && card is not null;
        SyncArtwork();
        SyncFoil();
        Size = RenderSize;
        MouseFilter = MouseFilterEnum.Ignore;
        QueueRedraw();
    }

    public override void _Draw()
    {
        RenderedFullKeywordLines = Array.Empty<string>();
        RenderedArtworkStatus = "";
        RenderedTypeLine = ""; RenderedTypeSize = 0;
        var font = ThemeDB.FallbackFont;
        var border = Selected ? MatchStyle.Gold : Targetable ? MatchStyle.Mint : Playable ? MatchStyle.Mint : MatchStyle.Gold.Darkened(.22f);
        if (Revealed && Card is not null && IsVCardFace) { DrawVCardFace(font, border); return; }
        DrawPhysicalFrame(border);
        if (!Revealed || Card is null)
        {
            DrawBackArtwork();
            return;
        }
        if (DisplayMode == CardDisplayMode.Compact) { DrawCompact(font, border); return; }
        if (PreservesPrintedLayout) { DrawPrintedBitmap(font, border); DrawFullCurrentKeywords(font); return; }
        if (HasCachedImage) { DrawCachedFace(font, border); DrawFullCurrentKeywords(font); return; }
        DrawTitle(font, new Vector2(16, 32), Card.Name, 208, 19, MatchStyle.Ink);
        DrawIllustration(new Rect2(15, 44, 210, 114));
        DrawLine(new Vector2(15, 167), new Vector2(225, 167), border, 1);
        DrawTypeLine(font, new Vector2(16, 188), CardTypeWords.Line(_artworkContext?.ArtworkGameId, Card.Types), 14, MatchStyle.Ink);
        var lines = Wrap(CardOracleText.Display(_explicitImageSource ? _imageGame : _artworkContext?.ArtworkGameId,
            Card.OracleText), font, 14, 208, 5);
        for (var i = 0; i < lines.Count; i++)
            DrawString(font, new Vector2(16, 211 + i * 15), lines[i], HorizontalAlignment.Left, 208, 14, MatchStyle.Ink);
        var stats = CardCombatStats.Text(Card) ?? "";
        DrawStatLine(font, new Vector2(15, 319), stats, 19, Card.Damage > 0 ? new Color("a73f35") : MatchStyle.Ink,
            Card.Damage > 0 ? $"−{Card.Damage}" : null);
        if (Playable) DrawCircle(new Vector2(25, 311), 4, new Color("278877"));
        if (Card.Counters.Count > 0 && !DrawVCardTokenChips(font, new Rect2(16, 280, 208, 19), 12))
            DrawString(font, new Vector2(16, 294), CounterSummary(Card), HorizontalAlignment.Left, 208, 13, MatchStyle.Ink);
        if (Card.IsToken) DrawString(font, new Vector2(16, 61), "TOKEN", HorizontalAlignment.Left, 90, 12, Colors.White);
        DrawFullCurrentKeywords(font);
    }

    private void DrawCompact(Font font, Color border)
    {
        var card = Card!;
        DrawIllustration(new Rect2(12, 37, 216, 153));
        DrawTitle(font, new Vector2(14, 28), card.Name, 212, 18, MatchStyle.Ink);
        if (card.IsToken)
        {
            using var tokenStyle = MatchStyle.Box(MatchStyle.Ink, border, 3);
            DrawStyleBox(tokenStyle, new Rect2(19, 44, 68, 23));
            DrawString(font, new Vector2(24, 61), "TOKEN", HorizontalAlignment.Center, 58, 12, MatchStyle.Gold);
        }
        if (CardKeywordLabels.HasLabels(card) && !DrawVCardKeywordPlate(font, new Rect2(16, 164, 208, 23), 12))
        {
            // Keep current labels readable over both bright placeholders and downloaded artwork.
            DrawRect(new Rect2(16, 164, 208, 23), MatchStyle.Ink with { A = .92f });
            DrawString(font, new Vector2(19, 181), CardKeywordLabels.Names(card, UiLocalization.Text), HorizontalAlignment.Left, 202, 12, Colors.White);
        }
        var combatStats = CardCombatStats.Text(card);
        var stats = combatStats ?? CardTypeWords.Line(_artworkContext?.ArtworkGameId, card.Types);
        if (combatStats is null) DrawTypeLine(font, new Vector2(14, 225), stats, 16, MatchStyle.Ink);
        else DrawStatLine(font, new Vector2(14, 225), stats, 29, MatchStyle.Ink);
        if (card.Damage > 0)
        {
            var layout = CompactBadges(font);
            var badgeWidth = layout.Damage.Size.X;
            using var damageStyle = MatchStyle.Box(new Color("832f37"), MatchStyle.Danger, 2);
            DrawStyleBox(damageStyle, layout.Damage);
            DrawString(font, new Vector2(222 - badgeWidth, 62), layout.DamageText, HorizontalAlignment.Center, badgeWidth - 6, 17, Colors.White);
        }
        if (card.Counters.Count > 0)
            DrawCompactCounters(font, card);
        var state = card.AttackingPlayer.HasValue ? UiLocalization.Text("card.combat.attacking")
            : card.BlockedBy.Count > 0 ? UiLocalization.Text("card.combat.blocked") : "";
        if (state.Length > 0) DrawString(font, new Vector2(14, 208), state, HorizontalAlignment.Left, 112, 11, new Color("963c37"));
        if (Playable) DrawCircle(new Vector2(23, 222), 4, new Color("278877"));
    }

    // A game's tokens may read by their printed names; every other counter keeps "{type} ×{amount}".
    private static string CounterSummary(CardView card) =>
        CounterSummary(card.Counters);
    private static string CounterSummary(IReadOnlyList<(string Type, int Amount)> counters) =>
        VCardEffectPresentation.CounterSummary(counters);

    private void Medallion(Vector2 centre, float radius, Color color)
    {
        DrawArc(centre, radius, 0, Mathf.Tau, 64, color, 1.3f, true);
        DrawArc(centre, radius - 4, 0, Mathf.Tau, 64, color with { A = .45f }, 1, true);
        Vector2[] points = { centre + new Vector2(0, -radius * .78f), centre + new Vector2(radius * .26f, 0), centre + new Vector2(0, radius * .75f), centre + new Vector2(-radius * .26f, 0), centre + new Vector2(0, -radius * .78f) };
        DrawPolyline(points, color, 1.5f, true);
        DrawLine(centre + new Vector2(-radius * .64f, radius * .25f), centre + new Vector2(radius * .64f, radius * .25f), color, 1, true);
        DrawLine(centre + new Vector2(0, -radius * .9f), centre + new Vector2(0, radius * .9f), color, 1, true);
    }

    private static List<string> Wrap(string text, Font font, int size, float width, int maxLines)
    {
        var lines = new List<string>();
        if (maxLines <= 0 || width <= 2) return lines;
        var remaining = string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var available = width - 2;
        while (remaining.Length > 0 && lines.Count < maxLines)
        {
            var end = FittingRulePrefix(remaining, font, size, available);
            if (end == remaining.Length)
            {
                lines.Add(remaining); remaining = ""; break;
            }
            // Prefer word boundaries, but never let one long token rely on DrawString clipping.
            if (end == 0)
            {
                if (font.GetStringSize("…", fontSize: size).X <= available) lines.Add("…");
                return lines;
            }
            var space = remaining.LastIndexOf(' ', end - 1, end);
            if (space > 0) end = space;
            lines.Add(remaining[..end].TrimEnd());
            remaining = remaining[end..].TrimStart();
        }
        if (remaining.Length > 0 && lines.Count > 0)
        {
            var end = FittingRulePrefix(lines[^1], font, size, available, "…");
            lines[^1] = lines[^1][..end].TrimEnd() + "…";
        }
        return lines;
    }

    private static int FittingRulePrefix(string text, Font font, int size, float width, string suffix = "")
    {
        var starts = StringInfo.ParseCombiningCharacters(text);
        if (starts.Length == 0) return 0;
        var low = 0; var high = 1;
        // Find a nearby width bound before binary search. Shaping half a large paragraph is
        // unnecessary for one card row and can hit the engine's long mixed-Unicode break bug.
        while (true)
        {
            var end = high == starts.Length ? text.Length : starts[high];
            if (font.GetStringSize(text[..end] + suffix, fontSize: size).X > width) break;
            low = high;
            if (high == starts.Length) return text.Length;
            high = high <= starts.Length / 2 ? high * 2 : starts.Length;
        }
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            var end = middle == starts.Length ? text.Length : starts[middle];
            if (font.GetStringSize(text[..end] + suffix, fontSize: size).X <= width) low = middle;
            else high = middle - 1;
        }
        return low == starts.Length ? text.Length : starts[low];
    }
}
