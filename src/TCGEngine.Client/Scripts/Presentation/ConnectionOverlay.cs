// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>Bounded screen-space relationships, not damage or resolution effects.</summary>
public partial class ConnectionOverlay : Control
{
    public const int PageSize = 24;
    public sealed class PathVisual
    {
        public TableLink Link { get; internal set; }
        public Rect2 From { get; internal set; }
        public Rect2 To { get; internal set; }
        public bool Offscreen { get; internal set; }
        internal Vector2 FromDirection { get; set; }
        internal Vector2 ToDirection { get; set; }
        public Vector2[] Points { get; } = new Vector2[25];
        internal Vector2[] Arrow { get; } = new Vector2[3];
        internal bool[] Segments { get; } = new bool[24];
        internal bool Clear { get; set; }
    }
    private readonly PathVisual[] _paths = Enumerable.Range(0, PageSize).Select(_ => new PathVisual()).ToArray();
    private IReadOnlyList<TableLink> _links = Array.Empty<TableLink>();
    private MatchPresentationProfile _profile = MatchPresentationProfile.Default;
    private int _count, _quality = 1;
    private readonly Vector2[] _trial = new Vector2[25];
    private IReadOnlyList<Rect2> _obstacles = Array.Empty<Rect2>();
    private bool _reduced;
    private float _phase;
    private readonly List<Rect2> _previousObstacles = new();
    private readonly Rect2?[] _fromInputs = new Rect2?[PageSize], _toInputs = new Rect2?[PageSize];
    private Rect2 _previousBounds;
    private bool _geometryValid;
    private readonly List<Rect2> _labels = new(4);
    private readonly List<Rect2> _boundaryLabels = new();
    public IReadOnlyList<Rect2> BoundaryLabels => _boundaryLabels;
    public int Page { get; private set; }
    public int Pages => Math.Max(1, (_links.Count + PageSize - 1) / PageSize);
    public int Total => _links.Count;
    public int RenderedCount { get; private set; }
    public int RenderedEdgeMarkers { get; private set; }
    public float AnimationPhase => _phase;
    public IEnumerable<PathVisual> Paths => _paths.Take(_count);
    public IEnumerable<TableLink> PageLinks => _links.Skip(Page * PageSize).Take(PageSize);
    public event Action? PageChanged;

    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; SetProcess(false); }

    public void Configure(IReadOnlyList<TableLink> links, MatchPresentationProfile profile, int quality, bool reduced)
    {
        var changed = !_links.SequenceEqual(links);
        if (!_links.Where(link => link.Kind != TableLinkKind.Attachment)
            .SequenceEqual(links.Where(link => link.Kind != TableLinkKind.Attachment))) Page = 0;
        else Page = Math.Clamp(Page, 0, Math.Max(0, (links.Count - 1) / PageSize));
        _links = links; _profile = profile; _quality = quality; _reduced = reduced;
        // Clear revoked geometry immediately, before the next draw/process callback.
        _count = 0; RenderedCount = 0; RenderedEdgeMarkers = 0; _geometryValid = false; _boundaryLabels.Clear();
        SetProcess(links.Any(link => link.Kind != TableLinkKind.Attachment) && !reduced && quality > 0);
        QueueRedraw();
        if (changed) PageChanged?.Invoke();
    }

    public void NextPage() { Page = (Page + 1) % Pages; _geometryValid = false; PageChanged?.Invoke(); }

    public void UpdateGeometry(Func<TableEndpoint, Rect2?> resolve, Rect2 bounds, IReadOnlyList<Rect2> obstacles)
    {
        var unchanged = _geometryValid && bounds == _previousBounds && _previousObstacles.SequenceEqual(obstacles);
        var input = 0;
        var links = _links; var first = Page * PageSize; var pageEnd = Math.Min(links.Count, first + PageSize);
        for (var index = first; index < pageEnd; index++)
        {
            var link = links[index];
            var from = resolve(link.From); var to = resolve(link.To);
            unchanged &= from == _fromInputs[input] && to == _toInputs[input];
            _fromInputs[input] = from; _toInputs[input++] = to;
        }
        if (unchanged) return;
        _previousBounds = bounds; _previousObstacles.Clear(); _previousObstacles.AddRange(obstacles); _geometryValid = true;
        _count = 0; _obstacles = obstacles;
        var safe = bounds.Grow(-18);
        if (safe.Size.X <= 0 || safe.Size.Y <= 0) return;
        links = _links; first = Page * PageSize; pageEnd = Math.Min(links.Count, first + PageSize);
        for (var index = first; index < pageEnd; index++)
        {
            var link = links[index];
            if (resolve(link.From) is not { } from || resolve(link.To) is not { } to) continue;
            var visual = _paths[_count]; visual.Link = link;
            var a = from.GetCenter(); var b = to.GetCenter();
            visual.Offscreen = !safe.HasPoint(a) || !safe.HasPoint(b);
            visual.FromDirection = (a - a.Clamp(safe.Position, safe.End)).Normalized();
            visual.ToDirection = (b - b.Clamp(safe.Position, safe.End)).Normalized();
            if (!safe.HasPoint(a)) { a = a.Clamp(safe.Position, safe.End); from = new Rect2(a - Vector2.One * 6, Vector2.One * 12); }
            else from = from.Intersection(safe);
            if (!safe.HasPoint(b)) { b = b.Clamp(safe.Position, safe.End); to = new Rect2(b - Vector2.One * 6, Vector2.One * 12); }
            else to = to.Intersection(safe);
            visual.From = from; visual.To = to;
            if (a.DistanceSquaredTo(b) < 4) continue;
            var normal = new Vector2(b.Y - a.Y, a.X - b.X).Normalized();
            var bend = Math.Min(78, a.DistanceTo(b) * .20f);
            // Keep a preview visible when it shares endpoints with confirmed combat.
            if (link.State == TableLinkState.Planned) bend += 48;
            // Parallel kinds occupy different lanes; no rule assumptions are involved.
            if (link.Kind == TableLinkKind.Block) bend = -bend;
            var best = int.MaxValue;
            foreach (var amount in new[] { bend, -bend, bend * 2.8f, -bend * 2.8f })
            {
                var middle = (a + b) * .5f + normal * amount;
                var start = Edge(from.Grow(7), middle); var end = Edge(to.Grow(9), middle);
                for (var i = 0; i < _trial.Length; i++)
                {
                    var t = i / 24f;
                    var point = _profile.IsDuel
                        ? t < .5f ? start.Lerp(middle, t * 2) : middle.Lerp(end, (t - .5f) * 2)
                        : start * ((1 - t) * (1 - t)) + middle * (2 * (1 - t) * t) + end * (t * t);
                    _trial[i] = point.Clamp(safe.Position, safe.End);
                }
                var collisions = 0;
                foreach (var point in _trial)
                    for (var obstacleIndex = 0; obstacleIndex < obstacles.Count; obstacleIndex++)
                    {
                        var obstacle = obstacles[obstacleIndex];
                        if (obstacle != from && obstacle != to && obstacle.Grow(6).HasPoint(point))
                        {
                            collisions++; break;
                        }
                    }
                if (collisions < best) { best = collisions; _trial.CopyTo(visual.Points, 0); }
                if (best == 0) break;
            }
            visual.Clear = true;
            for (var i = 0; i < 24; i++)
            {
                var segment = new Rect2(visual.Points[i], visual.Points[i + 1] - visual.Points[i]).Abs().Grow(4);
                visual.Segments[i] = true;
                for (var obstacleIndex = 0; obstacleIndex < obstacles.Count; obstacleIndex++)
                {
                    var obstacle = obstacles[obstacleIndex];
                    if (obstacle != from && obstacle != to && obstacle.Intersects(segment))
                    {
                        visual.Segments[i] = false; break;
                    }
                }
                visual.Clear &= visual.Segments[i];
            }
            _count++;
        }
        QueueRedraw();
    }

    private static Vector2 Edge(Rect2 rect, Vector2 toward)
    {
        var center = rect.GetCenter(); var d = toward - center; var half = rect.Size * .5f;
        var divisor = Math.Max(Math.Abs(d.X) / Math.Max(1, half.X), Math.Abs(d.Y) / Math.Max(1, half.Y));
        return divisor > .001f ? center + d / divisor : center;
    }

    public override void _Process(double delta)
    {
        _phase = (_phase + (float)delta * .45f) % 1;
        QueueRedraw();
    }

    public static string KindLabel(TableLinkKind kind) => UiLocalization.Text(kind switch {
        TableLinkKind.Attack => "match.connections.attack",
        TableLinkKind.Block => "match.connections.block",
        TableLinkKind.Attachment => "match.connections.attachment",
        _ => "match.connections.target"
    });

    public static string Caption(TableLink link, bool offscreen)
    {
        var kind = KindLabel(link.Kind).ToUpperInvariant();
        if (link.State == TableLinkState.Planned)
            return UiLocalization.Text(offscreen ? "match.connections.preview_edge_caption" : "match.connections.preview_caption", kind);
        return offscreen ? UiLocalization.Text("match.connections.edge_caption", kind) : kind;
    }

    private Color LinkColor(TableLinkKind kind) => kind switch {
        TableLinkKind.Attack => _profile == MatchPresentationProfile.Speed ? new Color("ffbd74") : new Color("f09579"),
        TableLinkKind.Block => new Color(_profile.Accent),
        TableLinkKind.Attachment => new Color("bca67a"),
        _ => new Color(_profile.Secondary)
    };

    public override void _Draw()
    {
        RenderedCount = _count; RenderedEdgeMarkers = 0;
        var labels = _labels; labels.Clear(); _boundaryLabels.Clear();
        for (var n = 0; n < _count; n++)
        {
            var path = _paths[n]; var planned = path.Link.State == TableLinkState.Planned;
            var color = LinkColor(path.Link.Kind);
            var points = path.Points;
            if (path.Link.Kind == TableLinkKind.Attachment)
            {
                // Fixed round dots, not an action arrow or a travelling confirmation pulse.
                for (var i = 0; i < points.Length - 1; i += 2)
                {
                    if (!path.Segments[i]) continue;
                    var at = points[i].Lerp(points[i + 1], .5f);
                    DrawCircle(at, 4.5f, new Color("070c12d9"));
                    DrawCircle(at, 2.5f, color);
                }
            }
            else if (planned)
            {
                // Spatially fixed dashes and hollow arrows distinguish previews without motion or colour.
                for (var i = 0; i < points.Length - 1; i += 2)
                {
                    if (!path.Segments[i]) continue;
                    DrawLine(points[i], points[i + 1], new Color("081017e8"), 7, true);
                    DrawLine(points[i], points[i + 1], color, 2.5f, true);
                }
            }
            else
            {
                Stroke(path, new Color("070c12d9"), 9);
                if (_quality > 0) Stroke(path, color with { A = .14f }, 7);
                Stroke(path, color, 2.5f);
                if (path.Link.Kind != TableLinkKind.Attachment && !_reduced && _quality > 0 && n < 8)
                {
                    var progress = ((_phase + n * .17f) % 1) * 24;
                    var index = Math.Min(23, (int)progress);
                    var at = points[index].Lerp(points[index + 1], progress - index);
                    if (path.Segments[index]) { DrawCircle(at, 6, color with { A = .18f }); DrawCircle(at, 2.6f, color.Lightened(.3f)); }
                }
            }
            if (path.Link.Kind != TableLinkKind.Attachment)
            {
                Brackets(path.From.Grow(4), color with { A = .65f }); Brackets(path.To.Grow(5), color);
            }
            var end = points[^1]; var direction = (end - points[^2]).Normalized();
            var across = new Vector2(-direction.Y, direction.X);
            path.Arrow[0] = end; path.Arrow[1] = end - direction * 13 + across * 6; path.Arrow[2] = end - direction * 13 - across * 6;
            if (path.Link.Kind == TableLinkKind.Attachment) DrawArc(end, 6, 0, Mathf.Tau, 20, color, 2, true);
            else if (planned) { DrawLine(end, path.Arrow[1], color, 2.5f, true); DrawLine(end, path.Arrow[2], color, 2.5f, true); }
            else DrawColoredPolygon(path.Arrow, color);
            var origin = points[0];
            if (path.Link.Kind == TableLinkKind.Block)
            {
                DrawLine(origin + Vector2.Up * 6, origin + Vector2.Right * 6, color, 2, true);
                DrawLine(origin + Vector2.Right * 6, origin + Vector2.Down * 6, color, 2, true);
                DrawLine(origin + Vector2.Down * 6, origin + Vector2.Left * 6, color, 2, true);
                DrawLine(origin + Vector2.Left * 6, origin + Vector2.Up * 6, color, 2, true);
            }
            else DrawArc(origin, path.Link.Kind is TableLinkKind.Target or TableLinkKind.Attachment ? 6 : 4, 0, Mathf.Tau, 20, color, 2, true);
            BoundaryMarker(path.From.GetCenter(), path.FromDirection, color);
            BoundaryMarker(path.To.GetCenter(), path.ToDirection, color);
            if (labels.Count >= 4) continue;
            var text = Caption(path.Link, path.Offscreen);
            var textSize = ThemeDB.FallbackFont.GetStringSize(text, fontSize: 13);
            var rect = new Rect2(points[12] - (textSize + new Vector2(14, 6)) * .5f, textSize + new Vector2(14, 6));
            if (!_previousBounds.Encloses(rect) || labels.Any(r => r.Intersects(rect))
                || _boundaryLabels.Any(r => r.Intersects(rect)) || _obstacles.Any(r => r.Intersects(rect))
                || Paths.Any(p => p.From.Intersects(rect) || p.To.Intersects(rect))) continue;
            DrawRect(rect, new Color("0b121cf5")); DrawRect(rect, color with { A = .6f }, false, 1);
            DrawString(ThemeDB.FallbackFont, rect.Position + new Vector2(7, 3 + ThemeDB.FallbackFont.GetAscent(13)), text, fontSize: 13, modulate: color);
            labels.Add(rect);
        }
    }

    private void BoundaryMarker(Vector2 center, Vector2 direction, Color color)
    {
        if (direction == Vector2.Zero) return;
        RenderedEdgeMarkers++;
        var across = new Vector2(-direction.Y, direction.X);
        var tip = center + direction * 12;
        DrawLine(tip, center + direction * 4 + across * 6, color, 3, true);
        DrawLine(tip, center + direction * 4 - across * 6, color, 3, true);
        var text = UiLocalization.Text("match.connections.edge");
        var measured = ThemeDB.FallbackFont.GetStringSize(text, fontSize: 11) + new Vector2(6, 5);
        var size = new Vector2(Math.Max(38, measured.X), Math.Max(18, measured.Y));
        var safe = _previousBounds.Grow(-2);
        if (safe.Size.X < size.X || safe.Size.Y < size.Y) return;
        var at = (center - direction * 30 - size * .5f).Clamp(safe.Position, safe.End - size);
        var rect = new Rect2(at, size);
        // The arrow remains even when an optional caption cannot fit without
        // covering a card/HUD or another label. Never move the directional cue.
        if (_obstacles.Any(r => r.Intersects(rect)) || _boundaryLabels.Any(r => r.Grow(2).Intersects(rect))
            || _labels.Any(r => r.Intersects(rect))) return;
        _boundaryLabels.Add(rect);
        DrawRect(rect, new Color("081017f5"));
        DrawString(ThemeDB.FallbackFont, at + new Vector2(3, 3 + ThemeDB.FallbackFont.GetAscent(11)), text, fontSize: 11, modulate: color);
    }

    private void Stroke(PathVisual path, Color color, float width)
    {
        if (path.Clear) DrawPolyline(path.Points, color, width, true);
        else for (var i = 0; i < 24; i++)
            if (path.Segments[i]) DrawLine(path.Points[i], path.Points[i + 1], color, width, true);
    }

    private void Brackets(Rect2 rect, Color color)
    {
        foreach (var (corner, x, y) in new[] { (rect.Position, 1, 1), (new Vector2(rect.End.X, rect.Position.Y), -1, 1), (rect.End, -1, -1), (new Vector2(rect.Position.X, rect.End.Y), 1, -1) })
        {
            DrawLine(corner, corner + new Vector2(x * 10, 0), color, 2, true);
            DrawLine(corner, corner + new Vector2(0, y * 10), color, 2, true);
        }
    }
}
