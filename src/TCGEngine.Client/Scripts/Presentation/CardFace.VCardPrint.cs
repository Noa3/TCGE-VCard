// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A VCard card shows its printing edge to edge, with only what changes in play laid over it.
/// </summary>
/// <remarks>
/// <para>
/// <b>The printed card is the interface.</b> Its name plate, element, effect type, picture and text are on the print, so the
/// face repeats none of them. What the print cannot know is drawn where a player looks for it: the current Power Level in
/// the disc that carries the printed one, the difference beside it, the tokens, the lock and an effect this version refuses.
/// </para>
/// <para>
/// <b>Three shapes of one face.</b> The whole print (hand, large display, live VTuber), the picture with name and level
/// (Backstage, Mascot, World in the compact display) and, without a stored picture, the same two in the element's light.
/// </para>
/// </remarks>
public partial class CardFace
{
    private static readonly Color VCardGain = new("7dffb0"), VCardLoss = new("ff8f9c");

    /// <summary>True when the stored print itself carries the name and the effect type, so the face repeats neither.</summary>
    internal bool ShowsVCardPrint => IsVCardFace && HasCachedImage && DisplayMode == CardDisplayMode.Full;

    private bool IsVCardFace => string.Equals(_explicitImageSource ? _imageGame : _artworkContext?.ArtworkGameId, "vcard", StringComparison.Ordinal);

    private Color VCardTone => VCardStageStyle.ElementColor(VCardElements.ElementOf(Card!))
        ?? (Card!.Types.Contains("World", StringComparer.Ordinal) ? VCardStageStyle.World
            : Card.Types.Contains("Support", StringComparer.Ordinal) ? VCardStageStyle.Support : VCardStageStyle.Silver);

    private void DrawVCardFace(Font font, Color border)
    {
        var card = Card!;
        var whole = new Rect2(Vector2.Zero, RenderSize);
        if (!HoloDrawsPrint)
        {
            DrawStyleBox(_edge, new Rect2(new Vector2(-3, -3), RenderSize + new Vector2(6, 10)));
            DrawRect(whole, VCardStageStyle.Navy);
        }
        RenderedTitle = card.Name;
        if (DisplayMode == CardDisplayMode.Compact) DrawVCardTile(font, whole);
        else if (CachedImage is { } print) DrawVCardWholePrint(font, print, whole);
        else DrawVCardUnprinted(font, whole);
        RenderedFullKeywordLines = DisplayMode == CardDisplayMode.Full ? RenderedVCardChips : Array.Empty<string>();
        DrawVCardUnderSign(font);
        // "You can play this" has to be seen at arm's length on a phone, so its rim is the widest.
        var rim = Playable && !Selected && !Targetable ? 9f : 4f;
        if (Selected || Targetable || Playable) DrawRect(whole.Grow(-rim / 2), border, false, rim);
    }

    /// <summary>How many cards lie under the card (its lower forms and attached Allies); 0 shows no sign.</summary>
    public int UnderCount
    {
        get => _underCount;
        set { if (_underCount == value) return; _underCount = value; QueueRedraw(); }
    }

    private int _underCount;

    /// <summary>Two cards edge to edge with the number of those underneath, in the top right corner where the print has nothing.</summary>
    private void DrawVCardUnderSign(Font font)
    {
        if (_underCount <= 0 || Turned && DisplayMode == CardDisplayMode.Compact) return;
        var origin = new Vector2(RenderSize.X - 58, 10);
        using (var back = new StyleBoxFlat { BgColor = new Color("2b4f73"), BorderColor = VCardStageStyle.Navy })
        using (var front = new StyleBoxFlat { BgColor = new Color("0c2a44"), BorderColor = VCardBadgeFill })
        {
            back.SetCornerRadiusAll(4); back.SetBorderWidthAll(2); front.SetCornerRadiusAll(4); front.SetBorderWidthAll(3);
            DrawStyleBox(back, new Rect2(origin + new Vector2(8, -6), new Vector2(26, 34)));
            DrawStyleBox(front, new Rect2(origin, new Vector2(40, 40)));
        }
        VCardBold(font, origin + new Vector2(20, 21), _underCount.ToString(CultureInfo.InvariantCulture), 24, Colors.White);
    }

    /// <summary>The print cut to the card's shape; a version with a light has it drawn behind this face already.</summary>
    private void DrawVCardWholePrint(Font font, Texture2D print, Rect2 whole)
    {
        if (!HoloDrawsPrint) DrawTextureRectRegion(print, whole, VCardPrintRegion(print, whole));
        // The printed disc sits in the middle of the upper rim; the live level covers exactly it.
        DrawVCardLevel(font, new Vector2(119, 18), 14.5f);
        DrawVCardState(font, new Rect2(14, 206, 212, 23), new Rect2(14, 178, 212, 23), printed: true);
        DrawVCardHints(font);
    }

    /// <summary>
    /// The card lies turned on the table (a locked VTuber). The square tile then turns its picture with the body and writes
    /// name, level and chips upright: a level read from the side turns an 8 into a sign for infinity.
    /// </summary>
    public bool Turned
    {
        get => _turned;
        set { if (_turned == value) return; _turned = value; QueueRedraw(); SurfaceChanged?.Invoke(); }
    }

    private bool _turned;

    /// <summary>The picture alone, its name along the foot and the level large in the corner.</summary>
    private void DrawVCardTile(Font font, Rect2 whole)
    {
        if (CachedImage is { } print) DrawTextureRectRegion(print, whole, VCardArtWindow(print.GetSize(), whole));
        else DrawVCardPlaceholder(whole);
        if (Turned)
        {
            DrawRect(whole, VCardStageStyle.Navy with { A = .34f });
            // The body lies a quarter turn clockwise; this is the quarter turn back, about the middle of the square.
            DrawSetTransform(new Vector2(0, whole.Size.Y), -Mathf.Pi / 2);
        }
        var tone = VCardTone;
        VCardShade(new Rect2(0, 158, 240, 82), 0, .94f);
        DrawRect(new Rect2(0, 236, 240, 4), tone);
        DrawRect(whole.Grow(-1.5f), tone with { A = .9f }, false, 3);
        VCardName(font, new Vector2(12, 226), 216, 20);
        DrawVCardLevel(font, new Vector2(33, 33), 26);
        DrawVCardState(font, new Rect2(12, 180, 216, 23), new Rect2(12, 153, 216, 23), printed: false);
        if (Turned) DrawSetTransform(Vector2.Zero);
    }

    /// <summary>A card whose print is not stored: the element's light, the name, the effect type and the text to read.</summary>
    private void DrawVCardUnprinted(Font font, Rect2 whole)
    {
        var card = Card!; var tone = VCardTone;
        DrawVCardPlaceholder(new Rect2(0, 0, 240, 186));
        VCardShade(new Rect2(0, 110, 240, 76), 0, .9f);
        DrawRect(new Rect2(0, 186, 240, 150), VCardStageStyle.Navy);
        DrawRect(new Rect2(0, 185, 240, 2), tone);
        DrawRect(whole.Grow(-1.5f), tone, false, 3);
        VCardName(font, new Vector2(14, 176), 212, 20);
        var lines = Wrap(VCardCardText.Read(card.OracleText, UiCatalogue.NormalizeLocale(TranslationServer.GetLocale())), font, 14, 212, 6);
        for (var i = 0; i < lines.Count; i++)
            DrawString(font, new Vector2(14, 236 + i * 17), lines[i], HorizontalAlignment.Left, 212, 14, new Color("e9f1fa"));
        DrawVCardLevel(font, new Vector2(120, 22), 18);
        DrawVCardState(font, new Rect2(12, 194, 216, 23), new Rect2(12, 126, 216, 23), printed: false);
        DrawVCardHints(font);
        RenderedTypeLine = VCardEffectPresentation.TypeLine(card, UiLocalization.Text) ?? "";
    }

    /// <summary>The level the VTuber fights with, and how far that is from its own.</summary>
    private void DrawVCardLevel(Font font, Vector2 centre, float radius)
    {
        if (CardCombatStats.VCardPowerLevel(Card!) is not { } level) return;
        var change = level.Fighting - level.Own;
        var ring = change == 0 ? Colors.White : change > 0 ? VCardGain : VCardLoss;
        DrawCircle(centre, radius + 2, VCardStageStyle.Navy, antialiased: true);
        DrawCircle(centre, radius, ring, antialiased: true);
        DrawCircle(centre, radius - 2.5f, new Color("0c2a44"), antialiased: true);
        VCardBold(font, centre, level.Fighting.ToString(CultureInfo.InvariantCulture), (int)(radius * 1.32f), ring);
        if (change == 0) return;
        var text = (change > 0 ? "+" : "−") + Math.Abs(change).ToString(CultureInfo.InvariantCulture);
        var size = (int)Math.Max(13, radius * .72f);
        var width = font.GetStringSize(text, fontSize: size).X + 14;
        var pill = new Rect2(centre.X + radius * .72f, centre.Y - size * .72f, width + radius * .3f, size * 1.44f);
        using (var style = new StyleBoxFlat { BgColor = change > 0 ? VCardGainFill : VCardLossFill, BorderColor = VCardStageStyle.Navy })
        {
            style.SetCornerRadiusAll((int)(pill.Size.Y / 2)); style.SetBorderWidthAll(1);
            DrawStyleBox(style, pill);
        }
        VCardBold(font, new Vector2(pill.End.X - width / 2, pill.GetCenter().Y), text, size, Colors.White);
        // The disc lies over the pill's round end.
        DrawArc(centre, radius, -.9f, .9f, 24, ring, 3, true);
    }

    /// <summary>Tokens and state chips; the printed effect type is repeated only where no print shows it.</summary>
    private void DrawVCardState(Font font, Rect2 state, Rect2 tokens, bool printed)
    {
        var chips = new List<(string Text, Color Fill, Color Ink)>();
        if (VCardEffectPresentation.Read(Card!) is { } read)
        {
            if (!printed && VCardEffectPresentation.Badge(read) is { } badge) chips.Add((badge, VCardBadgeFill, VCardStageStyle.Navy));
            if (read.Refused) chips.Add(("⚠ " + VCardEffectPresentation.RefusedMarker(UiLocalization.Text), VCardRefusedFill, Colors.White));
            if (read.Locked) chips.Add((UiLocalization.Text("match.vcard.locked"), VCardLockedFill, Colors.White));
        }
        RenderedVCardChips = chips.Select(chip => chip.Text).ToArray();
        if (chips.Count > 0) DrawChipRow(font, state, 13, chips);
        DrawVCardTokenChips(font, chips.Count > 0 ? tokens : state, 13);
    }

    private void VCardName(Font font, Vector2 baseline, float width, int size)
    {
        var name = Card!.Name;
        while (size > 13 && font.GetStringSize(name, fontSize: size).X > width) size--;
        while (name.Length > 2 && font.GetStringSize(name, fontSize: size).X > width) name = name[..^2].TrimEnd() + "…";
        RenderedTitle = name; RenderedTitleSize = size;
        DrawStringOutline(font, baseline, name, HorizontalAlignment.Left, -1, size, 5, VCardStageStyle.Navy);
        DrawString(font, baseline, name, HorizontalAlignment.Left, -1, size, Colors.White);
    }

    private void VCardBold(Font font, Vector2 centre, string text, int size, Color color)
    {
        var width = font.GetStringSize(text, fontSize: size).X;
        var at = new Vector2(centre.X - width / 2, centre.Y + (font.GetAscent(size) - font.GetDescent(size)) / 2);
        DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, size, 2, color);
        DrawString(font, at, text, HorizontalAlignment.Left, -1, size, color);
    }

    /// <summary>A shade of the brand navy that grows from top to bottom, so white type reads on any picture.</summary>
    private void VCardShade(Rect2 area, float top, float bottom)
    {
        var from = VCardStageStyle.Navy with { A = top }; var to = VCardStageStyle.Navy with { A = bottom };
        DrawPolygon([area.Position, new Vector2(area.End.X, area.Position.Y), area.End, new Vector2(area.Position.X, area.End.Y)], [from, from, to, to]);
    }
}
