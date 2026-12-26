// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>A band across the table that says whose turn begins, for about a second. Never clickable, never in the way of input.</summary>
public partial class TurnSplash : Control
{
    private const float In = .20f, Out = .28f;
    private Label _title = null!, _turn = null!;
    private PanelContainer _band = null!;
    private StyleBoxFlat _plate = null!;
    private float _age, _hold;
    public bool Showing => Visible;
    public string Caption => Visible ? _title.Text : "";
    public int TotalShown { get; private set; }

    public override void _Ready()
    {
        Name = "TurnSplash"; MouseFilter = MouseFilterEnum.Ignore; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _band = new PanelContainer { Name = "Band", MouseFilter = MouseFilterEnum.Ignore };
        _plate = new StyleBoxFlat { BgColor = new Color(UiLook.Now.SplashPlate), BorderWidthTop = 2, BorderWidthBottom = 2,
            ContentMarginTop = 14, ContentMarginBottom = 16, ShadowColor = new Color(0, 0, 0, .45f), ShadowSize = 18 };
        _band.AddThemeStyleboxOverride("panel", _plate);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0); _band.AddChild(column);
        _turn = Line(column, "Turn", 15); _title = Line(column, "Title", 44);
        FrontendStyle.Inscribe(_title, 700, 2);
        AddChild(_band); Visible = false; SetProcess(false); SetProcessInput(false);
    }

    private static Label Line(VBoxContainer column, string name, int size)
    {
        // A player's name is their own words, not a catalogue key.
        var label = new Label { Name = name, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore,
            AutoTranslateMode = AutoTranslateModeEnum.Disabled, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        label.AddThemeFontSizeOverride("font_size", size); column.AddChild(label); return label;
    }

    /// <summary>Whether a new turn began between two views of the same seat in a running match.</summary>
    public static bool Begins(PlayerView? before, PlayerView now) => before is not null && before.Viewer == now.Viewer
        && now.Outcome is null && now.ActivePlayer.IsValid
        && (now.TurnNumber > before.TurnNumber || now.TurnNumber == before.TurnNumber && now.ActivePlayer != before.ActivePlayer);

    public void Announce(PlayerView view, MatchPresentationProfile profile, Rect2 table)
    {
        var own = view.ActivePlayer == view.Viewer;
        var accent = own ? profile.PriorityTable ? MatchStyle.Gold : new Color(profile.Accent) : MatchStyle.Muted;
        _title.Text = own ? UiLocalization.Text("match.turn.splash_own")
            : UiLocalization.Text("match.turn.splash_other", view.Players.FirstOrDefault(player => player.Id == view.ActivePlayer)?.DisplayName ?? "");
        _turn.Text = UiLocalization.Text("match.turn.splash_number", view.TurnNumber);
        _title.AddThemeColorOverride("font_color", own ? accent.Lightened(.25f) : MatchStyle.Text);
        _turn.AddThemeColorOverride("font_color", MatchStyle.Muted);
        _plate.BorderColor = accent with { A = .8f };
        _band.Size = new Vector2(table.Size.X, _band.GetCombinedMinimumSize().Y);
        _band.Position = new Vector2(table.Position.X, table.Position.Y + table.Size.Y * .40f - _band.Size.Y / 2);
        _band.PivotOffset = _band.Size / 2;
        _age = 0; _hold = own ? .75f : .45f; Visible = true; TotalShown++;
        Paint(); SetProcess(true); SetProcessInput(true);
    }

    /// <summary>A player who already acts has seen it: the band leaves at once, and the input goes where it was going.</summary>
    public override void _Input(InputEvent @event)
    {
        if (!Visible || _age >= In + _hold) return;
        if (@event is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true, Echo: false } or InputEventScreenTouch { Pressed: true })
            _age = Math.Max(_age, In + _hold);
    }

    public override void _Process(double delta)
    {
        _age += Math.Min((float)delta, 1 / 30f);
        if (_age >= In + _hold + Out) { Dismiss(); return; }
        Paint();
    }

    private void Paint()
    {
        var arrive = Mathf.Clamp(_age / In, 0, 1); arrive = 1 - Mathf.Pow(1 - arrive, 3);
        var leave = Mathf.Clamp((_age - In - _hold) / Out, 0, 1);
        _band.Modulate = new Color(1, 1, 1, arrive * (1 - leave));
        _band.Scale = new Vector2(1, Mathf.Lerp(.35f, 1, arrive) * (1 - .4f * leave));
        // The words drift through the band, so the eye catches a movement and not only a box.
        _title.SelfModulate = Colors.White; ((Control)_title.GetParent()).Position = new Vector2(Mathf.Lerp(-60, 0, arrive) + 60 * leave * leave, _plate.ContentMarginTop);
    }

    public void Dismiss() { Visible = false; SetProcess(false); SetProcessInput(false); }

    public override void _ExitTree() { SetProcess(false); _plate?.Dispose(); }
}
