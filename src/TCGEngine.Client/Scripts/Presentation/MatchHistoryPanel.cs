// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>A local, bounded reading drawer. It neither pauses the room nor sends commands.</summary>
public partial class MatchHistoryPanel : Control
{
    private const int PageSize = 30;
    private readonly MatchHistory _history = new();
    private PlayerView? _view;
    private PanelContainer _panel = null!;
    private VBoxContainer _rows = null!;
    private Label _details = null!, _status = null!;
    private int _filter, _page;
    private long? _selected;
    private bool _dirty;
    private long? _previewCard;
    private Button? _previewOrigin;
    private readonly Dictionary<Button, MatchHistoryEntry> _thumbnailCards = new();
    private static readonly PackedScene RowScene = GD.Load<PackedScene>("res://Scenes/Match/MatchHistoryRow.tscn");
    public bool IsOpen => Visible;
    public int EntryCount => _history.Entries.Count;
    internal IReadOnlyList<MatchHistoryEntry> Entries => _history.Entries;
    public event Action<bool>? OpenChanged;

    public override void _Ready()
    {
        _panel = GetNode<PanelContainer>("Panel"); _rows = GetNode<VBoxContainer>("Panel/Body/Scroll/Rows");
        _details = GetNode<Label>("Panel/Body/DetailsScroll/Details"); _status = GetNode<Label>("Panel/Body/Status");
        _details.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        GetNode<Label>("CardPreview/Content/Details/Scroll/Text").AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        MatchStyle.AddBox(_panel, "panel", new Color(UiLook.Now.HistoryPanel), MatchStyle.Gold, 16);
        foreach (var label in FindChildren("*", "Label", true, false).OfType<Label>()) label.AddThemeColorOverride("font_color", MatchStyle.Text);
        GetNode<Label>("Panel/Body/Help").AddThemeColorOverride("font_color", MatchStyle.Muted);
        var filter = GetNode<OptionButton>("Panel/Body/Tools/Filter");
        foreach (var key in new[] { "all", "stack", "resources", "cards", "server" }) filter.AddItem("match.history.filter." + key);
        foreach (var button in FindChildren("*", "Button", true, false).OfType<Button>()) StyleButton(button);
        _panel.MinimumSizeChanged += () => CallDeferred(nameof(Layout));
        Resized += Layout; SetProcessInput(false); Layout();
        _historyLocalizationReady = true;
    }

    public void Apply(PlayerView view)
    {
        var wasPreviewOpen = _previewCard.HasValue;
        _view = view;
        RefreshCardVisibility();
        RefreshHistoryScope();
        var changed = _history.Observe(view);
        if (_history.WasReset) { CloseCardPreview(); ClearRows(); _details.Text = ""; _selected = null; _page = 0; }
        _dirty |= changed;
        if (!IsOpen) return;
        var focus = GetViewport().GuiGetFocusOwner();
        var reading = wasPreviewOpen || _previewCard.HasValue || _page > 0 || GetNode<ScrollContainer>("Panel/Body/Scroll").ScrollVertical > 0
            || focus is not null && _rows.IsAncestorOf(focus);
        if (_dirty && !reading) Render();
        else
        {
            UpdateDetails();
            RefreshCardVisibility();
            if (_dirty)
            {
                SetHistoryStatus(HistoryStatus.NewEntries);
                GetNode<Button>("Panel/Body/Tools/Latest").Disabled = false;
            }
        }
    }
    public void CopyFrom(MatchHistoryPanel source)
    {
        CloseCardPreview();
        _history.CopyFrom(source._history); _view = source._view; _dirty = true; _selected = null; _page = 0;
        ClearRows(); _details.Text = ""; SetHistoryStatus(HistoryStatus.None);
    }
    /// <summary>A pass the client sent for the player (<see cref="MatchHistory.NoteAutomaticPass"/>); shown with the next view.</summary>
    public void NoteAutomaticPass(PlayerView view, string stepKey) => _dirty |= _history.NoteAutomaticPass(view, stepKey);
    public void Clear()
    {
        _history.Clear(); _view = null; _selected = null; _page = 0; _dirty = true;
        ClearRows(); _details.Text = ""; SetHistoryStatus(HistoryStatus.None);
        CloseCardPreview();
        if (IsOpen) Close();
    }
    public void Open()
    {
        if (IsOpen) return;
        Show(); Layout(); SetProcessInput(true); if (_dirty || _rows.GetChildCount() == 0) Render();
        UiMotion.Reveal(GetNode<Control>("Panel"));
        OpenChanged?.Invoke(true); var close = GetNode<Button>("Panel/Body/Header/Close"); BackKey.Leaves(close, BackKey.Dialog); close.GrabFocus();
    }
    public void Close()
    {
        if (!IsOpen) return;
        CloseCardPreview(); Hide(); SetProcessInput(false); OpenChanged?.Invoke(false);
    }
    public void OnFilterSelected(long index) { _filter = (int)index; _page = 0; _dirty = true; Render(); }
    public void ShowOlder() { _page++; _dirty = true; Render(); }
    public void ShowLatest() { _page = 0; _dirty = true; Render(); }
    private bool Included(MatchHistoryEntry entry) => _filter switch {
        1 => entry.Kind == MatchHistoryKind.Stack,
        2 => entry.Kind is MatchHistoryKind.Resource or MatchHistoryKind.Score,
        3 => entry.Kind is MatchHistoryKind.Zone or MatchHistoryKind.Combat or MatchHistoryKind.Damage,
        4 => entry.Kind is MatchHistoryKind.Server or MatchHistoryKind.Decision,
        _ => true
    };
    private void Render()
    {
        if (_view is null) return;
        _dirty = false;
        var entries = _history.Entries.Where(Included).Reverse().ToArray();
        _page = Math.Clamp(_page, 0, Math.Max(0, (entries.Length - 1) / PageSize));
        CloseCardPreview(); ClearRows();
        long batch = -1;
        foreach (var entry in entries.Skip(_page * PageSize).Take(PageSize))
        {
            if (batch != entry.Batch)
            {
                var heading = MatchStyle.Label(BatchLabel(entry), 12, MatchStyle.Gold);
                _batchCaptions.Add(heading, entry); _rows.AddChild(heading);
                batch = entry.Batch;
            }
            var color = entry.Kind switch { MatchHistoryKind.Score when entry.Delta > 0 => MatchStyle.Mint, MatchHistoryKind.Score or MatchHistoryKind.Damage => MatchStyle.Danger, MatchHistoryKind.Resource => new Color("85cfee"), MatchHistoryKind.Stack or MatchHistoryKind.Chance => MatchStyle.Gold, _ => MatchStyle.Mint };
            var row = RowScene.Instantiate<PanelContainer>();
            MatchStyle.AddBox(row, "panel", new Color(UiLook.Now.HistoryRow), color.Darkened(.45f), 8);
            var kind = row.GetNode<Label>("Content/Body/Kind"); kind.Text = KindLabel(entry.Kind); kind.AddThemeColorOverride("font_color", color);
            var button = row.GetNode<Button>("Content/Body/Title"); button.Text = RowTitle(entry);
            button.AutoTranslateMode = AutoTranslateModeEnum.Disabled; _rowTitles.Add(button, entry);
            StyleButton(button); button.AddThemeFontSizeOverride("font_size", 17);
            button.TooltipText = UiLocalization.Text("match.history.context");
            button.ToggleMode = true;
            MatchStyle.AddBox(button, "pressed", new Color(UiLook.Now.HistoryOn), MatchStyle.Press, 8);
            MatchStyle.AddBox(button, "hover_pressed", new Color(UiLook.Now.HistoryOnHover), MatchStyle.Press, 8);
            button.Pressed += () =>
            {
                if (!_rowTitles.ContainsKey(button)) return;
                SelectEntry(entry.Number);
            };
            var delta = row.GetNode<Label>("Content/Body/Delta"); delta.Visible = entry.Delta.HasValue;
            delta.Text = entry.Delta is { } amount ? DeltaLabel(amount) : "";
            if (entry.Delta is { } deltaAmount) _deltaCaptions.Add(delta, deltaAmount);
            delta.AddThemeColorOverride("font_color", entry.Delta > 0 ? MatchStyle.Mint : MatchStyle.Danger);
            var thumbnail = row.GetNode<Button>("Content/Thumbnail");
            if (entry.Card is { } id)
            {
                _thumbnailCards.Add(thumbnail, entry);
                StyleButton(thumbnail);
                thumbnail.Pressed += () => OpenCardPreview(entry.Number, thumbnail);
                var disclosed = entry.SeenCard;
                thumbnail.Visible = disclosed is not null;
                thumbnail.TooltipText = disclosed is null ? "" : UiLocalization.Text("match.history.preview.help", disclosed.Name);
                thumbnail.GetNode<CardFace>("Face").SetCard(disclosed);
            }
            _rows.AddChild(row);
        }
        if (entries.Length == 0) _rows.AddChild(MatchStyle.Label("match.history.empty", 15, MatchStyle.Muted));
        GetNode<Button>("Panel/Body/Tools/Older").Disabled = (_page + 1) * PageSize >= entries.Length;
        GetNode<Button>("Panel/Body/Tools/Latest").Disabled = _page == 0;
        SetHistoryStatus(HistoryStatus.Page);
        var first = entries.ElementAtOrDefault(_page * PageSize);
        SelectEntry(_rowTitles.Values.Any(entry => entry.Number == _selected) ? _selected : first?.Number);
        GetNode<ScrollContainer>("Panel/Body/Scroll").ScrollVertical = 0;
    }
    private void OpenCardPreview(long number, Button origin)
    {
        if (_history.Entries.FirstOrDefault(e => e.Number == number)?.SeenCard is not { } card) return;
        _previewCard = number; _previewOrigin = origin;
        var preview = GetNode<PanelContainer>("CardPreview");
        MatchStyle.AddBox(preview, "panel", MatchStyle.Panel, MatchStyle.Gold, 12);
        var face = preview.GetNode<CardFace>("Content/Face"); face.SetCard(card);
        var heading = preview.GetNode<Label>("Content/Details/Heading");
        // Shape the hidden heading at its authored column width, not its initial one-pixel width.
        heading.Size = new Vector2(Math.Max(preview.GetNode<Control>("Content/Details").CustomMinimumSize.X, heading.Size.X), heading.Size.Y);
        heading.Text = UiLocalization.Text("match.history.preview.heading", card.Name);
        preview.GetNode<Label>("Content/Details/Scroll/Text").Text = CardWords(card, withType: true);
        preview.Show(); preview.Position = new Vector2(16, 70);
        GetNode<Button>("CardPreview/Content/Details/CloseHistoryPreview").GrabFocus();
    }
    public void CloseCardPreview()
    {
        _previewCard = null; GetNode<Control>("CardPreview").Hide();
        GetNode<CardFace>("CardPreview/Content/Face").SetCard(null);
        GetNode<Label>("CardPreview/Content/Details/Heading").Text = "";
        GetNode<Label>("CardPreview/Content/Details/Scroll/Text").Text = "";
        if (_previewOrigin is not null && GodotObject.IsInstanceValid(_previewOrigin) && _previewOrigin.IsVisibleInTree()) _previewOrigin.GrabFocus();
        _previewOrigin = null;
    }
    private void RefreshCardVisibility()
    {
        if (_view is null) return;
        foreach (var (thumbnail, entry) in _thumbnailCards)
        {
            var card = entry.SeenCard;
            thumbnail.GetNode<CardFace>("Face").SetCard(card);
            thumbnail.TooltipText = card is null ? "" : UiLocalization.Text("match.history.preview.help", card.Name);
            thumbnail.Visible = card is not null;
        }
        if (_previewCard is { } number && !_history.Entries.Any(e => e.Number == number)) CloseCardPreview();
    }
    private void SelectEntry(long? number)
    {
        if (_selected != number) GetNode<ScrollContainer>("Panel/Body/DetailsScroll").ScrollVertical = 0;
        _selected = number;
        UpdateDetails();
    }

    private void UpdateDetails()
    {
        var entry = _history.Entries.FirstOrDefault(e => e.Number == _selected);
        foreach (var (title, item) in _rowTitles)
            title.SetPressedNoSignal(item.Number == entry?.Number);
        if (entry is null) { _selected = null; _details.Text = UiLocalization.Text("match.history.details.choose"); return; }
        _details.Text = entry.Title.Format(UiLocalization.Text) + "\n\n" + entry.Explanation.Format(UiLocalization.Text);
        if (entry.SeenCard is { } card)
            _details.Text += "\n\n" + UiLocalization.Text("match.history.details.historical") + "\n" + CardWords(card, withType: false);
    }

    /// <summary>The seen card's text, in the player's language where its game carries translations of it.</summary>
    private static string CardWords(CardView card, bool withType)
    {
        if (VCardEffectPresentation.TypeLine(card, UiLocalization.Text) is { } line)
            return (withType ? line + "\n\n" : "") + VCardCardText.Words(card.OracleText, UiCatalogue.NormalizeLocale(TranslationServer.GetLocale()), UiLocalization.Text);
        return (withType ? string.Join(" · ", card.Types) + "\n\n" : "") + card.OracleText;
    }
    private static string PhaseLabel(string phase) => phase == "Beginning"
        ? UiLocalization.Text("match.history.phase.beginning")
        : PhaseLabels.Text(phase, (key, args) => UiLocalization.Text(key, args));
    private static string KindLabel(MatchHistoryKind kind) => kind switch {
        MatchHistoryKind.Stack => "match.history.kind.stack", MatchHistoryKind.Resource => "match.history.kind.resource", MatchHistoryKind.Score => "match.history.kind.score",
        MatchHistoryKind.Zone => "match.history.kind.zone", MatchHistoryKind.Combat => "match.history.kind.combat", MatchHistoryKind.Damage => "match.history.kind.damage",
        MatchHistoryKind.Decision => "match.history.kind.decision", MatchHistoryKind.Server => "match.history.kind.server", MatchHistoryKind.Turn => "match.history.kind.turn",
        MatchHistoryKind.Chance => "match.history.kind.chance", _ => "match.history.kind.notice"
    };
    private void ClearRows() { _thumbnailCards.Clear(); _batchCaptions.Clear(); _deltaCaptions.Clear(); _rowTitles.Clear(); foreach (var child in _rows.GetChildren()) { _rows.RemoveChild(child); child.QueueFree(); } }
    private void Layout()
    {
        if (_panel is null) return;
        _panel.Size = new Vector2(Math.Max(1, Math.Min(620, Size.X - 32)), Math.Max(1, Size.Y - 32));
        _panel.Position = new Vector2(Math.Max(0, Size.X - _panel.Size.X - 16), 16);
    }
    internal static void StyleButton(Button button)
    {
        button.AddThemeColorOverride("font_color", MatchStyle.Text);
        MatchStyle.AddBox(button, "normal", MatchStyle.Panel, null, 8);
        MatchStyle.AddBox(button, "hover", new Color(UiLook.Now.ButtonHover), MatchStyle.Gold, 8);
        MatchStyle.AddBox(button, "focus", new Color(0,0,0,0), MatchStyle.Press, 0);
    }
    public override void _Input(InputEvent @event)
    {
        if (!IsOpen || @event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (!CanReceiveHistoryInput()) return;
        if (key.Keycode == Key.Escape) { if (_previewCard.HasValue) CloseCardPreview(); else Close(); GetViewport().SetInputAsHandled(); }
        else if (key.Keycode == Key.Tab)
        {
            var controls = Descendants(_previewCard.HasValue ? GetNode<Control>("CardPreview") : _panel).OfType<Control>().Where(c => c.IsVisibleInTree() && c.FocusMode == FocusModeEnum.All && c is not BaseButton { Disabled: true }).ToArray();
            if (controls.Length == 0) return;
            var current = Array.IndexOf(controls, GetViewport().GuiGetFocusOwner());
            controls[current < 0 ? (key.ShiftPressed ? controls.Length - 1 : 0) : (current + (key.ShiftPressed ? controls.Length - 1 : 1)) % controls.Length].GrabFocus(); GetViewport().SetInputAsHandled();
        }
    }
    private bool CanReceiveHistoryInput()
    {
        if (_historyExited || !IsInsideTree() || !IsVisibleInTree()) return false;
        // A CanvasLayer breaks CanvasItem visibility inheritance; queued ancestors still own live children.
        // Do not test ancestor ProcessMode: result boards deliberately disable gameplay while history remains usable.
        for (Node? owner = this; owner is not null; owner = owner.GetParent())
            if (owner.IsQueuedForDeletion() || owner is CanvasItem item && !item.IsVisibleInTree()
                || owner is CanvasLayer layer && !layer.Visible) return false;
        return true;
    }
    private static IEnumerable<Node> Descendants(Node node) => node.GetChildren().SelectMany(n => new[] { n }.Concat(Descendants(n)));
}
