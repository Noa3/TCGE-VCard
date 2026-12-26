// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private IReadOnlyList<TableLink> _links = Array.Empty<TableLink>();
    public IReadOnlyList<TableLink> VisibleConnections => _links;
    private Vector3? _interactionCenter;
    private Vector2 _interactionSpan;
    private ConnectionOverlay _connections = null!;
    private VBoxContainer _connectionSummary = null!;
    private Label _confirmedLinks = null!, _plannedLinks = null!;
    private Button _connectionPage = null!, _connectionFocus = null!;
    private LegalAction? _previewAction;
    private readonly Dictionary<CardInstanceId, Rect2> _connectionCardBounds = new();
    private readonly List<Rect2> _connectionObstacles = new();

    private void CreateConnections()
    {
        _connections = new ConnectionOverlay { Name = "Connections" };
        _targeting.AddChild(_connections); _connections.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _connectionSummary = new VBoxContainer { Name = "Connections", Visible = false };
        var rail = GetNode<VBoxContainer>("Rail/Content"); rail.AddChild(_connectionSummary); rail.MoveChild(_connectionSummary, 1);
        _confirmedLinks = MatchStyle.Label("", 14, MatchStyle.Text);
        _plannedLinks = MatchStyle.Label("", 14, MatchStyle.Gold);
        foreach (var label in new[] { _confirmedLinks, _plannedLinks }) { label.AutowrapMode = TextServer.AutowrapMode.WordSmart; _connectionSummary.AddChild(label); }
        var buttons = new HBoxContainer(); _connectionSummary.AddChild(buttons);
        _connectionPage = MatchStyle.Button("match.connections.next"); _connectionPage.Name = "NextPage";
        _connectionPage.AddThemeFontSizeOverride("font_size", 13); buttons.AddChild(_connectionPage);
        _connectionFocus = MatchStyle.Button("match.connections.focus"); _connectionFocus.Name = "Focus";
        _connectionFocus.AddThemeFontSizeOverride("font_size", 13); buttons.AddChild(_connectionFocus);
        _connectionPage.Pressed += _connections.NextPage;
        _connectionFocus.Pressed += FocusInteraction;
        _connections.PageChanged += () => { UpdateConnectionSummary(); UpdateConnectionGeometry(); };
        _connectionSummary.TooltipText = TCGEngine.Client.Localization.UiLocalization.Text("match.connections.help");
    }

    private void PreviewAction(LegalAction? offered)
    {
        _previewAction = GameplayBlocked || _sending ? null : offered;
        Highlight((_pending ?? _previewAction) is { } action ? ActionSelection.Targets(action.Action) : Array.Empty<CardInstanceId>());
    }

    private void RefreshConnections()
    {
        if (_connections is null) return;
        _connections.Configure(_links, _presentation, _world.Quality, _world.ReducedMotion);
        UpdateConnectionSummary(); UpdateConnectionGeometry();
    }

    private void RefreshViewConnections()
    {
        _links = _view is null ? Array.Empty<TableLink>()
            : TableConnections.FromView(_view, _pending ?? _previewAction, _attachmentPreviewId, _attachmentPage);
        if (_view is not null && TableDraftLinks(_view) is { Count: > 0 } draft)
            _links = draft.Concat(_links).Distinct().ToArray();
        RefreshConnections();
    }

    private void UpdateConnectionSummary()
    {
        // The duel's table mode shows the same links as lines on the table; its prompt card stays short.
        // More lines than one page draws keep the summary, because the button for the next page lives in it.
        var linesOnly = _tableMode && _view is not null && !TableLayout.IsShared(_view) && _connections.Pages <= 1;
        _connectionSummary.Visible = _links.Count > 0 && !linesOnly;
        static string Counts(IEnumerable<TableLink> links) => string.Join(" · ", links.GroupBy(l => l.Kind)
            .Select(g => UiLocalization.Text("match.connections.kind_count", ConnectionOverlay.KindLabel(g.Key), g.Count())));
        _confirmedLinks.Text = UiLocalization.Text("match.connections.confirmed", Counts(_links.Where(l => l.State == TableLinkState.Confirmed)));
        _confirmedLinks.Visible = _links.Any(l => l.State == TableLinkState.Confirmed);
        _plannedLinks.Text = UiLocalization.Text("match.connections.planned", Counts(_links.Where(l => l.State == TableLinkState.Planned)));
        _plannedLinks.Visible = _links.Any(l => l.State == TableLinkState.Planned);
        _connectionPage.Visible = _connections.Pages > 1;
        _connectionPage.Text = _connections.Pages > 1
            ? UiLocalization.Text("match.connections.page", _connections.Page + 1, _connections.Pages, _connections.Total)
            : UiLocalization.Text("match.connections.next");
        _connectionFocus.Text = UiLocalization.Text("match.connections.focus");
        _connectionSummary.TooltipText = UiLocalization.Text("match.connections.help");
        _connectionFocus.Visible = _view is not null && TableLayout.IsShared(_view);
    }

    private void RefreshConnectionLanguage()
    {
        if (_connections is null || _connectionFocus is null) return;
        UpdateConnectionSummary(); _connections.QueueRedraw();
    }

    private void UpdateConnectionGeometry()
    {
        if (_connections is null) return;
        var area = GetNode<Control>("Arena");
        _connectionCardBounds.Clear(); _connectionObstacles.Clear();
        Span<Vector3> corners = stackalloc Vector3[4];
        if (_links.Count > 0)
            foreach (var (id, actor) in _cards)
            {
                actor.CopyHitCorners(corners);
                var low = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                var high = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                foreach (var corner in corners)
                {
                    var point = _camera.UnprojectPosition(actor.ToGlobal(corner)) + area.Position;
                    low = new Vector2(Math.Min(low.X, point.X), Math.Min(low.Y, point.Y));
                    high = new Vector2(Math.Max(high.X, point.X), Math.Max(high.Y, point.Y));
                }
                var rect = new Rect2(low, high - low);
                _connectionCardBounds.Add(id, rect); _connectionObstacles.Add(rect);
            }
        foreach (var panel in _seatPanels.Values.Where(p => p.Visible)) _connectionObstacles.Add(panel.GetRect());
        if (_hand.CardCount > 0) _connectionObstacles.Add(_hand.GetRect());
        // The viewport continues behind the hand; focused routes must end at the
        // playable board edge, not at that larger rendering surface's edge.
        var bounds = _view is not null && TableLayout.IsShared(_view)
            ? GetNode<Control>("BoardInput").GetRect() : area.GetRect();
        _connections.UpdateGeometry(EndpointRect, bounds, _connectionObstacles);
    }

    private Vector3? EndpointPosition(TableEndpoint endpoint)
    {
        if (endpoint.Card is { } card && _cards.TryGetValue(card, out var actor)) return actor.Position;
        if (endpoint.Player is { } player)
            foreach (var seat in _seats) if (seat.Player == player) return new Vector3(seat.X, .15f, seat.Z);
        return null;
    }

    private Rect2? EndpointRect(TableEndpoint endpoint)
    {
        if (endpoint.Player is { } player)
        {
            if (_seatPanels.TryGetValue(player, out var seat)) return seat.GetRect();
            var parent = player == _view?.Viewer ? "Player" : "Opponent";
            var crest = GetNodeOrNull<Control>($"{parent}/PlayerHud_{player.Value}/Crest");
            if (crest is not null) return new Rect2(crest.GlobalPosition - GlobalPosition, crest.Size);
        }
        if (endpoint.Card is { } card && _connectionCardBounds.TryGetValue(card, out var rect)) return rect;
        return null;
    }

    private void FocusInteraction()
    {
        if (_view is null || !TableLayout.IsShared(_view)) return;
        var focus = _links.Any(l => l.State == TableLinkState.Planned) ? _links.Where(l => l.State == TableLinkState.Planned) : _connections.PageLinks;
        var points = focus.SelectMany(l => new[] { EndpointPosition(l.From), EndpointPosition(l.To) }).Where(p => p.HasValue).Select(p => p!.Value).ToArray();
        if (points.Length == 0) return;
        var low = new Vector3(points.Min(p => p.X), 0, points.Min(p => p.Z));
        var high = new Vector3(points.Max(p => p.X), 0, points.Max(p => p.Z));
        _focusedPlayer = null;
        _interactionCenter = (low + high) * .5f;
        _interactionSpan = new Vector2(high.X - low.X, high.Z - low.Z);
        GetNode<Control>("Overview").Visible = true;
        ResizeSharedTable();
    }
}
