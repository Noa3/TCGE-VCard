// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardImageDialog
{
    private VBoxContainer _dockContent = null!;
    private HBoxContainer _dockActions = null!, _dockSummaryRow = null!;
    private WeakReference<Control>? _backgroundSlot;
    private bool _dockLayoutQueued;

    private void InitializeDockLayout()
    {
        _dockSummaryRow = FrontendStyle.Row(6);
        _dockSummaryRow.Visible = false;
        _dockContent.AddChild(_dockSummaryRow);
        Resized += QueueDockLayout;
        _dock.MinimumSizeChanged += QueueDockLayout;
    }

    /// <summary>The place of the small progress window on the screen; null while the download has none.</summary>
    internal Rect2? DockRect => CanInteract && _dock is { } dock && dock.IsVisibleInTree() ? dock.GetGlobalRect() : null;

    // The App reserves an authored rail slot; the persistent dialog still owns every control.
    internal void SetBackgroundSlot(Control? slot)
    {
        if (!CanInteract) return;
        ReleaseBackgroundSlot();
        if (slot is not null && IsInstanceValid(slot) && slot.IsInsideTree() && !slot.IsQueuedForDeletion())
        {
            _backgroundSlot = new WeakReference<Control>(slot);
            slot.ItemRectChanged += QueueDockLayout;
            slot.TreeExiting += OnBackgroundSlotExiting;
            _dockSummaryRow.Visible = true;
            if (_dockStatus.GetParent() != _dockSummaryRow) _dockStatus.Reparent(_dockSummaryRow);
            _dockStatus.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (_dockActions.GetParent() != _dockSummaryRow) _dockActions.Reparent(_dockSummaryRow);
        }
        else
        {
            if (_dockStatus.GetParent() != _dockContent) _dockStatus.Reparent(_dockContent);
            _dockContent.MoveChild(_dockStatus, 0);
            if (_dockActions.GetParent() != _dockContent) _dockActions.Reparent(_dockContent);
            _dockContent.MoveChild(_dockActions, 2);
            _dockSummaryRow.Visible = false;
            _dock.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
            _dock.OffsetLeft = -440; _dock.OffsetRight = -14; _dock.OffsetTop = 68; _dock.OffsetBottom = 140;
        }
        UpdateCounts();
        QueueDockLayout();
    }

    private void ReleaseBackgroundSlot()
    {
        if (_backgroundSlot is not null && _backgroundSlot.TryGetTarget(out var slot) && IsInstanceValid(slot))
        {
            slot.ItemRectChanged -= QueueDockLayout;
            slot.TreeExiting -= OnBackgroundSlotExiting;
            slot.Visible = false;
            slot.CustomMinimumSize = Vector2.Zero;
        }
        _backgroundSlot = null;
    }

    private void OnBackgroundSlotExiting() => SetBackgroundSlot(null);

    private void QueueDockLayout()
    {
        if (!CanInteract || _dockLayoutQueued) return;
        _dockLayoutQueued = true;
        // As the details layout (QueueDetailsLayout): a few passes per frame, then the next frame, so a slot whose
        // size follows the dock's can never refill the engine's message queue within one flush.
        if (Engine.GetProcessFrames() == _dockLayoutFrame && _dockLayoutRunsThisFrame >= DetailsLayoutRunsPerFrame)
            GetTree().Connect(SceneTree.SignalName.ProcessFrame, Callable.From(UpdateDockLayout), (uint)ConnectFlags.OneShot);
        else Callable.From(UpdateDockLayout).CallDeferred();
    }

    private ulong _dockLayoutFrame = ulong.MaxValue;
    private int _dockLayoutRunsThisFrame;

    private void UpdateDockLayout()
    {
        _dockLayoutQueued = false;
        var frame = Engine.GetProcessFrames();
        if (frame != _dockLayoutFrame) { _dockLayoutFrame = frame; _dockLayoutRunsThisFrame = 0; }
        _dockLayoutRunsThisFrame++;
        if (!CanInteract) return;
        _dock.PivotOffset = new Vector2(_dock.Size.X, 0);
        _dock.Scale = Vector2.One * (_backgroundSlot is null ? DeviceUi.OverTable(GetWindow()) : 1);
        if (_backgroundSlot is null || !_backgroundSlot.TryGetTarget(out var slot)
            || !IsInstanceValid(slot) || !slot.IsInsideTree() || slot.IsQueuedForDeletion()) return;
        slot.Visible = _dock.Visible && !_center.Visible;
        slot.CustomMinimumSize = new Vector2(0, _dock.GetCombinedMinimumSize().Y);
        _dock.SetAnchorsPreset(LayoutPreset.TopLeft);
        _dock.Position = GetGlobalTransformWithCanvas().AffineInverse() * slot.GetGlobalRect().Position;
        _dock.Size = slot.Size;
    }

    private void RetireDockLayout()
    {
        ReleaseBackgroundSlot();
        Resized -= QueueDockLayout;
        if (_dock is not null && IsInstanceValid(_dock)) _dock.MinimumSizeChanged -= QueueDockLayout;
    }
}
