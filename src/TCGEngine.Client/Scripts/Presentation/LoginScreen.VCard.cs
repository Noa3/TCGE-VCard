// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client;

namespace TCGEngine.Client.Presentation;

/// <summary>The entry menu when the application is the VCard edition (<see cref="UiLook.VCardOnly"/>): one game, every way into it.</summary>
/// <remarks>The controls keep the names, events and guards of the shared menu; only what they show is this edition's.</remarks>
public partial class LoginScreen
{
    /// <summary>The player asked for the device options (visuals, sound, display) outside a match.</summary>
    public event Action? OptionsRequested;

    /// <summary>The player asked for the window about the card pictures: how far they are, and the switch.</summary>
    public event Action? PictureLoadingRequested;

    private void BuildVCardMenu()
    {
        _menu = FrontendStyle.Column(12); _menu.MouseFilter = MouseFilterEnum.Ignore; AddChild(_menu);
        var plate = new TextureRect
        {
            Name = "NamePlate", Texture = FrontendStyle.EditionArt("name-plate"), CustomMinimumSize = new Vector2(0, 118),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspect,
            MouseFilter = MouseFilterEnum.Ignore, AccessibilityName = "TCGE VCard",
        };
        _menu.AddChild(plate);
        _menu.AddChild(Spring());
        _quickVCard = Picture("QuickVCardMatch", "vcard/tile-quick", "quick_vcard.title", "frontend.menu.vcard_help", 36, 168);
        _quickVCard.TooltipText = "quick_vcard.help"; _menu.AddChild(_quickVCard);
        _quickVCard.Pressed += () => { if (Ready(_quickVCard)) QuickVCardRequested?.Invoke(); };
        var build = FrontendStyle.Row(12); _menu.AddChild(build);
        _lesson = Picture("OpenLesson", "vcard/tile-lesson-1", "frontend.menu.learn", "", 24, 128);
        _lesson.TooltipText = "frontend.menu.learn_help"; build.AddChild(_lesson);
        _lesson.Pressed += () => LessonRequested?.Invoke();
        var workshop = Picture("OpenDeckWorkshop", "vcard/tile-decks", "frontend.menu.decks", "", 24, 128);
        workshop.TooltipText = "frontend.menu.decks_help"; build.AddChild(workshop);
        workshop.Pressed += () => DeckBuilderRequested?.Invoke();
        var others = FrontendStyle.Row(12); _menu.AddChild(others);
        _openOnline = Picture("OpenOnline", "vcard/tile-online", "frontend.menu.online", "", 24, 128);
        _openOnline.TooltipText = OnlineHelpKey; _openOnline.ToggleMode = true; others.AddChild(_openOnline);
        _openOnline.Pressed += () => { if (_online.Visible) CloseOnline(); else OpenOnline(); };
        var replays = Picture("OpenReplays", "vcard/tile-replays", "frontend.menu.replays", "", 24, 128);
        replays.TooltipText = "frontend.menu.replays_help"; others.AddChild(replays);
        replays.Pressed += () => { if (Ready(replays)) ReplaysRequested?.Invoke(); };
        _menu.AddChild(Spring());
        var settings = FrontendStyle.Row(12); _menu.AddChild(settings);
        var language = Localization.UiLocalization.LanguageChoice();
        FrontendStyle.StyleField(language);
        language.CustomMinimumSize = new Vector2(200, 42); language.TooltipText = "settings.language";
        settings.AddChild(language);
        _host = Quiet("StartLocalServer", "frontend.menu.host", UiActionGlyph.Host); settings.AddChild(_host);
        _host.TooltipText = "frontend.menu.host_help";
        _host.Pressed += () => HostRequested?.Invoke();
        var options = Quiet("OpenOptions", "frontend.menu.options", UiActionGlyph.Menu); settings.AddChild(options);
        options.TooltipText = "frontend.menu.options_help";
        options.Pressed += () => { if (IsInsideTree() && !IsQueuedForDeletion() && options.IsVisibleInTree()) OptionsRequested?.Invoke(); };
        // Two short rows: one row of all of them is wider than the menu and would pull the pictures above along with it.
        settings = FrontendStyle.Row(12); _menu.AddChild(settings);
        var donate = DonateButton(); FrontendStyle.OnPicture(donate); settings.AddChild(donate);
        // In the row's free middle, not in a row of its own: on a phone that one pushed the last row off the screen.
        var middle = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore }; settings.AddChild(middle);
        if (VCardPictureFeed.Allowed)
        {
            var progress = new PictureProgressLine(); middle.AddChild(progress);
            progress.Pressed += () => { if (Ready(progress)) PictureLoadingRequested?.Invoke(); };
        }
        // Which release this is: a report about a fault needs it. The full client names no version and shows none.
        var release = ProjectSettings.GetSetting("application/config/version", "").AsString();
        if (release.Length > 0)
        {
            var version = FrontendStyle.Text(release, 14, MatchStyle.Muted); version.Name = "Version";
            version.AutoTranslateMode = AutoTranslateModeEnum.Disabled; version.VerticalAlignment = VerticalAlignment.Center;
            FrontendStyle.OnPicture(version, framed: false);
            settings.AddChild(version);
        }
        var quit = Quiet("QuitClient", "frontend.menu.quit", UiActionGlyph.Quit); settings.AddChild(quit);
        quit.Pressed += () => { if (IsInsideTree() && !IsQueuedForDeletion() && quit.IsVisibleInTree()) QuitRequested?.Invoke(); };
    }

    private static Control Spring() => new() { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };

    private static MenuTile Picture(string name, string picture, string title, string detail, int size, int height) =>
        new(name, picture, title, detail, size) { CustomMinimumSize = new Vector2(0, height) };

    private static Button Quiet(string name, string text, UiActionGlyph glyph)
    {
        var button = FrontendStyle.Action(text); button.Name = name;
        FrontendStyle.StyleQuiet(button); FrontendStyle.OnPicture(button); UiActionGlyphs.Apply(button, glyph);
        return button;
    }
}
