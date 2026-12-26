// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Ui;
using TCGEngine.Core;

namespace TCGEngine.Client.Ui;

/// <summary>
/// One card on the table.
/// </summary>
/// <remarks>
/// <para>
/// <b>A control, not a texture.</b> A card is a PanelContainer with a name, a type line, a power
/// line and a body. That is deliberate even though card images are planned: a name and a stat line
/// rendered as text stay sharp at every scale, cost nothing to load, and are the only thing that
/// works before the image cache has anything in it. When images arrive they go behind this, not
/// instead of it - a card the player cannot read is worse than a card that looks plain.
/// </para>
/// <para>
/// <b>Hover enlarges rather than replaces.</b> The enlarged card is drawn in its own layer above
/// everything, so it is never clipped by the hand it sits in and never covered by the card next to
/// it.
/// </para>
/// </remarks>
public partial class CardControl : PanelContainer
{
    private readonly CardView? _karte;
    private readonly bool _verdeckt;

    public CardInstanceId Id { get; }

    /// <summary>Set when this card is a legal play for the viewer right now.</summary>
    public bool IsPlayable { get; set; }

    public CardControl(CardRefView referenz, IReadOnlyDictionary<CardInstanceId, CardView> bekannt, bool verdeckt)
    {
        Id = referenz.Id;
        _verdeckt = verdeckt;
        _karte = bekannt.TryGetValue(referenz.Id, out var k) ? k : null;

        CustomMinimumSize = new Vector2(ArenaTheme.CardWidth, ArenaTheme.CardHeight);
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", Stil());
    }

    private StyleBoxFlat Stil()
    {
        var box = new StyleBoxFlat
        {
            BgColor = _verdeckt ? ArenaTheme.CardBack : ArenaTheme.CardFace,
            BorderColor = IsPlayable ? ArenaTheme.Accent : ArenaTheme.CardBorder,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 8,
            ContentMarginBottom = 8,
        };

        // A tapped card is turned. Rotation needs a pivot in the middle, otherwise it swings around
        // a corner and the card leaves its slot.
        if (_karte?.IsTapped == true)
        {
            box.BgColor = _karte.Name.Length == 0 ? ArenaTheme.CardBack : ArenaTheme.CardFace.Darkened(0.25f);
        }

        return box;
    }

    public override void _Ready()
    {
        var spalte = new VBoxContainer();
        spalte.AddThemeConstantOverride("separation", 3);
        AddChild(spalte);

        if (_verdeckt || _karte is null)
        {
            var rueckseite = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
            rueckseite.AddThemeFontSizeOverride("font_size", ArenaTheme.FontNormal);
            spalte.AddChild(rueckseite);
            return;
        }

        var name = new Label
        {
            Text = _karte.Name,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        name.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
        name.AddThemeColorOverride("font_color", ArenaTheme.TextOnCard);
        spalte.AddChild(name);

        var farbe = new ColorRect { Color = ManaBande(_karte), CustomMinimumSize = new Vector2(0, 4) };
        spalte.AddChild(farbe);

        var typ = new Label
        {
            Text = string.Join(" · ", _karte.Types),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        typ.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall - 2);
        typ.AddThemeColorOverride("font_color", ArenaTheme.TextOnCard.Darkened(0.25f));
        spalte.AddChild(typ);

        if (IsCreature(_karte))
        {
            var kraft = new Label
            {
                Text = $"{_karte.Power}/{_karte.Toughness}",
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            kraft.AddThemeFontSizeOverride("font_size", ArenaTheme.FontNormal);
            kraft.AddThemeColorOverride("font_color", _karte.Damage > 0 ? ArenaTheme.Danger : ArenaTheme.TextOnCard);
            spalte.AddChild(kraft);
        }

        var text = new Label
        {
            Text = _karte.OracleText,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        text.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall - 3);
        text.AddThemeColorOverride("font_color", ArenaTheme.TextOnCard.Darkened(0.35f));
        spalte.AddChild(text);

        if (_karte.Counters.Count > 0)
        {
            var zaehler = new Label
            {
                Text = string.Join("  ", _karte.Counters.Select(z => $"{z.Amount} {z.Type}")),
            };
            zaehler.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall - 2);
            zaehler.AddThemeColorOverride("font_color", ArenaTheme.Accent);
            spalte.AddChild(zaehler);
        }

        // Hover: a bigger copy above everything, not a scale of this one. A scaled card is clipped
        // by its own container, and the interesting part - the text - is exactly what gets cut.
        MouseEntered += () => Hover(true);
        MouseExited += () => Hover(false);
    }

    private void Hover(bool an)
    {
        Scale = an ? new Vector2(1.18f, 1.18f) : Vector2.One;
        ZIndex = an ? 100 : 0;

        // The pivot in the middle, so the card grows around itself instead of jumping to one side.
        PivotOffset = new Vector2(ArenaTheme.CardWidth / 2, ArenaTheme.CardHeight);
    }

    private static bool IsCreature(CardView k) =>
        k.Types.Any(t => t.Contains("Creature", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The mana-identity band, from the printed types.
    /// </summary>
    /// <remarks>
    /// From types, not from a colour field: a card that has no type line at all - a pure spell -
    /// gets a neutral band, and a card that is both creature and artifact still shows one band
    /// rather than an invented second colour. This is presentation only and decides nothing.
    /// </remarks>
    private static Color ManaBande(CardView k)
    {
        foreach (var farbe in new[] { "Green", "Red", "Blue", "White", "Black" })
        {
            if (k.Types.Any(t => t.Contains(farbe, StringComparison.OrdinalIgnoreCase)))
                return farbe switch
                {
                    "Green" => ArenaTheme.ManaColours[5],
                    "Red" => ArenaTheme.ManaColours[4],
                    "Blue" => ArenaTheme.ManaColours[2],
                    "White" => ArenaTheme.ManaColours[1],
                    _ => ArenaTheme.ManaColours[3],
                };
        }

        return ArenaTheme.ManaColours[0];
    }
}
