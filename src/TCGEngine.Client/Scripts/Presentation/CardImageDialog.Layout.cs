// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardImageDialog
{
    private PanelContainer _detailsPanel = null!;
    private ScrollContainer _detailsScroll = null!;
    private VBoxContainer _detailsBody = null!;

    // The details layout runs as one queued update at a time (_detailsLayoutQueued) and at most a few times per
    // frame; a further request in that frame waits for the next one. See QueueDetailsLayout.
    private bool _detailsLayoutQueued;
    private ulong _detailsLayoutFrame = ulong.MaxValue;
    private int _detailsLayoutRunsThisFrame;
    private const int DetailsLayoutRunsPerFrame = 4;

    /// <summary>How often the details layout ran since the dialog opened; read by tours and checks.</summary>
    public int DetailsLayoutUpdates { get; private set; }

    /// <summary>The most details layout runs in a single frame so far; read by tours and checks.</summary>
    public int DetailsLayoutRunsPerFrameSeen { get; private set; }

    /// <summary>
    /// Asks for one layout pass of the details panel. Every resize of the dialog and every minimum-size change of
    /// the panel or its body calls this.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>One request in the queue, never one per signal.</b> The first version posted a deferred call for every
    /// signal: a single text refresh emits several minimum-size changes (the body, the panel, the scroll's new height
    /// in turn), so one refresh queued five passes in the same frame (seen in an instrumented run). The pass itself
    /// changes the scroll's height, which emits the same signals again; Godot flushes calls deferred during a flush
    /// in the same flush, so a layout that did not settle - wrapped labels whose height depends on whether the
    /// scroll bar takes width - would refill the engine's message queue without end, which ends the client with
    /// "Message queue out of memory". Now a request while one is queued adds nothing, and after a few passes in one
    /// frame the next waits for the next frame: an unsettled layout costs a pass per frame, never the queue.
    /// </para>
    /// </remarks>
    private void QueueDetailsLayout()
    {
        if (!CanInteract || _detailsLayoutQueued) return;
        _detailsLayoutQueued = true;
        if (Engine.GetProcessFrames() == _detailsLayoutFrame && _detailsLayoutRunsThisFrame >= DetailsLayoutRunsPerFrame)
            GetTree().Connect(SceneTree.SignalName.ProcessFrame, Callable.From(RunDetailsLayout), (uint)ConnectFlags.OneShot);
        else Callable.From(RunDetailsLayout).CallDeferred();
    }

    private void RunDetailsLayout()
    {
        _detailsLayoutQueued = false;
        var frame = Engine.GetProcessFrames();
        if (frame != _detailsLayoutFrame) { _detailsLayoutFrame = frame; _detailsLayoutRunsThisFrame = 0; }
        _detailsLayoutRunsThisFrame++;
        DetailsLayoutRunsPerFrameSeen = Math.Max(DetailsLayoutRunsPerFrameSeen, _detailsLayoutRunsThisFrame);
        UpdateDetailsLayout();
    }

    private void RetireDetailsLayout()
    {
        Resized -= QueueDetailsLayout; Resized -= CentreDetails;
        if (_detailsBody is not null && IsInstanceValid(_detailsBody)) _detailsBody.MinimumSizeChanged -= QueueDetailsLayout;
        if (_detailsPanel is not null && IsInstanceValid(_detailsPanel)) _detailsPanel.MinimumSizeChanged -= QueueDetailsLayout;
    }

    /// <summary>A window that changed its size, or a phone that was folded, gets the panel back in its middle.</summary>
    private void CentreDetails() => _center.Position = Vector2.Zero;

    private void UpdateDetailsLayout()
    {
        if (!CanInteract || _detailsScroll is null) return;
        DetailsLayoutUpdates++;
        // Over a table, which is composed for the authored size, the words still stand as large as in the menus.
        var scale = DeviceUi.OverTable(GetWindow());
        _center.PivotOffset = _center.Size / 2; _center.Scale = Vector2.One * scale;
        // Only the diagnostic body may shrink/scroll; title and explicit consent actions stay outside it.
        var fixedHeight = _detailsPanel.GetCombinedMinimumSize().Y - _detailsScroll.GetCombinedMinimumSize().Y;
        var available = Math.Max(0, GetViewport().GetVisibleRect().Size.Y / scale - 32 - fixedHeight);
        var height = Math.Min(420, Math.Min(available, _detailsBody.GetCombinedMinimumSize().Y));
        if (!Mathf.IsEqualApprox(_detailsScroll.CustomMinimumSize.Y, height))
            _detailsScroll.CustomMinimumSize = new Vector2(0, height);
    }

    private void ScrollDetails(Key key)
    {
        var bar = _detailsScroll.GetVScrollBar();
        var maximum = Math.Max(0, bar.MaxValue - bar.Page);
        var page = Math.Max(1, bar.Page - 24);
        var value = key switch
        {
            Key.Home => 0,
            Key.End => maximum,
            Key.Pageup => _detailsScroll.ScrollVertical - page,
            _ => _detailsScroll.ScrollVertical + page
        };
        _detailsScroll.ScrollVertical = (int)Math.Clamp(value, 0, maximum);
    }
}
