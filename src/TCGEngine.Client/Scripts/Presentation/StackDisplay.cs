// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>Persistent public stack entries. Removal intentionally has no resolution/success effect.</summary>
public partial class StackDisplay : VBoxContainer
{
    private sealed class Entry
    {
        public PanelContainer Root = null!;
        public Label Order = null!, Badge = null!, Description = null!, Controller = null!, Draw = null!;
        public StackView? Item;
        public int Index;
        public Button Choose = null!;
        public bool Selected;
        public StyleBoxFlat Frame = null!;
        public Color BaseBorder;
        public float Remaining;
    }
    private readonly Dictionary<StackItemId,Entry> _entries = new();
    private Label _empty = null!;
    private Color _accent;
    private bool _reduced;
    private bool _retired;
    private PlayerView? _view;
    private string _stackLabelKey = "match.stack.caption.effects";
    public event Action<StackItemId>? TargetChosen;

    public void SetTargetChoices(IReadOnlySet<StackItemId> choices, StackItemId? selected)
    {
        if (_retired) return;
        foreach (var (id, row) in _entries)
        {
            row.Choose.Visible = choices.Contains(id);
            row.Choose.Disabled = !row.Choose.Visible;
            row.Selected = row.Choose.Visible && selected == id;
            row.Choose.Text = UiLocalization.Text(row.Selected ? "match.stack.selected_target" : "match.stack.select_target", id.Value);
            row.Choose.TooltipText = row.Root.TooltipText;
            Paint(row);
        }
    }
    public int EntryCount => _entries.Count;
    public int HighlightedCount => _entries.Values.Count(e => e.Remaining > 0);
    public IReadOnlyList<StackItemId> DisplayedOrder => GetChildren().OfType<PanelContainer>()
        .Select(n => _entries.First(p => p.Value.Root == n).Key).ToArray();

    public override void _Ready()
    {
        AddThemeConstantOverride("separation",7);
        _empty = new Label { MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _empty.AddThemeColorOverride("font_color",MatchStyle.Muted); _empty.AddThemeFontSizeOverride("font_size",14);
        AddChild(_empty); SetProcess(false);
    }
    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && IsInsideTree()) Callable.From(RefreshLanguage).CallDeferred();
    }
    private void RefreshLanguage()
    {
        if (_retired || !GodotObject.IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _view is null) return;
        _empty.Text = UiLocalization.Text("match.stack.empty", UiLocalization.Text(_stackLabelKey));
        foreach (var entry in _entries.Values) RefreshText(entry);
    }
    public void Apply(PlayerView view, MatchPresentationProfile profile, IReadOnlyList<StackItemId>? added = null, bool baseline = false)
    {
        if (_retired) return;
        _view = view; _stackLabelKey = profile.StackLabelKey;
        if (baseline) ClearHighlights();
        _accent = new Color(profile.Accent);
        var entries = view.Stack.Reverse().DistinctBy(s => s.Id).ToArray();
        var ids = entries.Select(s => s.Id).ToHashSet();
        foreach (var stale in _entries.Keys.Where(id => !ids.Contains(id)).ToArray())
        {
            var row = _entries[stale]; RemoveChild(row.Root); row.Root.QueueFree(); row.Frame.Dispose(); _entries.Remove(stale);
        }
        _empty.Text = UiLocalization.Text("match.stack.empty", UiLocalization.Text(_stackLabelKey)); _empty.Visible = entries.Length == 0;
        for (var i=0; i<entries.Length; i++)
        {
            var item = entries[i];
            if (!_entries.TryGetValue(item.Id,out var row)) { row = CreateEntry(item.Id); _entries.Add(item.Id,row); }
            MoveChild(row.Root,i);
            row.Item = item; row.Index = i; RefreshText(row);
            row.Order.AddThemeColorOverride("font_color",i == 0 ? _accent.Lightened(.35f) : MatchStyle.Muted);
            row.BaseBorder = i == 0 ? _accent.Darkened(.25f) : new Color(UiLook.Now.Edge);
            if (added?.Contains(item.Id) == true) { row.Remaining = 1.6f; if (!_reduced) UiMotion.Reveal(row.Root, .22f, 1); }
            Paint(row);
        }
        SetProcess(HighlightedCount > 0);
    }
    private void RefreshText(Entry row)
    {
        if (_view is null || row.Item is not { } item) return;
        row.Order.Text = row.Index == 0 ? UiLocalization.Text("match.stack.top") : UiLocalization.Text("match.stack.below", row.Index + 1);
        row.Badge.Text = UiLocalization.Text("match.stack.new");
        // A server that cannot say whose entry this is (a bridged table, for some copies) says so with an invalid seat.
        row.Controller.Text = _view.Players.FirstOrDefault(player => player.Id == item.Controller)?.DisplayName
            ?? (item.Controller.IsValid ? UiLocalization.Text("match.stack.player", item.Controller.Value) : "");
        row.Controller.Visible = row.Controller.Text.Length > 0;
        // The rules module describes a stack object in English; the client words the known shapes in the reader's language.
        var description = TCGEngine.Client.Localization.ServerTextLocalization.Localize(item.Description);
        row.Description.Text = description;
        row.Draw.Text = StackAnnouncementPresentation.DrawLabel(_view, item, UiLocalization.Text);
        row.Draw.Visible = row.Draw.Text.Length > 0;
        var targets = string.Join(", ", item.Targets.Select(target => target.Revealed
            ? target.Name ?? UiLocalization.Text("match.stack.revealed_card") : UiLocalization.Text("match.stack.hidden_card")));
        var lines = new List<string> { description };
        if (row.Draw.Visible) lines.Add(row.Draw.Text);
        if (targets.Length > 0) lines.Add(UiLocalization.Text("match.stack.targets", targets));
        row.Root.TooltipText = string.Join("\n", lines); row.Choose.TooltipText = row.Root.TooltipText;
        row.Choose.Text = UiLocalization.Text(row.Selected ? "match.stack.selected_target" : "match.stack.select_target", item.Id.Value);
    }
    private Entry CreateEntry(StackItemId id)
    {
        var row = new Entry { Root = new PanelContainer { Name = "StackEntry_"+id.Value, MouseFilter = MouseFilterEnum.Pass },
            Frame = MatchStyle.Box(new Color(UiLook.Now.StackPlate),new Color(UiLook.Now.Edge),6) };
        row.Frame.ContentMarginLeft = row.Frame.ContentMarginRight = 10;
        row.Frame.ContentMarginTop = row.Frame.ContentMarginBottom = 9;
        row.Root.AddThemeStyleboxOverride("panel",row.Frame);
        var column = new VBoxContainer { Name = "Content", MouseFilter = MouseFilterEnum.Ignore }; column.AddThemeConstantOverride("separation",4); row.Root.AddChild(column);
        var header = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; column.AddChild(header);
        row.Order = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        row.Order.AddThemeFontSizeOverride("font_size",11); header.AddChild(row.Order);
        row.Badge = new Label { MouseFilter = MouseFilterEnum.Ignore };
        row.Badge.AddThemeFontSizeOverride("font_size",11); row.Badge.AddThemeColorOverride("font_color",new Color(UiLook.Now.StackBadge)); header.AddChild(row.Badge);
        row.Description = new Label { MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        row.Description.AddThemeFontSizeOverride("font_size",16); row.Description.AddThemeColorOverride("font_color",MatchStyle.Text); column.AddChild(row.Description);
        row.Controller = new Label { MouseFilter = MouseFilterEnum.Ignore, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        row.Controller.AddThemeFontSizeOverride("font_size",12); row.Controller.AddThemeColorOverride("font_color",MatchStyle.Muted); column.AddChild(row.Controller);
        row.Draw = new Label { Name = "AnnouncedDraw", Visible = false, MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        row.Draw.AddThemeFontSizeOverride("font_size",13); row.Draw.AddThemeColorOverride("font_color",new Color("bfe0ff")); column.AddChild(row.Draw);
        row.Choose = MatchStyle.Button(""); row.Choose.Name = "SelectTarget"; row.Choose.Visible = false; row.Choose.Disabled = true;
        row.Choose.Pressed += () => { if (CanChooseEntry(id, row)) TargetChosen?.Invoke(id); };
        column.AddChild(row.Choose);
        AddChild(row.Root); return row;
    }
    private bool CanChooseEntry(StackItemId id, Entry row) =>
        !_retired && GodotObject.IsInstanceValid(this) && IsInsideTree() && !IsQueuedForDeletion() && IsVisibleInTree()
        && _entries.TryGetValue(id, out var current) && ReferenceEquals(current, row)
        && GodotObject.IsInstanceValid(row.Root) && row.Root.IsInsideTree() && !row.Root.IsQueuedForDeletion()
        && row.Root.GetParent() == this && row.Root.IsVisibleInTree()
        && GodotObject.IsInstanceValid(row.Choose) && row.Choose.IsInsideTree() && !row.Choose.IsQueuedForDeletion()
        && row.Choose.IsVisibleInTree() && !row.Choose.Disabled;
    private void Paint(Entry row)
    {
        row.Badge.Visible = row.Remaining > 0;
        row.Frame.BorderColor = row.Selected ? MatchStyle.Gold
            : _reduced ? row.BaseBorder : row.BaseBorder.Lerp(_accent.Lightened(.4f), Math.Clamp(row.Remaining/1.6f,0,1)*.8f);
    }
    public void SetReducedMotion(bool value)
    {
        if (_retired) return;
        _reduced = value;
        foreach (var row in _entries.Values) Paint(row);
    }
    public void ClearHighlights()
    {
        if (_retired) return;
        foreach (var row in _entries.Values) { row.Remaining = 0; Paint(row); }
        SetProcess(false);
    }
    public override void _Process(double delta)
    {
        if (_retired) return;
        foreach (var row in _entries.Values.Where(e => e.Remaining > 0)) { row.Remaining = Math.Max(0,row.Remaining-(float)delta); Paint(row); }
        if (HighlightedCount == 0) SetProcess(false);
    }
    public override void _ExitTree()
    {
        if (_retired) return;
        _retired = true; SetProcess(false);
        foreach (var row in _entries.Values) row.Frame.Dispose();
    }
}
