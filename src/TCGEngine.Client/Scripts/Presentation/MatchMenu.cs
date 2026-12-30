// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>A local modal, not a pause command. Only the room controls whether a match is waiting.</summary>
public partial class MatchMenu : Control
{
    private PanelContainer _panel = null!;
    private Control _stand = null!;
    private VBoxContainer _body = null!;
    private Label _status = null!;
    private string _page = "home";
    private ClientPreferences _preferences = new();
    private CardDisplayMode _cards;
    private bool _backs;
    private double _displayRemaining;
    private DisplayServer.WindowMode _oldMode;
    private Vector2I _oldSize, _oldPosition;
    private Label? _countdown;
    private AudioStreamPlayer _testSound = null!;
    private const string TestSound = "res://Assets/Audio/vcard/arrival.wav";
    public event Action<bool>? OpenChanged;
    public event Action? ConcedeRequested;
    public event Action<ClientPreferences>? PreferencesChanged;
    private Error _deviceError, _cardModeError, _cardBackError;
    private ClientPreferences _savedDevice = new();
    private enum Category { Visual, Audio, Device }
    private OptionButton? _qualityChoice;
    private readonly List<Action> _formattedCaptions = new();
    public event Action<CardDisplayMode>? CardModeChanged;
    public event Action<bool>? CustomBacksChanged;
    public event Action<bool>? SpiritModelsChanged;
    public bool SpiritModels { get; private set; }
    /// <summary>The match's starting state from the saved preference; raises no change event.</summary>
    public void RestoreSpiritModels(bool enabled) => SpiritModels = enabled;
    /// <summary>Whether the Visuals page offers the combat-step setting; the match screen sets it for priority tables.</summary>
    public bool CombatStepsSettingShown { get; set; }
    public bool IsOpen => Visible;
    public bool CanConcede { get; set; } = true;
    /// <summary>True when the main menu opened this: only the device's options, nothing of a running match.</summary>
    public bool OutsideMatch { get; set; }
    /// <summary>What the controls page describes; the match screen sets it before opening the menu.</summary>
    public MatchControlsGuide.Situation ControlsSituation { get; set; }
    // True when F1 opened the controls page: Esc and F1 then close the menu instead of going to its home page.
    private bool _controlsDirect;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop;
        using var veil = ResourceLoader.Load<PackedScene>("res://Scenes/Match/ModalVeil.tscn", cacheMode: ResourceLoader.CacheMode.Ignore);
        var shade = veil.Instantiate<ColorRect>(); UiLook.DressVeil(shade);
        AddChild(shade); shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // The menu sits under a CanvasLayer, which ends the theme the application hands down: the edition's theme is set here.
        Theme = UiLook.ControlTheme;
        // In a match the table keeps the authored size and only this menu grows on a phone; outside, the whole window does.
        _stand = new Control { Name = "MenuStand", MouseFilter = MouseFilterEnum.Ignore }; AddChild(_stand);
        _panel = new PanelContainer { Name = "MenuPanel" }; _stand.AddChild(_panel);
        MatchStyle.AddBox(_panel, "panel", new Color(UiLook.Now.MenuPanel), MatchStyle.Gold.Darkened(.18f), 24);
        _body = new VBoxContainer(); _body.AddThemeConstantOverride("separation", 12); _panel.AddChild(_body);
        _testSound = new AudioStreamPlayer(); AddChild(_testSound);
        Resized += Layout;
        Hide(); SetProcess(false); SetProcessInput(false);
    }

    public void Open(ClientPreferences preferences, CardDisplayMode cards, bool backs, bool controls = false)
    {
        _preferences = preferences; _cards = cards; _backs = backs;
        if (_deviceError == Error.Ok)
        {
            using var config = new ConfigFile();
            if (config.Load(ClientPreferences.Path) == Error.Ok) _savedDevice = ClientPreferences.Load();
        }
        _page = "home"; Show(); SetProcess(true); SetProcessInput(true); OpenChanged?.Invoke(true);
        _controlsDirect = controls;
        if (controls) Controls(); else if (OutsideMatch) Options(Category.Visual); else Home();
        UiMotion.Reveal(_panel);
    }

    /// <summary>Opens the menu with the saved device preferences (scripted pictures of the menu's pages).</summary>
    public void OpenWithSavedPreferences() => Open(ClientPreferences.Load(), CardDisplayMode.Compact, false);

    public void Close()
    {
        if (_displayRemaining > 0) RevertDisplay();
        Hide(); SetProcess(false); SetProcessInput(false); _testSound.Stop(); OpenChanged?.Invoke(false);
    }

    private void Page(string title, string subtitle, string page)
    {
        _page = page;
        _qualityChoice = null; _formattedCaptions.Clear();
        foreach (var child in _body.GetChildren()) { _body.RemoveChild(child); child.QueueFree(); }
        _body.AddChild(MatchStyle.Label(UiLook.Now.Brand, 12, MatchStyle.Gold));
        _body.AddChild(MatchStyle.Label(title, 30));
        var help = MatchStyle.Label(subtitle, 14, MatchStyle.Muted); help.AutowrapMode = TextServer.AutowrapMode.WordSmart; _body.AddChild(help);
        _body.AddChild(new HSeparator());
        _status = MatchStyle.Label("", 13, MatchStyle.Danger); _status.Name = "PreferenceStatus"; _status.AutowrapMode = TextServer.AutowrapMode.WordSmart; _body.AddChild(_status); RefreshSaveStatus();
        Layout();
    }

    private Button Button(Container parent, string name, string text, Action action, bool primary = false)
    {
        var button = MatchStyle.Button(text, primary); button.Name = name; parent.AddChild(button);
        button.Pressed += () => { if (CanUse(button)) action(); }; return button;
    }

    private bool CanUse(Control source) => IsInsideTree() && !IsQueuedForDeletion() && IsVisibleInTree()
        && IsInstanceValid(source) && !source.IsQueuedForDeletion() && source.IsVisibleInTree()
        && _body.IsAncestorOf(source) && source is not BaseButton { Disabled: true };

    private void Home()
    {
        var returningFromOptions = IsOpen && _page == "options";
        var returningFromControls = IsOpen && _page == "controls";
        Page("match.menu.title", "match.menu.live", "home");
        var resume = Button(_body, "Resume", "match.menu.resume", Close, true);
        var options = Button(_body, "Options", "match.menu.options", () => Options(Category.Visual));
        // The page lists keys and mouse gestures: a phone has neither (a keyboard's F1 still opens it).
        Button? controls = null;
        if (!DeviceUi.IsMobile)
        {
            controls = Button(_body, "Controls", "match.menu.controls", () => { _controlsDirect = false; Controls(); });
            controls.TooltipText = "match.menu.controls_tooltip";
        }
        var gap = new Control { CustomMinimumSize = new Vector2(0, 18) }; _body.AddChild(gap);
        var concede = Button(_body, "Concede", "match.menu.concede", ConfirmConcede); concede.Disabled = !CanConcede;
        concede.AddThemeColorOverride("font_color", MatchStyle.Danger);
        var note = MatchStyle.Label("match.menu.disconnect_note", 13, MatchStyle.Muted);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart; _body.AddChild(note);
        Focus(returningFromOptions ? options : returningFromControls && controls is not null ? controls : resume);
    }

    /// <summary>The keys and gestures of the match, as far as they apply to <see cref="ControlsSituation"/>.</summary>
    private void Controls()
    {
        Page("match.menu.controls", "match.menu.controls_help", "controls");
        var scroll = new ScrollContainer { Name = "ControlsScroll", FollowFocus = true, SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        _body.AddChild(scroll);
        var list = new VBoxContainer { Name = "ControlsList", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 7); scroll.AddChild(list);
        foreach (var section in MatchControlsGuide.For(ControlsSituation))
        {
            var title = MatchStyle.Label(section.Title, 13, MatchStyle.Gold);
            if (list.GetChildCount() > 0) title.CustomMinimumSize = new Vector2(0, 26);
            title.VerticalAlignment = VerticalAlignment.Bottom;
            list.AddChild(title);
            foreach (var line in section.Lines)
            {
                var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14);
                var keys = new HFlowContainer { CustomMinimumSize = new Vector2(212, 0) };
                keys.AddThemeConstantOverride("h_separation", 5); keys.AddThemeConstantOverride("v_separation", 4);
                foreach (var key in line.Keys) keys.AddChild(KeyCap(key));
                row.AddChild(keys);
                var text = MatchStyle.Label(line.Text, 14);
                text.AutowrapMode = TextServer.AutowrapMode.WordSmart; text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                text.VerticalAlignment = VerticalAlignment.Center;
                row.AddChild(text);
                list.AddChild(row);
            }
        }
        Focus(Button(_body, "ControlsBack", "match.decision.previous", Home));
    }

    /// <summary>A key or gesture drawn as a key cap; catalogue keys are translated, printed keys are shown as they are.</summary>
    private static PanelContainer KeyCap(string key)
    {
        var cap = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        MatchStyle.AddBox(cap, "panel", new Color(UiLook.Now.MenuCap), MatchStyle.Gold.Darkened(.35f), 0);
        var box = (StyleBoxFlat)cap.GetThemeStylebox("panel");
        box.ContentMarginLeft = box.ContentMarginRight = 8; box.ContentMarginTop = box.ContentMarginBottom = 3;
        box.BorderWidthBottom = 2;
        var label = MatchStyle.Label(key, 13, MatchStyle.Text);
        if (!key.StartsWith(MatchControlsGuide.KeyPrefix, StringComparison.Ordinal))
            label.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        cap.AddChild(label);
        return cap;
    }

    private void ConfirmConcede()
    {
        if (!CanConcede) return;
        Page("match.menu.confirm_title", "match.menu.confirm_note", "concede");
        var cancel = Button(_body, "CancelConcede", "match.menu.confirm_cancel", Home, true);
        Button(_body, "ConfirmConcede", "match.menu.confirm_accept", () => { if (CanConcede) { Close(); ConcedeRequested?.Invoke(); } });
        Focus(cancel);
    }

    private void Options(Category category)
    {
        Page("match.menu.options", "match.menu.options_help", "options");
        var tabs = new HBoxContainer(); _body.AddChild(tabs);
        Button? selectedTab = null;
        foreach (var (id, key) in new[] { (Category.Visual, "match.menu.visual"), (Category.Audio, "match.menu.audio"), (Category.Device, "match.menu.device") })
        {
            var tab = Button(tabs, id + "Category", key, () => { if (id != category) Options(id); }, id == category);
            tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (id == category) selectedTab = tab;
        }
        var scroll = new ScrollContainer { Name = "OptionsScroll", FollowFocus = true, SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        _body.AddChild(scroll);
        var settings = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        settings.AddThemeConstantOverride("separation", 10); scroll.AddChild(settings);
        switch (category)
        {
            case Category.Visual: VisualOptions(settings); break;
            case Category.Audio: AudioOptions(settings); break;
            case Category.Device: DeviceOptions(settings); break;
        }
        Button(_body, "OptionsBack", OutsideMatch ? "match.menu.close_options" : "match.decision.previous", OutsideMatch ? Close : Home);
        RefreshOptionCaptions(); Focus(selectedTab!);
    }

    private void DeviceOptions(VBoxContainer settings)
    {
        if (!DeviceUi.IsMobile)
        {
            var window = Select("WindowMode", "match.menu.windowed", "match.menu.fullscreen");
            window.Select(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen ? 1 : 0); Row(settings, "match.menu.window_mode", window);
            var resolution = Select("Resolution", "1280 × 720", "1600 × 900", "1920 × 1080", "1920 × 1200", "2560 × 1440", "3440 × 1440");
            var sizes = new[] { new Vector2I(1280,720), new(1600,900), new(1920,1080), new(1920,1200), new(2560,1440), new(3440,1440) };
            var current = DisplayServer.WindowGetSize(); var index = Array.IndexOf(sizes, current);
            resolution.Select(index >= 0 ? index : 2); resolution.Disabled = window.Selected == 1;
            window.ItemSelected += i => { if (CanUse(window)) resolution.Disabled = i == 1; };
            Row(settings, "match.menu.resolution", resolution);
            Button(settings, "ApplyDisplay", "match.menu.test_display", () => TestDisplay(window.Selected == 1, sizes[resolution.Selected]));
            // Wayland leaves the order of windows to the desktop: a switch there would do nothing.
            if (DisplayServer.GetName() != "Wayland")
            {
                var top = Toggle("AlwaysOnTop", _preferences.AlwaysOnTop); Row(settings, "match.menu.always_top", top);
                top.Toggled += value => Update(top, p => p with { AlwaysOnTop = value });
            }
            var notifications = Toggle("TurnNotifications", _preferences.TurnNotifications); Row(settings, "match.menu.notifications", notifications);
            notifications.Toggled += value => Update(notifications, p => p with { TurnNotifications = value });
        }
        var chatIdle = new SpinBox { Name = "ChatIdleSeconds", MinValue = 5, MaxValue = 120, Step = 5, Value = _preferences.ChatIdleSeconds };
        Row(settings, "match.menu.chat_delay", chatIdle);
        chatIdle.ValueChanged += value => Update(chatIdle, p => p with { ChatIdleSeconds = (int)value });
        var chatTransparency = new SpinBox { Name = "ChatIdleTransparencyPercent", MinValue = 0, MaxValue = 95, Step = 1, Value = _preferences.ChatIdleTransparencyPercent };
#if GODOT4_9_OR_GREATER
        chatTransparency.Format = "%d%%";
#else // the Mac package is made with Godot 4.8
        chatTransparency.Suffix = "%";
#endif
        Row(settings, "match.menu.chat_opacity", chatTransparency);
        chatTransparency.TooltipText = "match.menu.chat_help";
        chatTransparency.ValueChanged += value => Update(chatTransparency, p => p with { ChatIdleTransparencyPercent = (int)value });
        if (!DeviceUi.IsMobile)
        {
            var vsync = Toggle("Vsync", _preferences.Vsync); Row(settings,"VSync", vsync);
            vsync.Toggled += value => Update(vsync, p => p with { Vsync = value });
        }
        var fps = Select("FpsLimit", "match.menu.fps_display", "60", "120", "144", "240", "match.menu.unlimited");
        var caps = new[] { ClientPreferences.FpsOfDisplay,60,120,144,240,0 }; fps.Select(Array.IndexOf(caps, _preferences.Fps)); Row(settings,"match.menu.fps",fps);
        fps.ItemSelected += i => { if (i >= 0 && i < caps.Length) Update(fps, p => p with { Fps = caps[i] }); };
    }

    private void VisualOptions(VBoxContainer settings)
    {
        var quality = _qualityChoice = Select("MenuQuality", "settings.visual.quality.0", "settings.visual.quality.1", "settings.visual.quality.2", "settings.visual.quality.3"); quality.Select(_preferences.Quality); Row(settings,"match.menu.quality", quality);
        quality.ItemSelected += i => { if (i is >= 0 and <= 3) Update(quality, p => p with { Quality = (int)i }); };
        var advanced = Button(settings, "AdvancedGraphics", "match.menu.graphics.open", AdvancedGraphics);
        advanced.TooltipText = "match.menu.graphics.help";
        // An edition whose game brings its own table has no table design to choose.
        if (UiLook.Edition?.DefaultTable is null)
        {
            // Retain just the captions, not every alternative scene and its textures, in the menu.
            var themes = TableTheme.Ids.Select(id => TableTheme.Read(id).Caption).ToArray();
            var style = Select("MenuTableTheme", themes);
            for (int i = 0; i < themes.Length; i++)
            {
                style.SetItemMetadata(i, TableTheme.Ids[i]);
                if (TableTheme.Ids[i] == _preferences.TableStyle) style.Select(i);
            }
            Row(settings, "match.menu.table_theme", style);
            _formattedCaptions.Add(() =>
            {
                for (int i = 0; i < themes.Length; i++) style.SetItemText(i, UiLocalization.Text(themes[i]));
            });
            style.ItemSelected += i =>
            {
                if (i >= 0 && i < themes.Length) Update(style, p => p with { TableStyle = TableTheme.Ids[(int)i] });
            };
        }
        var motion = Toggle("MenuMotion", _preferences.ReducedMotion); Row(settings,"settings.visual.motion",motion);
        motion.TooltipText = "settings.visual.help";
        motion.Toggled += value => Update(motion, p => p with { ReducedMotion = value });
        var foil = Toggle("MenuFoil", _preferences.FoilEffects); Row(settings, "match.menu.foil", foil);
        foil.TooltipText = "match.menu.foil_help";
        foil.Toggled += value => Update(foil, p => p with { FoilEffects = value });
        var holo = Select("MenuVCardHolo", "match.menu.vcard_holo.off", "match.menu.vcard_holo.subtle", "match.menu.vcard_holo.full");
        holo.Select(_preferences.VCardHolo); Row(settings, "match.menu.vcard_holo", holo);
        holo.TooltipText = "match.menu.vcard_holo_help";
        holo.ItemSelected += i => { if (i is >= 0 and <= 2) Update(holo, p => p with { VCardHolo = (int)i }); };
        if (!OutsideMatch)
        {
            var cards = Select("MenuCardMode", "match.menu.compact", "match.menu.full"); cards.Select((int)_cards); Row(settings,"match.menu.table_cards",cards);
            cards.ItemSelected += i => { if (!CanUse(cards) || i is < 0 or > 1) return; _cards = (CardDisplayMode)i; CardModeChanged?.Invoke(_cards); };
            AddGameVisualRows(settings);
            var backs = Toggle("MenuCustomBacks", _backs); Row(settings,"match.menu.custom_backs",backs);
            backs.Toggled += value => { if (!CanUse(backs)) return; _backs = value; CustomBacksChanged?.Invoke(value); };
        }
        AddPictureRows(settings);
        // Priority tables only: the client passes for the player in an empty combat step.
        if (CombatStepsSettingShown && !OutsideMatch)
        {
            var skip = Toggle("MenuSkipCombatSteps", _preferences.SkipEmptyCombatSteps); Row(settings, "match.menu.skip_combat", skip);
            skip.TooltipText = "match.menu.skip_combat_help";
            skip.Toggled += value => Update(skip, p => p with { SkipEmptyCombatSteps = value });
        }
        // Last on purpose: the default is to act on the cards, and this is the way back for list players.
        if (OutsideMatch) return;
        var classic = Toggle("MenuClassicActions", _preferences.ClassicActionList); Row(settings, "match.menu.classic_actions", classic);
        classic.TooltipText = "match.menu.classic_actions_help";
        classic.Toggled += value => Update(classic, p => p with { ClassicActionList = value });
    }

    private void AudioOptions(VBoxContainer settings)
    {
        VolumeRow("MasterVolume", "match.menu.volume", _preferences.Volume, (p, v) => p with { Volume = v });
        VolumeRow("EffectsVolume", "match.menu.effects", _preferences.EffectsVolume, (p, v) => p with { EffectsVolume = v });
        VolumeRow("MusicVolume", "match.menu.music", _preferences.MusicVolume, (p, v) => p with { MusicVolume = v });
        // An edition whose game brings its own table has no background noise under its music, so there is nothing to set.
        if (UiLook.Edition?.DefaultTable is null) VolumeRow("AmbienceVolume", "match.menu.ambience", _preferences.AmbienceVolume, (p, v) => p with { AmbienceVolume = v });
        var mute = Toggle("Mute", _preferences.Muted); Row(settings, "match.menu.mute", mute);
        mute.Toggled += value => Update(mute, p => p with { Muted = value });
        Button(settings, "TestSound", "match.menu.test_sound", PlayTestSound);

        void VolumeRow(string name, string caption, float level, Func<ClientPreferences, float, ClientPreferences> set)
        {
            var slider = new HSlider { Name = name, MinValue = 0, MaxValue = 100, Step = 1, Value = level * 100,
                CustomMinimumSize = new Vector2(230, 36) };
            var label = MatchStyle.Label("", 14, MatchStyle.Muted); Row(settings, label, slider);
            void Refresh() => label.Text = UiLocalization.Text(caption, (int)slider.Value);
            _formattedCaptions.Add(Refresh);
            slider.ValueChanged += v => { if (CanUse(slider)) { Refresh(); Update(slider, p => set(p, (float)v / 100)); } };
        }
    }

    private static OptionButton Select(string name, params string[] options)
    {
        var button = new OptionButton { Name = name, CustomMinimumSize = new Vector2(230, DeviceUi.IsMobile ? 48 : 36) };
        foreach (var option in options) button.AddItem(option);
        FrontendStyle.StyleField(button);
        return button;
    }
    private static CheckButton Toggle(string name, bool value) => new() { Name = name, ButtonPressed = value, CustomMinimumSize = new Vector2(230, DeviceUi.IsMobile ? 48 : 36) };
    /// <summary>Rows of the visual settings that only one game's table has (its figures over the cards).</summary>
    partial void AddGameVisualRows(VBoxContainer settings);
    /// <summary>Rows of the visual settings about the card pictures, where the edition loads them in the background.</summary>
    partial void AddPictureRows(VBoxContainer settings);

    private static void Row(VBoxContainer parent, string text, Control control) => Row(parent, MatchStyle.Label(text,14,MatchStyle.Muted), control);
    private static void Row(VBoxContainer parent, Label label, Control control)
    {
        var row = new HBoxContainer(); label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        row.AddChild(label); row.AddChild(control); parent.AddChild(row);
    }
    internal void RefreshOptionCaptions()
    {
        if (_qualityChoice is { } choice && IsInstanceValid(choice))
            for (var i = 0; i < choice.ItemCount; i++) choice.SetItemText(i, UiLocalization.Text("settings.visual.quality." + i));
        foreach (var refresh in _formattedCaptions) refresh();
    }

    internal void SetCardModeSaveResult(Error error) { _cardModeError = error; RefreshSaveStatus(); }
    internal void SetCardBackSaveResult(Error error) { _cardBackError = error; RefreshSaveStatus(); }
    internal void RefreshSaveStatus()
    {
        if (_status is null || !IsInstanceValid(_status)) return;
        var error = _deviceError != Error.Ok ? _deviceError : _cardModeError != Error.Ok ? _cardModeError : _cardBackError;
        _status.Visible = error != Error.Ok;
        _status.Text = error == Error.Ok ? "" : UiLocalization.Text("settings.visual.save_failed", error);
    }

    private void Update(Control source, Func<ClientPreferences, ClientPreferences> change)
    {
        if (CanUse(source)) ApplyPreference(change);
    }

    private void ApplyPreference(Func<ClientPreferences, ClientPreferences> change)
    {
        // Renderer previews are session-only. Change just the requested fields in the saved device record.
        using var config = new ConfigFile();
        if (_deviceError == Error.Ok && config.Load(ClientPreferences.Path) == Error.Ok)
            _savedDevice = ClientPreferences.Load();
        _savedDevice = change(_savedDevice);
        _preferences = change(_preferences); _preferences.ApplyDevice(); PreferencesChanged?.Invoke(_preferences);
        _deviceError = _savedDevice.Save(); RefreshSaveStatus();
    }
    private void TestDisplay(bool fullscreen, Vector2I size)
    {
        _oldMode = DisplayServer.WindowGetMode(); _oldSize = DisplayServer.WindowGetSize(); _oldPosition = DisplayServer.WindowGetPosition();
        _displayRemaining = 15;
        DisplayServer.WindowSetMode(fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        if (!fullscreen)
        {
            var usable = DisplayServer.ScreenGetUsableRect();
            DisplayServer.WindowSetSize(new Vector2I(Math.Min(size.X,usable.Size.X),Math.Min(size.Y,usable.Size.Y)));
            DisplayServer.WindowSetPosition(usable.Position + (usable.Size - DisplayServer.WindowGetSize()) / 2);
        }
        Page("match.menu.keep_title", "match.menu.keep_note", "display");
        _countdown = MatchStyle.Label("",16,MatchStyle.Gold); _body.AddChild(_countdown);
        var keep = Button(_body,"KeepDisplay","match.menu.keep",() =>
        {
            _displayRemaining = 0; var actual = DisplayServer.WindowGetSize();
            ApplyPreference(p => p with { Fullscreen = fullscreen, Width = actual.X, Height = actual.Y }); Options(Category.Device);
        },true);
        Button(_body,"RevertDisplay","match.menu.revert",() => { RevertDisplay(); Options(Category.Device); }); Focus(keep);
    }
    private void RevertDisplay()
    {
        _displayRemaining = 0;
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(_oldSize);
        DisplayServer.WindowSetPosition(_oldPosition); DisplayServer.WindowSetMode(_oldMode);
    }
    private void PlayTestSound()
    {
        // A sound of the match at the level it has there: a tone made for the test would say nothing about the match.
        _testSound.Stream ??= ResourceLoader.Load<AudioStream>(MatchAudio.Preferred(TestSound["res://Assets/Audio/".Length..], TestSound));
        _testSound.VolumeDb = MatchAudio.VoiceLevel(_preferences.EffectsVolume);
        _testSound.Play();
    }
    private void Layout()
    {
        if (_panel is null) return;
        var tall = _page is "options" or "controls" or "graphics";
        var scale = OutsideMatch ? 1 : DeviceUi.MenuScale(GetWindow()); var room = Size / scale;
        _stand.Scale = Vector2.One * scale; _stand.Size = room;
        _panel.Size = new Vector2(Math.Min(tall ? 660 : 460, room.X - 32), tall ? Math.Min(650, room.Y - 32) : 0);
        _panel.Position = (room - _panel.Size) / 2;
    }
    private void Focus(Button button)
    {
        Callable.From(() =>
        {
            if (IsInstanceValid(button) && button.IsInsideTree() && !button.IsQueuedForDeletion() && button.IsVisibleInTree())
                button.GrabFocus();
        }).CallDeferred();
        CallDeferred(MethodName.Layout);
    }
    public override void _Process(double delta)
    {
        Layout();
        if (_displayRemaining <= 0) return;
        _displayRemaining -= delta;
        if (_countdown is not null && IsInstanceValid(_countdown)) _countdown.Text = UiLocalization.Text("match.menu.countdown", (int)Math.Ceiling(_displayRemaining));
        if (_displayRemaining <= 0) { RevertDisplay(); Options(Category.Device); }
    }
    /// <summary>Escape and the system's Back: from a page to the menu's first one, from there out of the menu.</summary>
    internal void StepBack()
    {
        if (_page == "display") { RevertDisplay(); Options(Category.Device); }
        else if (_page == "graphics") Options(Category.Visual);
        else if (_page == "home" || _page == "controls" && _controlsDirect || OutsideMatch && _page == "options") Close(); else Home();
    }

    public override void _Input(InputEvent @event)
    {
        if (!IsInsideTree() || IsQueuedForDeletion() || !IsVisibleInTree()) return;
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            StepBack(); GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F1 })
        {
            // F1 shows the controls from anywhere in the menu and closes them again; a display test is left to finish.
            if (_page == "controls") Close();
            else if (_page != "display") { _controlsDirect = false; Controls(); }
            GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventKey { Pressed: true, Keycode: Key.Tab } tab)
        {
            var controls = Descendants(_body).Where(c => c.IsVisibleInTree() && c.FocusMode == FocusModeEnum.All && c is not BaseButton { Disabled: true }).ToArray();
            if (controls.Length > 0)
            {
                var current = Array.IndexOf(controls, GetViewport().GuiGetFocusOwner());
                controls[(current + (tab.ShiftPressed ? controls.Length-1 : 1)) % controls.Length].GrabFocus();
            }
            GetViewport().SetInputAsHandled();
        }
    }
    private static IEnumerable<Control> Descendants(Node node)
    {
        foreach (var child in node.GetChildren()) { if (child is Control c) yield return c; foreach (var nested in Descendants(child)) yield return nested; }
    }
    public override void _ExitTree() { if (_displayRemaining > 0) RevertDisplay(); }
}
