// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Cards to choose from that lie nowhere on the table - a deck search, a pick from the discard pile - shown as the cards
/// themselves instead of a list of names.
/// </summary>
/// <remarks>
/// <b>Only what was offered.</b> Every card here is an option the server sent with the open question, drawn from the data
/// it disclosed for it. Clicking one selects that option; the answer still leaves with the main button.
/// </remarks>
public partial class DecisionCardShelf : Control
{
    /// <summary>One face of the shelf: the options it stands for (equal copies share a face) and its printed data.</summary>
    public sealed record Entry(IReadOnlyList<string> Options, CardView Card, bool Enabled);

    private const float SmallestFace = .62f, Gap = 14;
    private float _scale = 1;
    private readonly List<(Entry Entry, Button Button, CardFace Face, Label Badge)> _faces = new();
    private PanelContainer _panel = null!;
    private ScrollContainer _scroll = null!;
    private HFlowContainer _flow = null!;
    private Label _count = null!;
    private Button _look = null!, _back = null!;
    private object? _question;
    private Rect2 _area;

    public event Action<Entry>? Chosen;
    /// <summary>A face the pointer or the focus reached, with the side of the shelf it lies on; null when it left.</summary>
    public event Action<Entry?, bool>? Pointed;

    public int FaceCount => _faces.Count;
    /// <summary>Few cards are shown so large that their print reads by itself; only smaller faces need the reading card.</summary>
    public bool ReadsByItself => _scale >= .88f;
    /// <summary>True while the player looks at the table behind the shelf.</summary>
    public bool Folded { get; private set; }
    public Rect2 PanelRect => Folded ? new Rect2(_back.Position + Position, _back.Size) : new Rect2(_panel.Position + Position, _panel.Size);
    public Button FaceButton(int index) => _faces[index].Button;
    public Entry EntryAt(int index) => _faces[index].Entry;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; Visible = false; ZIndex = 120;
        _panel = new PanelContainer { Name = "Panel", MouseFilter = MouseFilterEnum.Stop }; AddChild(_panel);
        var content = new VBoxContainer { Name = "Content" }; content.AddThemeConstantOverride("separation", 10); _panel.AddChild(content);
        var head = new HBoxContainer { Name = "Head" }; content.AddChild(head);
        _count = MatchStyle.Label("", 15, MatchStyle.Muted); _count.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _count.SizeFlagsHorizontal = SizeFlags.ExpandFill; _count.VerticalAlignment = VerticalAlignment.Center; head.AddChild(_count);
        _look = MatchStyle.Button("match.decision.shelf.look"); _look.Name = "LookAtTable"; _look.CustomMinimumSize = new Vector2(0, 34);
        _look.AddThemeFontSizeOverride("font_size", 14); _look.Pressed += () => Fold(true); head.AddChild(_look);
        _scroll = new ScrollContainer { Name = "Scroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve }; content.AddChild(_scroll);
        _flow = new HFlowContainer { Name = "Faces", Alignment = FlowContainer.AlignmentMode.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _flow.AddThemeConstantOverride("h_separation", (int)Gap); _flow.AddThemeConstantOverride("v_separation", (int)Gap); _scroll.AddChild(_flow);
        _back = MatchStyle.Button("match.decision.shelf.back", true); _back.Name = "BackToCards"; _back.Visible = false;
        _back.Pressed += () => Fold(false); AddChild(_back);
    }

    /// <summary>Shows the cards of <paramref name="question"/> in <paramref name="area"/>; the same question only refreshes its marks.</summary>
    public void Present(object question, IReadOnlyList<Entry> entries, IReadOnlyCollection<string> selected, bool locked, Color accent, Rect2 area)
    {
        if (!ReferenceEquals(question, _question) || entries.Count != _faces.Count
            || entries.Where((entry, index) => !entry.Options.SequenceEqual(_faces[index].Entry.Options)).Any())
        {
            var first = !ReferenceEquals(question, _question);
            _question = question; Rebuild(entries);
            if (first) { Folded = false; _scroll.ScrollVertical = 0; }
        }
        MatchStyle.AddCard(_panel, accent with { A = .55f }, 16, 14);
        foreach (var (entry, button, face, badge) in _faces)
        {
            var chosen = entry.Options.Count(selected.Contains);
            button.Disabled = locked || !entry.Enabled;
            face.Selected = chosen > 0; face.Modulate = entry.Enabled ? Colors.White : new Color(.45f, .45f, .5f); face.QueueRedraw();
            badge.Text = chosen > 0 && entry.Options.Count > 1 && chosen != 1 ? FormattableString.Invariant($"\u2713 {chosen}/{entry.Options.Count}")
                : chosen > 0 ? "\u2713" : FormattableString.Invariant($"\u00d7{entry.Options.Count}");
            badge.Visible = chosen > 0 || entry.Options.Count > 1;
            PlaceBadge(button, badge);
        }
        _count.Text = UiLocalization.Text("match.decision.shelf.count", entries.Sum(entry => entry.Options.Count));
        _area = area; Visible = true; Arrange();
    }

    public void Close()
    {
        if (_question is null && !Visible) return;
        _question = null; Visible = false; Folded = false; Rebuild([]);
    }

    private void Fold(bool folded) { Folded = folded; Pointed?.Invoke(null, false); Arrange(); (folded ? _back : _look).GrabFocus(); }

    private void Rebuild(IReadOnlyList<Entry> entries)
    {
        foreach (var (_, button, _, _) in _faces) { _flow.RemoveChild(button); button.QueueFree(); }
        _faces.Clear();
        foreach (var entry in entries)
        {
            var button = new Button { Name = "Choice" + _faces.Count, MouseDefaultCursorShape = CursorShape.PointingHand,
                AutoTranslateMode = AutoTranslateModeEnum.Disabled, TooltipText = "" };
            using (var none = new StyleBoxEmpty())
                foreach (var state in new[] { "normal", "pressed", "hover_pressed", "disabled" }) button.AddThemeStyleboxOverride(state, none);
            using (var ring = new StyleBoxFlat { DrawCenter = false, BorderColor = Colors.White with { A = .9f } })
            {
                ring.SetBorderWidthAll(3); ring.SetCornerRadiusAll(6); ring.SetExpandMarginAll(4);
                button.AddThemeStyleboxOverride("hover", ring); button.AddThemeStyleboxOverride("focus", ring);
            }
            var face = new CardFace { Name = "Face", MouseFilter = MouseFilterEnum.Ignore };
            button.AddChild(face); face.SetCard(entry.Card);
            var badge = MatchStyle.Label("", 17, MatchStyle.Ink); badge.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
            using (var plate = new StyleBoxFlat { BgColor = MatchStyle.Gold, ContentMarginLeft = 9, ContentMarginRight = 9, ContentMarginTop = 1, ContentMarginBottom = 2 })
            { plate.SetCornerRadiusAll(11); badge.AddThemeStyleboxOverride("normal", plate); }
            button.AddChild(badge);
            var shown = entry;
            button.Pressed += () => Chosen?.Invoke(shown);
            button.MouseEntered += () => Point(shown, button); button.FocusEntered += () => Point(shown, button);
            button.MouseExited += () => Pointed?.Invoke(null, false);
            _flow.AddChild(button); _faces.Add((entry, button, face, badge));
        }
    }

    private void Point(Entry entry, Control face) =>
        Pointed?.Invoke(entry, face.GetGlobalRect().GetCenter().X < _panel.GetGlobalRect().GetCenter().X);

    private void Arrange()
    {
        Position = _area.Position; Size = _area.Size;
        _panel.Visible = !Folded; _back.Visible = Folded;
        // The largest faces that show every card at once; a long list settles for the smallest and scrolls.
        var room = _area.Size - new Vector2(60, 100); int columns = 1, rows = 1;
        for (_scale = 1; ; _scale = Math.Max(SmallestFace, _scale - .02f))
        {
            columns = Math.Max(1, (int)((room.X + Gap) / (CardFace.FaceSize.X * _scale + Gap)));
            rows = (_faces.Count + columns - 1) / columns;
            if (_scale <= SmallestFace || rows * (CardFace.FaceSize.Y * _scale + Gap) - Gap <= room.Y) break;
        }
        if (rows > 1) columns = Math.Min(columns, (_faces.Count + rows - 1) / rows); // even rows instead of one full and one with a single card
        else columns = Math.Max(1, _faces.Count);
        var area = CardFace.FaceSize * _scale;
        foreach (var (_, button, face, badge) in _faces)
        { button.CustomMinimumSize = area; face.Scale = Vector2.One * _scale; PlaceBadge(button, badge); }
        _scroll.CustomMinimumSize = new Vector2(columns * (area.X + Gap) - Gap + 16, Math.Min(rows * (area.Y + Gap) - Gap + 10, room.Y));
        _panel.Size = Vector2.Zero; var size = _panel.GetCombinedMinimumSize(); _panel.Size = size;
        _panel.Position = ((_area.Size - size) / 2).Max(Vector2.Zero);
        _back.Size = Vector2.Zero; var back = _back.GetCombinedMinimumSize() + new Vector2(28, 0); _back.Size = back;
        _back.Position = new Vector2((_area.Size.X - back.X) / 2, _area.Size.Y - back.Y);
    }

    /// <summary>The count in the face's top corner: below it lie the ATK and DEF the player compares.</summary>
    private static void PlaceBadge(Control button, Label badge)
    {
        var width = badge.GetCombinedMinimumSize().X;
        badge.Size = badge.GetCombinedMinimumSize();
        badge.Position = new Vector2(Math.Max(4, button.CustomMinimumSize.X - width - 6), 6);
    }
}
