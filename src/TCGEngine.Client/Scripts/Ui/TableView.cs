// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Ui;
using TCGEngine.Core;

namespace TCGEngine.Client.Ui;

/// <summary>
/// The table: opponents above, the stack, the board, and this player's hand below.
/// </summary>
/// <remarks>
/// <para>
/// <b>Read from a PlayerView and nothing else.</b> The table has no access to a MatchState and
/// cannot compute anything. If a card is on the table, the server put it in the view; if a card is
/// not, the table does not know it exists. That is what makes "the opponent's hand is hidden"
/// true here rather than true somewhere in the engine - there is nothing here to leak from.
/// </para>
/// <para>
/// <b>Zones are positioned by the server's own naming, not guessed.</b> A zone this viewer cannot
/// see is drawn as a count, never as an empty row of card backs: an opponent's hand shows "7
/// cards", and a card back for each would be a shape the player learns to read positions from.
/// </para>
/// <para>
/// <b>Everything is a Control.</b> No 3D, no shaders yet. A spatial table in Godot 4 with a
/// perspective camera and real card meshes is a different project than a layout that reads well;
/// building the layout first means the 3D version has something to be a version of.
/// </para>
/// </remarks>
public partial class TableView : Control
{
    private readonly PlayerView _sicht;
    private readonly Action<GameAction> _senden;
    private readonly Action<DecisionId, string> _entscheiden;
    private readonly IReadOnlyDictionary<CardInstanceId, CardView> _karten;

    public TableView(
        PlayerView sicht,
        Action<GameAction> senden,
        Action<DecisionId, string> entscheiden,
        int turnSecondsLeft = -1,
        int turnLimitSeconds = 0,
        bool undoMoeglich = false,
        string? undoBeschreibung = null,
        Action? undoAusfuehren = null)
    {
        _sicht = sicht;
        _senden = senden;
        _entscheiden = entscheiden;
        _karten = sicht.AllKnownCards.ToDictionary(c => c.Id);
        _rest = turnSecondsLeft;
        _limit = turnLimitSeconds;
        _undoMoeglich = undoMoeglich;
        _undoText = undoBeschreibung ?? UiLocalization.Text("match.table_view.undo_default");
        _undoAusfuehren = undoAusfuehren;
    }

    private readonly bool _undoMoeglich;
    private readonly string _undoText;
    private readonly Action? _undoAusfuehren;

    /// <summary>Seconds left, as last reported by the server, or -1 when the room has no limit.</summary>
    private int _rest;

    /// <summary>The room's limit, so the header can show the total beside the remainder.</summary>
    private int _limit;

    /// <summary>When the number on screen was last set. The label ticks, the server does not.</summary>
    private double _seitLetzterView;

    /// <summary>The label, once it exists, so _Process has something to write into.</summary>
    private Label? _uhr;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);

        var hintergrund = new ColorRect { Color = ArenaTheme.TableDark };
        hintergrund.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(hintergrund);

        var spalte = new VBoxContainer();
        spalte.SetAnchorsPreset(LayoutPreset.FullRect);
        spalte.AddThemeConstantOverride("separation", 6);
        AddChild(spalte);

        spalte.AddChild(Kopfzeile());

        var mitte = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        mitte.AddThemeConstantOverride("separation", 12);
        spalte.AddChild(mitte);

        // Opponents, top to bottom, whoever is not this player.
        var gegner = new VBoxContainer { CustomMinimumSize = new Vector2(240, 0) };
        gegner.AddThemeConstantOverride("separation", 8);
        mitte.AddChild(gegner);

        foreach (var spieler in _sicht.Players.Where(p => p.Id != _sicht.Viewer))
            gegner.AddChild(OpponentCard(spieler));

        // The board and the stack in the middle.
        var brett = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        brett.AddThemeConstantOverride("separation", 6);
        mitte.AddChild(brett);

        brett.AddChild(StackZeile());
        brett.AddChild(ZonenZeile());
        brett.AddChild(EntscheidungsZeile());

        // This player's hand along the bottom.
        spalte.AddChild(HandZeile());
    }

    // ------------------------------------------------------------------ header

    private Control Kopfzeile()
    {
        var kopf = new PanelContainer { CustomMinimumSize = new Vector2(0, 40) };
        kopf.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = ArenaTheme.TableLight,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        });

        var zeile = new HBoxContainer();
        kopf.AddChild(zeile);

        var onTurn = _sicht.Players.FirstOrDefault(p => p.Id == _sicht.ActivePlayer);
        var prioritaet = _sicht.Players.FirstOrDefault(p => p.Id == _sicht.PriorityPlayer);

        // Player names and the phase are supplied words; only the frame around them is the catalogue's.
        var amZug = onTurn.DisplayName.Length > 0 ? onTurn.DisplayName : "-";
        var vorrang = prioritaet.DisplayName;
        var links = new Label
        {
            Text = vorrang.Length > 0
                ? UiLocalization.Text("match.table_view.header_priority", _sicht.TurnNumber, _sicht.Phase, amZug, vorrang)
                : UiLocalization.Text("match.table_view.header", _sicht.TurnNumber, _sicht.Phase, amZug),
            AutoTranslateMode = AutoTranslateModeEnum.Disabled,
        };
        links.AddThemeFontSizeOverride("font_size", ArenaTheme.FontNormal);
        links.AddThemeColorOverride("font_color", ArenaTheme.TextPrimary);
        zeile.AddChild(links);

        var platz = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        zeile.AddChild(platz);

        // The clock, if the room has one. It sits opposite the turn so a player reads "2:13 left"
        // next to whose move it is, rather than hunting for it.
        if (_limit > 0)
        {
            _uhr = new Label { Text = UhrText(_rest) };
            _uhr.AddThemeFontSizeOverride("font_size", ArenaTheme.FontNormal);
            _uhr.AddThemeColorOverride("font_color", UhrFarbe(_rest));
            zeile.AddChild(_uhr);
        }

        if (_undoMoeglich && _undoAusfuehren is not null)
        {
            // Undo rewrites the game for everybody at the table, so it says what it does rather
            // than being a bare icon. A player who cannot see what a button undoes will not press
            // it, and if they press it by accident they undo the other player's turn as well.
            var undo = new Button { Text = UiLocalization.Text("match.table_view.undo", _undoText), AutoTranslateMode = AutoTranslateModeEnum.Disabled };
            undo.AddThemeColorOverride("font_color", ArenaTheme.Warning);
            undo.Pressed += () => _undoAusfuehren();
            zeile.AddChild(undo);
        }

        var knopf = new Button { Text = "match.table_view.back_to_room" };
        knopf.Pressed += () => Senden(new PassPriorityAction { Player = _sicht.Viewer });
        zeile.AddChild(knopf);

        return kopf;
    }

    // ------------------------------------------------------------------ clock

    /// <summary>
    /// Ticks the clock between server views.
    /// </summary>
    /// <remarks>
    /// <b>Counting down locally, and the server still decides.</b> The number on screen is
    /// presentation: it is this player's own clock, which only this client can see, and a number
    /// that jumps only when somebody else acts looks broken. The server re-sends the real value
    /// with every view, so the next one overwrites whatever this computed - the local count can be
    /// wrong and cannot matter, because it is never the source of a forfeit.
    /// </remarks>
    /// <remarks>
    /// <b>Only while the reader is on their own turn.</b> The server only starts the clock for a
    /// seat that is waiting on a human, and it only sends that seat a number. Counting down
    /// otherwise would show a player losing time they are not spending.
    /// </remarks>
    public override void _Process(double delta)
    {
        if (_uhr is null || _rest < 0)
            return;

        _seitLetzterView += delta;

        if (_seitLetzterView < 1)
            return;

        _seitLetzterView -= 1;
        _rest = Math.Max(0, _rest - 1);
        _uhr.Text = UhrText(_rest);
        _uhr.AddThemeColorOverride("font_color", UhrFarbe(_rest));
    }

    /// <summary>"2:13", or "2:13 / 5:00" when the room has a total worth showing beside it.</summary>
    private string UhrText(int rest)
    {
        var kurz = $"{rest / 60}:{rest % 60:00}";

        return _limit > 0 ? $"{kurz} / {_limit / 60}:{_limit % 60:00}" : kurz;
    }

    /// <summary>
    /// The clock's colour: calm, then urgent, then red.
    /// </summary>
    /// <remarks>
    /// <b>Red at and below a tenth of the limit.</b> The number is what a player acts on, and colour
    /// is what a player notices while looking at the board. Thresholds are relative to the limit so
    /// a five-minute and a ten-minute room warn at a comparable share of their time rather than at
    /// the same number of seconds.
    /// </remarks>
    private Color UhrFarbe(int rest) => rest switch
    {
        <= 30 => ArenaTheme.Danger,
        _ when _limit > 0 && rest <= _limit / 10 => ArenaTheme.Warning,
        _ => ArenaTheme.TextPrimary,
    };

    // ------------------------------------------------------------------ opponents

    private Control OpponentCard(PlayerViewEntry spieler)
    {
        var karte = new PanelContainer();
        karte.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = spieler.Id == _sicht.ActivePlayer ? ArenaTheme.TableMid : ArenaTheme.TableDark,
            BorderColor = spieler.Id == _sicht.ActivePlayer ? ArenaTheme.Accent : ArenaTheme.TableLight,
            BorderWidthLeft = 2,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        });

        var spalte = new VBoxContainer();
        spalte.AddThemeConstantOverride("separation", 2);
        karte.AddChild(spalte);

        var name = new Label { Text = spieler.DisplayName, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        name.AddThemeFontSizeOverride("font_size", ArenaTheme.FontNormal);
        name.AddThemeColorOverride("font_color", ArenaTheme.TextPrimary);
        spalte.AddChild(name);

        // Life, as a number and not as a bar of hearts. The number is what the rules use, and a
        // bar needs a maximum that a leader format does not have.
        var leben = new Label { Text = $"{spieler.Life}" };
        leben.AddThemeFontSizeOverride("font_size", ArenaTheme.FontLarge);
        leben.AddThemeColorOverride("font_color",
            spieler.Life <= 0 ? ArenaTheme.Danger : ArenaTheme.TextPrimary);
        spalte.AddChild(leben);

        if (spieler.HasLost)
        {
            var verloren = spieler.LossReason is { } grund
                ? new Label { Text = grund, AutoTranslateMode = AutoTranslateModeEnum.Disabled }
                : new Label { Text = "match.table_view.eliminated" };
            verloren.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
            verloren.AddThemeColorOverride("font_color", ArenaTheme.Danger);
            spalte.AddChild(verloren);
        }

        // Their hand: a count, never card backs. A row of backs would be a shape the player could
        // read positions from, and a count says exactly as much as a count should.
        var handZeile = new Label { Text = UiLocalization.Text("match.table_view.hand", spieler.HandSize) };
        handZeile.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
        handZeile.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);
        spalte.AddChild(handZeile);

        var bibliothek = ZonenFuer(spieler.Id, "library");
        if (bibliothek is not null)
        {
            var bib = new Label { Text = UiLocalization.Text("match.table_view.library", bibliothek.Count) };
            bib.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
            bib.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);
            spalte.AddChild(bib);
        }

        return karte;
    }

    // ------------------------------------------------------------------ stack and board

    private Control StackZeile()
    {
        var rahmen = new PanelContainer { CustomMinimumSize = new Vector2(0, 60) };
        rahmen.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = ArenaTheme.TableLight,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        });

        var spalte = new VBoxContainer();
        spalte.AddThemeConstantOverride("separation", 3);
        rahmen.AddChild(spalte);

        var titel = new Label { Text = "match.table_view.stack" };
        titel.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
        titel.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);
        spalte.AddChild(titel);

        if (_sicht.Stack.Count == 0)
        {
            var leer = new Label { Text = "match.table_view.empty" };
            leer.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
            leer.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);
            spalte.AddChild(leer);
            return rahmen;
        }

        // Top of the stack on the right, the way a stack reads: the next thing to resolve is
        // nearest the player who is about to act.
        var zeile = new HBoxContainer();
        zeile.AddThemeConstantOverride("separation", 6);
        spalte.AddChild(zeile);

        foreach (var eintrag in _sicht.Stack.AsEnumerable().Reverse())
        {
            var kasten = new PanelContainer();
            kasten.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = ArenaTheme.TableMid,
                BorderColor = ArenaTheme.Accent,
                BorderWidthLeft = 2,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 4,
                ContentMarginBottom = 4,
            });

            var beschriftung = new Label { Text = eintrag.Description };
            beschriftung.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
            beschriftung.AddThemeColorOverride("font_color", ArenaTheme.TextPrimary);
            kasten.AddChild(beschriftung);
            zeile.AddChild(kasten);
        }

        return rahmen;
    }

    private Control ZonenZeile()
    {
        var zeile = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        zeile.AddThemeConstantOverride("separation", 10);

        var battlefield = ZonenFuer(_sicht.Viewer, "battlefield");

        // The board, in the middle, tapped cards turned.
        var brett = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        brett.AddThemeConstantOverride("separation", 4);
        brett.Alignment = BoxContainer.AlignmentMode.Center;
        zeile.AddChild(brett);

        var titel = new Label { Text = "match.table_view.battlefield" };
        titel.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
        titel.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);
        brett.AddChild(titel);

        var karten = new HBoxContainer();
        karten.AddThemeConstantOverride("separation", 6);
        brett.AddChild(karten);

        var eigene = battlefield?.Cards.Select(c => new CardControl(c, _karten, verdeckt: false)).ToList()
                     ?? new List<CardControl>();

        foreach (var karte in eigene)
        {
            karte.Rotation = karte.GetNode<VBoxContainer>(".").GetChild(0) is Label l && l.Text.Length > 0
                && _karten.TryGetValue(karte.Id, out var v) && v.IsTapped
                ? Mathf.Pi / 2f
                : 0f;
            karten.AddChild(karte);
        }

        if (eigene.Count == 0)
        {
            var leer = new Label { Text = "match.table_view.empty" };
            leer.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
            leer.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);
            karten.AddChild(leer);
        }

        // Graveyard and exile on the right: counts, not faces. They matter for what a card can do,
        // and a player who needs to see one can ask.
        zeile.AddChild(Seitenzone("pile.graveyard", "graveyard", gefaehrlich: false));
        zeile.AddChild(Seitenzone("pile.exile", "exile", gefaehrlich: false));

        return zeile;
    }

    private Control Seitenzone(string titel, string zone, bool gefaehrlich)
    {
        var rahmen = new VBoxContainer { CustomMinimumSize = new Vector2(110, 0) };
        rahmen.AddThemeConstantOverride("separation", 4);

        var label = new Label { Text = titel };
        label.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
        label.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);
        rahmen.AddChild(label);

        var eigene = ZonenFuer(_sicht.Viewer, zone);
        if (eigene is null || eigene.Cards.Count == 0)
        {
            var anzahl = new Label { Text = eigene?.Count.ToString() ?? "-" };
            anzahl.AddThemeFontSizeOverride("font_size", ArenaTheme.FontLarge);
            anzahl.AddThemeColorOverride("font_color", gefaehrlich ? ArenaTheme.Danger : ArenaTheme.TextMuted);
            rahmen.AddChild(anzahl);
            return rahmen;
        }

        var liste = new HBoxContainer();
        liste.AddThemeConstantOverride("separation", 4);
        rahmen.AddChild(liste);

        foreach (var referenz in eigene.Cards.Take(5))
        {
            var klein = new PanelContainer { CustomMinimumSize = new Vector2(70, 96) };
            klein.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = ArenaTheme.CardFace,
                CornerRadiusTopLeft = 5,
                CornerRadiusTopRight = 5,
                CornerRadiusBottomLeft = 5,
                CornerRadiusBottomRight = 5,
                ContentMarginLeft = 4,
                ContentMarginRight = 4,
                ContentMarginTop = 4,
                ContentMarginBottom = 4,
            });

            var name = new Label
            {
                Text = _karten.TryGetValue(referenz.Id, out var k) ? k.Name : "?",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            name.AddThemeFontSizeOverride("font_size", 10);
            name.AddThemeColorOverride("font_color", ArenaTheme.TextOnCard);
            klein.AddChild(name);
            liste.AddChild(klein);
        }

        if (eigene.Cards.Count > 5)
        {
            var mehr = new Label { Text = $"+{eigene.Cards.Count - 5}" };
            mehr.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
            mehr.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);
            rahmen.AddChild(mehr);
        }

        return rahmen;
    }

    // ------------------------------------------------------------------ hand

    private Control HandZeile()
    {
        var rahmen = new PanelContainer { CustomMinimumSize = new Vector2(0, ArenaTheme.CardHeight + 24) };
        rahmen.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = ArenaTheme.TableLight,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 10,
            ContentMarginBottom = 10,
        });

        var spalte = new VBoxContainer();
        spalte.AddThemeConstantOverride("separation", 4);
        rahmen.AddChild(spalte);

        var hand = ZonenFuer(_sicht.Viewer, "hand");
        var titel = new Label { Text = UiLocalization.Text("match.table_view.hand_title", hand?.Count ?? 0) };
        titel.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
        titel.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);
        spalte.AddChild(titel);

        var spielfeld = new HBoxContainer();
        spielfeld.AddThemeConstantOverride("separation", ArenaTheme.HandOverlap / 2);
        spalte.AddChild(spielfeld);

        if (hand is null || hand.Cards.Count == 0)
        {
            var leer = new Label { Text = "match.table_view.no_cards" };
            leer.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);
            leer.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);
            spielfeld.AddChild(leer);
            return rahmen;
        }

        // What the server says is legal right now. The client does not work this out - a card that
        // is not in LegalActions is not playable, whatever the client thinks it could do.
        var erlaubt = new HashSet<CardInstanceId>();
        foreach (var aktion in _sicht.LegalActions.Select(a => a.Action).OfType<PlayCardAction>())
            erlaubt.Add(aktion.Card);

        foreach (var referenz in hand.Cards)
        {
            var karte = new CardControl(referenz, _karten, verdeckt: false)
            {
                IsPlayable = erlaubt.Contains(referenz.Id),
            };

            if (karte.IsPlayable)
            {
                var klick = new Button { Flat = true, Text = "" };
                klick.SetAnchorsPreset(LayoutPreset.FullRect);
                klick.Pressed += () => Senden(new PlayCardAction
                {
                    Player = _sicht.Viewer,
                    Card = referenz.Id,
                });
                karte.AddChild(klick);
            }

            spielfeld.AddChild(karte);
        }

        return rahmen;
    }

    // ------------------------------------------------------------------ decisions

    private Control EntscheidungsZeile()
    {
        if (_sicht.PendingDecisions.Count == 0)
            return new Control { CustomMinimumSize = new Vector2(0, 0) };

        var rahmen = new PanelContainer();
        rahmen.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = ArenaTheme.Warning.Darkened(0.6f),
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 8,
            ContentMarginBottom = 8,
        });

        var spalte = new VBoxContainer();
        spalte.AddThemeConstantOverride("separation", 4);
        rahmen.AddChild(spalte);

        foreach (var entscheidung in _sicht.PendingDecisions)
        {
            var frage = new Label { Text = entscheidung.Prompt, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            frage.AddThemeFontSizeOverride("font_size", ArenaTheme.FontNormal);
            frage.AddThemeColorOverride("font_color", ArenaTheme.TextPrimary);
            spalte.AddChild(frage);

            var knoepfe = new HBoxContainer();
            knoepfe.AddThemeConstantOverride("separation", 6);
            spalte.AddChild(knoepfe);

            foreach (var option in entscheidung.Options)
            {
                var knopf = new Button { Text = option.Label.Length > 0 ? option.Label : option.Id };
                // A decision is not a GameAction: it names a question the server is holding open, and
                // the server looks the question up itself. Building an ApplyDecisionAction here
                // would need a DecisionRequest the client does not have and must not build.
                knopf.Pressed += () => _entscheiden(entscheidung.Id, option.Id);
                knoepfe.AddChild(knopf);
            }
        }

        return rahmen;
    }

    // ------------------------------------------------------------------ helpers

    private ZoneView? ZonenFuer(PlayerId spieler, string zone) =>
        _sicht.Zones.FirstOrDefault(z =>
            z.Zone.Owner == spieler && z.Zone.Kind.ToString().Equals(zone, StringComparison.OrdinalIgnoreCase));

    private void Senden(GameAction aktion) => _senden(aktion);
}
