// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private MatchMenu _menu = null!;
    private ClientPreferences _preferences = new();
    private Button _menuButton = null!;
    // Whether the classic rail's menu button was framed for the keyboard when it opened the menu.
    private bool _menuOpenedFramed = true;
    public event Action? ConcedeRequested;
    public bool MenuOpen => _menu is not null && _menu.IsOpen;
    private bool GameplayBlocked => MenuOpen || HistoryOpen || _presence?.WaitingForReconnect == true;

    private void CreateMenu()
    {
        _preferences = ClientPreferences.Load();
        var layer = new CanvasLayer { Layer = 20 }; AddChild(layer);
        _menu = new MatchMenu { Name = "MatchMenu" }; layer.AddChild(_menu);
        _spiritModelsEnabled = _preferences.CardMiniatures && !ClientPreferences.IsVisualCheck;
        _menu.RestoreSpiritModels(_spiritModelsEnabled);
        _menuButton = MatchStyle.Button("match.menu.open"); _menuButton.Name = "MatchMenuButton";
        _menuButton.TooltipText = "match.menu.open_tooltip";
        UiActionGlyphs.Apply(_menuButton, UiActionGlyph.Menu);
        var rail = GetNode<VBoxContainer>("Rail/Content"); rail.AddChild(_menuButton);
        _menuButton.Pressed += OpenMenu;
        BackKey.Leaves(_menuButton); BackKey.Leaves(_menu);
        CreatePresence();
        // Keep the current game state first unless the server is waiting for a player.
        rail.MoveChild(rail.GetNode<Control>("Turn"), 0);
        rail.MoveChild(_presencePanel, 0);
        // Keep turn, stack, decision and confirmation together. Utilities stay one click away;
        // move the existing controls, preserving focus owners, signals and stable NodePaths.
        var divider = new HSeparator { Name = "UtilityDivider", MouseFilter = MouseFilterEnum.Ignore };
        rail.AddChild(divider);
        foreach (var utility in new[] { "MatchMenuButton", "HistoryButton" })
            rail.MoveChild(rail.GetNode<Control>(utility), -1);
        _menu.OpenChanged += opened =>
        {
            _hand.SetInteractionBlocked(GameplayBlocked);
            _soundscape.SetMenuOpen(opened);
            Cancel();
            // The classic rail gets the focus back on its menu button; the table hands it to the main button.
            if (!opened && !ReturnTableFocus(_tableMenuButton)) ReturnRailFocus(_menuButton, _menuOpenedFramed);
        };
        _menu.ConcedeRequested += () => ConcedeRequested?.Invoke();
        _menu.PreferencesChanged += value =>
        {
            if (!value.TurnNotifications || value.Muted || value.Volume <= 0 || value.EffectsVolume <= 0)
                GetNode<AudioStreamPlayer>("TurnAttentionSound").Stop();
            if (value.TableStyle != _preferences.TableStyle) ApplyTableStyle(value);
            _preferences = value; _audio.SetPreferences(value);_soundscape.SetPreferences(value); _world.Graphics = value.Graphics; OnQualitySelected(value.Quality); OnMotionToggled(value.ReducedMotion);
            if (_tablePreferenceBound) TableMode = !value.ClassicActionList;
        };
        _menu.CardModeChanged += value => OnCardDisplaySelected((int)value);
        _menu.SpiritModelsChanged += OnSpiritModelsChanged;
        _menu.CustomBacksChanged += show =>
        {
            _showCustomBacks = show;
            _world.GetNode<OpponentHands3D>("OpponentHands").SetShowCustomBacks(show);
            _menu.SetCardBackSaveResult(CardBackVisibility.Save(show));
        };
        ApplyTableStyle(_preferences);
        _world.Graphics = _preferences.Graphics; OnQualitySelected(_preferences.Quality); OnMotionToggled(_preferences.ReducedMotion);
        _preferences.ApplyDevice(); _audio.SetPreferences(_preferences);_soundscape.SetPreferences(_preferences);
    }

    private void ApplyTableStyle(ClientPreferences preferences)
    {
        var theme = TableTheme.Read(preferences.TableStyle);
        _world.SetTableStyle(theme);
        _tabletopZones.SetPocketStyle(_world.PileDockEnabled, _world.TableAccent);
        _soundscape.SetTableBank(theme.SoundBank);
    }

    public void OpenMenu() => OpenMenuAt(controls: false);

    /// <summary>Opens the menu on its controls page (F1); F1 or Esc closes it again.</summary>
    public void OpenControls() => OpenMenuAt(controls: true);

    private void OpenMenuAt(bool controls)
    {
        if (MenuOpen) return;
        _menuOpenedFramed = OpenedFramed(_menuButton);
        if (HistoryOpen) _historyPanel.Close();
        _menu.CanConcede = !_replayMode && _view is not null && _view.Outcome is null
            && _view.Players.Any(p => p.Id == _view.Viewer && !p.HasLost);
        _menu.CombatStepsSettingShown = false;
        _menu.ControlsSituation = new MatchControlsGuide.Situation(_tableMode, _replayMode,
            _view is not null && TableLayout.IsShared(_view));
        _menu.Open(_preferences with { Quality = _world.GraphicsPreset, ReducedMotion = _world.ReducedMotion }, _cardMode,
            _showCustomBacks, controls);
    }
}
