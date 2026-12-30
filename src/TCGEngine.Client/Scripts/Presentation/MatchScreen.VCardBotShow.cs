// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A bot's turn made readable: the card it just played stands large at a fixed place with one line of what happened, held while
/// the pointer rests on it or a finger presses it, and a round button at the top right switches the quick pace on for good.
/// </summary>
/// <remarks>
/// <b>Nothing here is the server's.</b> The card and the line come from two received views (<see cref="VCardBotMoves"/>), the panel
/// is the reading panel's own face and text, and the pace itself is the server's: this screen only says which one is wanted
/// (<see cref="BotSpeedChanged"/>) and, against a server that cannot change it, stops showing the card at once.
/// </remarks>
public partial class MatchScreen
{
    private PanelContainer? _botShow;
    private CardFace? _botFace;
    private Label? _botLine, _botText;
    private Button? _botFastButton;
    private Godot.Timer? _botShowTimer;
    private bool _botShowHeld;
    private CardInstanceId? _botShownCard;

    /// <summary>The player chose the quick pace (true) or the calm one; the app tells the server.</summary>
    public event Action<bool>? BotSpeedChanged;

    /// <summary>Whether the server can change the bots' pace; false against an older server (the button then only shortens what is shown).</summary>
    public bool BotSpeedOffered { get; set; }

    /// <summary>The quick pace is on, as saved on this device.</summary>
    public bool FastBots => _preferences.FastBots;

    /// <summary>Whether a bot sits at this table.</summary>
    private bool BotsPlay => _presence?.Players.Any(player => player.IsBot) == true && !_replayMode;

    /// <summary>One person against bots: the table where the pace is the player's to set.</summary>
    private bool LoneAgainstBots => BotsPlay && _presence!.Players.Count(player => !player.IsBot) == 1;

    /// <summary>A scripted check compares still pictures and keeps them as they are, unless it asks for the bot's show.</summary>
    private static bool BotShowInChecks => !UiMotion.Scripted || OS.GetCmdlineUserArgs().Contains("--bot-show");

    private bool BotShowAllowed => BotsPlay && BotShowInChecks;

    /// <summary>The panel with the bot's card, for checks.</summary>
    internal Control? BotShowPanel => _botShow is { Visible: true } ? _botShow : null;

    /// <summary>The line the panel says, for checks.</summary>
    internal string BotShowLine => _botLine?.Text ?? "";

    /// <summary>The button of the quick pace, for checks.</summary>
    internal Button? BotFastButton => _botFastButton;

    /// <summary>How long the card of a move stays: the time the server rests after it, and a little more.</summary>
    internal static double BotShowSeconds(CardView card) =>
        (BotRestPlan.Times(false, false, true, card.OracleText?.Length ?? 0, false) * .55) + .6;

    private void ObserveBotMove(PlayerView? previous, PlayerView view)
    {
        RefreshBotFastButton();
        if (!BotShowAllowed || FastBots || previous is null) { HideBotShow(); return; }
        if (view.Outcome is not null) { HideBotShow(); return; }
        if (VCardBotMoves.Between(previous, view) is { } move) ShowBotMove(move, view);
    }

    private void ShowBotMove(VCardBotMove move, PlayerView view)
    {
        EnsureBotShow();
        var phone = TouchReading;
        _botLine!.Text = UiLocalization.Text(move.Verb switch
        {
            VCardBotVerb.Attaches => "match.bot.attaches", VCardBotVerb.Evolves => "match.bot.evolves", _ => "match.bot.plays",
        }, move.Player, move.Card.Name);
        _botFace!.SetCard(move.Card);
        _botShownCard = move.Card.Id;
        var effect = VCardCardText.IsEffect(move.Card.OracleText);
        var lower = effect ? null : VCardUnder.AbilityBelow(view, move.Card);
        _botText!.Text = (effect ? VCardCardText.Read(move.Card.OracleText, CardTextLocale)
            : lower is not null ? UiLocalization.Text("match.vcard.under.ability", lower.Name) + "\n" + VCardCardText.Read(lower.OracleText, CardTextLocale) : "");
        _botText.Visible = _botText.Text.Length > 0;
        PlaceBotShow();
        _botShow!.Visible = true; _botShow.MoveToFront();
        _botShowTimer!.Start(BotShowSeconds(move.Card));
    }

    private void EnsureBotShow()
    {
        if (_botShow is not null) return;
        _botShow = new PanelContainer { Name = "BotShow", Visible = false, MouseFilter = MouseFilterEnum.Stop, ZIndex = 60 };
        MatchStyle.AddBox(_botShow, "panel", MatchStyle.Panel with { A = .96f }, MatchStyle.Gold, 12);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("separation", 14);
        _botShow.AddChild(row);
        _botFace = new CardFace { Detailed = true, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = CardFace.FaceSize, Size = CardFace.FaceSize };
        row.AddChild(_botFace);
        var words = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin }; words.AddThemeConstantOverride("separation", 10);
        row.AddChild(words);
        _botLine = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, AutoTranslateMode = AutoTranslateModeEnum.Disabled, MouseFilter = MouseFilterEnum.Ignore };
        _botLine.AddThemeColorOverride("font_color", MatchStyle.Gold);
        _botText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, AutoTranslateMode = AutoTranslateModeEnum.Disabled, MouseFilter = MouseFilterEnum.Ignore };
        words.AddChild(_botLine); words.AddChild(_botText);
        AddChild(_botShow);
        _botShowTimer = new Godot.Timer { OneShot = true }; AddChild(_botShowTimer);
        _botShowTimer.Timeout += () => { if (_botShowHeld) _botShowTimer.Start(.5); else HideBotShow(); };
        // Held while the pointer rests on it or a finger presses it.
        _botShow.MouseEntered += () => _botShowHeld = true;
        _botShow.MouseExited += () => { _botShowHeld = false; _botShowTimer.Start(1.0); };
        // A short press opens the history, where the last moves stand; a press that stays is a reader holding the card.
        _botShow.TooltipText = UiLocalization.Text("match.history.open");
        _botShow.GuiInput += input =>
        {
            var press = input switch { InputEventMouseButton { ButtonIndex: MouseButton.Left } b => (bool?)b.Pressed, InputEventScreenTouch t => t.Pressed, _ => null };
            if (press is null) return;
            if (press == true) { _botShowHeld = true; _botPressedAt = Time.GetTicksMsec(); return; }
            _botShowHeld = false; _botShowTimer!.Start(1.2);
            if (Time.GetTicksMsec() - _botPressedAt < 350 && !_historyPanel.IsOpen) { HideBotShow(); OpenHistory(); }
        };
    }

    private ulong _botPressedAt;

    /// <summary>
    /// At the left edge between the opponent's stage and the player's hand: the card, as large as the height allows, and the words
    /// beside it. It leaves the right side (the question, the symbols) and the bottom (hand, own stage) alone.
    /// </summary>
    private void PlaceBotShow()
    {
        if (_botShow is null) return;
        var phone = TouchReading;
        var height = Mathf.Clamp(Size.Y * (phone ? .52f : .40f), 190, CardFace.FaceSize.Y);
        var scale = height / CardFace.FaceSize.Y;
        _botFace!.Scale = Vector2.One * scale; _botFace.CustomMinimumSize = CardFace.FaceSize * scale;
        var font = phone ? 26 : 20;
        _botLine!.AddThemeFontSizeOverride("font_size", font + 4); _botText!.AddThemeFontSizeOverride("font_size", font);
        var textWidth = phone ? 380f : 300f;
        _botLine.CustomMinimumSize = new Vector2(textWidth, 0); _botText.CustomMinimumSize = new Vector2(textWidth, 0);
        _botShow.ResetSize();
        _botShow.Position = new Vector2(12, Mathf.Max(12, Size.Y * .06f));
    }

    private void HideBotShow()
    {
        if (_botShow is null) return;
        _botShow.Visible = false; _botShowHeld = false; _botShownCard = null; _botShowTimer?.Stop();
    }

    // ------------------------------------------------------------------ the button

    private void RefreshBotFastButton()
    {
        var wanted = LoneAgainstBots && BotShowInChecks;
        if (!wanted) { if (_botFastButton is not null) _botFastButton.Visible = false; return; }
        if (_botFastButton is null)
        {
            var side = TouchReading ? 76 : 48;
            _botFastButton = new Button { Name = "BotFast", ToggleMode = true, CustomMinimumSize = new Vector2(side, side), Size = new Vector2(side, side), FocusMode = Control.FocusModeEnum.All, ZIndex = 70 };
            _botFastButton.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
            var rail = GetNode<Control>("Rail"); rail.ItemRectChanged += PlaceBotFast; Resized += PlaceBotFast;
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus", "disabled" })
            {
                var on = state is "pressed" or "hover_pressed";
                using var style = new StyleBoxFlat { BgColor = on ? MatchStyle.Gold with { A = .95f } : MatchStyle.Panel with { A = .92f }, BorderColor = on ? Colors.White : MatchStyle.Gold };
                style.SetCornerRadiusAll(side / 2); style.SetBorderWidthAll(state == "hover" || state == "focus" ? 4 : 2);
                _botFastButton.AddThemeStyleboxOverride(state, style);
            }
            var glyph = new Control { MouseFilter = MouseFilterEnum.Ignore }; glyph.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            glyph.Draw += () =>
            {
                var s = glyph.Size; var c = s / 2; var h = s.Y * .22f; var w = s.X * .16f;
                var color = _botFastButton.ButtonPressed ? VCardStageStyle.Navy : MatchStyle.Gold;
                for (var i = -1; i <= 1; i += 2)
                {
                    var x = c.X + i * w * .9f;
                    glyph.DrawColoredPolygon([new Vector2(x - w, c.Y - h), new Vector2(x + w * .7f, c.Y), new Vector2(x - w, c.Y + h)], color);
                }
            };
            _botFastButton.AddChild(glyph);
            _botFastButton.Toggled += OnBotFastToggled;
            AddChild(_botFastButton);
        }
        _botFastButton.Visible = true; PlaceBotFast();
        _botFastButton.SetPressedNoSignal(FastBots);
        _botFastButton.TooltipText = UiLocalization.Text(FastBots ? "match.bot.fast.on" : "match.bot.fast.off");
        _botFastButton.GetChild<Control>(0).QueueRedraw();
    }

    /// <summary>
    /// In the top right corner of the table, left of the rail with the turn panel: the rail is full from its top edge down and
    /// its heading must not be squeezed or covered.
    /// </summary>
    private void PlaceBotFast()
    {
        if (_botFastButton is null) return;
        var rail = GetNode<Control>("Rail"); var side = _botFastButton.Size.X;
        _botFastButton.Position = new Vector2(Mathf.Max(0, rail.Position.X - side - 10), Mathf.Max(10, rail.Position.Y));
    }

    private void OnBotFastToggled(bool on)
    {
        _preferences = _preferences with { FastBots = on };
        if (!ClientPreferences.IsVisualCheck) _preferences.Save();
        _botFastButton!.TooltipText = UiLocalization.Text(on ? "match.bot.fast.on" : "match.bot.fast.off");
        _botFastButton.GetChild<Control>(0).QueueRedraw();
        if (on) HideBotShow();
        BotSpeedChanged?.Invoke(on);
    }

    /// <summary>Tells the server the saved choice (a match has just begun, or the connection came back).</summary>
    public void AnnounceBotSpeed() { if (LoneAgainstBots && FastBots) BotSpeedChanged?.Invoke(true); }

    private bool _botSpeedAnnounced;

    /// <summary>The presence message is what tells this screen that a bot sits at the table: the button appears, and the saved choice goes to the server once.</summary>
    private void OnPresenceForBots()
    {
        RefreshBotFastButton();
        if (_botSpeedAnnounced || !LoneAgainstBots) return;
        _botSpeedAnnounced = true; AnnounceBotSpeed();
    }
}
