// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A frontend menu toggle whose caption names its label and its state in the reader's language ("Private room: ON").
/// </summary>
/// <remarks>
/// <para>
/// The caption is composed from a label key and a state word, so Godot's automatic translation - which translates a
/// <c>Text</c> only when the whole text is a catalogue key - never applied to it: before this class every such toggle
/// showed the raw key and a German state in every language ("lobby.form.private_toggle: AUS", seen in the lobby's
/// create-room form). The caption is rebuilt when the button toggles and when the language changes.
/// </para>
/// <para>
/// It is also rebuilt when the state is set without the signal. <c>SetPressedNoSignal</c> does not emit
/// <c>Toggled</c>, and the create-room form restores each game format's saved switches that way, so the caption used
/// to keep the previous format's state: "Private room: ON" beside an empty box for a room that would be created public
/// (verify-client finding F2). A caller holding this type gets the caption at once (<see cref="SetPressedNoSignal"/>
/// hides the base method); one holding a plain <c>CheckBox</c> reaches the base method, which queues a redraw, and the
/// draw notification brings the caption in line before the next frame is shown.
/// </para>
/// <para>
/// A label that is not a catalogue key (a check's synthetic toggle) is shown as it is, and a catalogue that is not
/// loaded yet falls back to "label: ON/OFF" rather than printing the caption key.
/// </para>
/// </remarks>
public partial class FrontendToggle : CheckBox
{
    private const string CaptionKey = "frontend.toggle.caption";
    private const string OnKey = "frontend.toggle.on";
    private const string OffKey = "frontend.toggle.off";

    private string _labelKey = string.Empty;
    private bool _captionedPressed, _refreshQueued;

    /// <summary>The catalogue key of the label; setting it rebuilds the caption (the login screen swaps it).</summary>
    public string LabelKey
    {
        get => _labelKey;
        set { _labelKey = value; Refresh(); }
    }

    public static FrontendToggle Create(string name, string labelKey)
    {
        var toggle = new FrontendToggle { Name = name, CustomMinimumSize = new Vector2(0, 38) };
        toggle.Toggled += _ => toggle.Refresh();
        toggle.LabelKey = labelKey;
        return toggle;
    }

    /// <summary>Sets the state without emitting <c>Toggled</c> (a restored preference) and captions the new state.</summary>
    public new void SetPressedNoSignal(bool pressed)
    {
        base.SetPressedNoSignal(pressed);
        Refresh();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged) Refresh();
        // A caller holding a plain CheckBox or BaseButton reaches the base SetPressedNoSignal, which only queues a redraw.
        // The draw notification sees the state differ from the caption; setting Text while drawing would resize the
        // control in the middle of it, so the caption is rebuilt right after, before the next frame is shown.
        else if (what == NotificationDraw && _captionedPressed != ButtonPressed && !_refreshQueued)
        {
            _refreshQueued = true;
            CallDeferred(MethodName.Refresh);
        }
    }

    public void Refresh()
    {
        _refreshQueued = false;
        _captionedPressed = ButtonPressed;
        Text = Caption(_labelKey, _captionedPressed);
    }

    /// <summary>The caption a toggle with this label shows in the current language.</summary>
    public static string Caption(string labelKey, bool on) => string.Format(
        System.Globalization.CultureInfo.InvariantCulture,
        Word(CaptionKey, "{0}: {1}"),
        UiLocalization.Text(labelKey),
        on ? Word(OnKey, "ON") : Word(OffKey, "OFF"));

    private static string Word(string key, string fallback)
    {
        var text = UiLocalization.Text(key);
        return text == key ? fallback : text;
    }
}
