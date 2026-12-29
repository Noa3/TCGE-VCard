// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The coach panel of a lesson played on the real table: step counter, title, text, rule line, hint and the
/// lesson's buttons. Every game's lesson builds the same panel; the node names start with the game's prefix
/// (the lesson's own next button) so each lesson's check finds its own controls.
/// </summary>
public sealed class LessonCoach
{
    public LessonCoach(string prefix)
    {
        Panel = FrontendStyle.Surface(20, featured: true);
        Panel.Name = prefix + "Panel";
        Panel.CustomMinimumSize = new Vector2(440, 0);
        Panel.MouseFilter = Control.MouseFilterEnum.Stop;
        // Hand faces draw with z indices up to 90 (HandController); the panel sits above them and above the veil.
        Panel.ZIndex = 210;
        WindowDrag.Attach(Panel, by => { Panel.Position += by; Moved?.Invoke(); });
        var column = FrontendStyle.Column(10); Panel.AddChild(column);
        Progress = MatchStyle.Label("", 14, MatchStyle.Mint); Progress.Name = prefix + "Progress";
        Head = FrontendStyle.Row(6); column.AddChild(Head); Head.AddChild(Progress);
        Progress.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; Progress.VerticalAlignment = VerticalAlignment.Center;
        Title = MatchStyle.Label("", 24, MatchStyle.Gold); Title.Name = prefix + "Title"; column.AddChild(Title);
        Body = MatchStyle.Label("", 17); Body.Name = prefix + "Body";
        Body.AutowrapMode = TextServer.AutowrapMode.WordSmart; Body.CustomMinimumSize = new Vector2(400, 0); column.AddChild(Body);
        Rule = MatchStyle.Label("", 12, MatchStyle.Muted); Rule.Name = prefix + "Rule"; column.AddChild(Rule);
        Hint = MatchStyle.Label("", 14, MatchStyle.Gold); Hint.Name = prefix + "Hint";
        Hint.AutowrapMode = TextServer.AutowrapMode.WordSmart; Hint.CustomMinimumSize = new Vector2(400, 0); column.AddChild(Hint);
        // The texts are set already translated; Godot must not look them up a second time.
        foreach (var label in new[] { Progress, Title, Body, Hint, Rule }) label.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
        Buttons = FrontendStyle.Row(8); column.AddChild(Buttons);
        Row = FrontendStyle.Row(8); column.AddChild(Row);
        _prefix = prefix;
    }

    private readonly string _prefix;

    /// <summary>The learner moved the panel: its lesson leaves it there until the next page.</summary>
    public event Action? Moved;

    /// <summary>Narrows the panel for a small window: the text wraps in <paramref name="width"/> pixels.</summary>
    public void SetWidth(float width)
    {
        Panel.CustomMinimumSize = new Vector2(width, 0);
        Body.CustomMinimumSize = new Vector2(width - 40, 0);
        Hint.CustomMinimumSize = new Vector2(width - 40, 0);
        var small = width < 400;
        Title.AddThemeFontSizeOverride("font_size", small ? 20 : 24);
        Body.AddThemeFontSizeOverride("font_size", small ? 15 : 17);
        Panel.ResetSize();
    }

    public PanelContainer Panel { get; }
    public Label Progress { get; }
    public Label Title { get; }
    public Label Body { get; }
    public Label Rule { get; }
    public Label Hint { get; }

    /// <summary>The first row: the step counter, and small symbols at its right end.</summary>
    public HBoxContainer Head { get; }

    /// <summary>A small button in the first row that shows only a symbol; its tooltip names it.</summary>
    public Button AddSymbol(UiActionGlyph glyph, string helpKey, string name)
    {
        var button = FrontendStyle.Action(""); button.Name = _prefix + name;
        FrontendStyle.StyleQuiet(button); button.CustomMinimumSize = new Vector2(50, 42);
        button.IconAlignment = HorizontalAlignment.Center;
        SetSymbol(button, glyph, helpKey);
        Head.AddChild(button);
        return button;
    }

    /// <summary>Changes what a symbol of the first row shows and means.</summary>
    public static void SetSymbol(Button button, UiActionGlyph glyph, string helpKey)
    {
        UiActionGlyphs.Apply(button, glyph, 28); button.TooltipText = helpKey; button.AccessibilityName = helpKey;
    }

    /// <summary>The row of the page's buttons (Back, Next, Restart ...).</summary>
    public HBoxContainer Buttons { get; }

    /// <summary>The second row (Skip, Leave).</summary>
    public HBoxContainer Row { get; }

    /// <summary>A button with a catalogue key, named prefix + <paramref name="name"/>.</summary>
    public Button Add(string key, string name, bool primary = false, bool secondRow = false)
    {
        var button = FrontendStyle.Action(key, primary); button.Name = _prefix + name;
        (secondRow ? Row : Buttons).AddChild(button);
        return button;
    }
}
