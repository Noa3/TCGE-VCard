// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private ManaAllocationSelection? _manaAllocation;

    private string? CaptureManaAllocationSnapshotFocus()
    {
        if (_manaAllocation is not { } selection
            || _actions.GetNodeOrNull<ManaAllocationPicker>("ManaAllocation") is not { } picker
            || !CanUseManaAllocation(picker, selection)
            || GetViewport().GuiGetFocusOwner() is not Button { Disabled: false } button) return null;
        if (ReferenceEquals(button.GetParent(), picker) && button.Name == "ResetAllocation") return "ResetAllocation";
        return ReferenceEquals(button.GetParent(), picker.GetNode<ManaPoolPanel>("ManaPool"))
            ? "ManaPool/" + button.Name : null;
    }

    private void RestoreManaAllocationSnapshotFocus(ManaAllocationSelection selection, string path)
    {
        if (_actions.GetNodeOrNull<ManaAllocationPicker>("ManaAllocation") is not { } picker
            || !CanUseManaAllocation(picker, selection)
            || picker.GetNodeOrNull<Button>(path) is not { } button || !CanUseInteractionButton(button)) return;
        // A rebuild must not take focus from a different control that acquired it at once.
        if (GetViewport().GuiGetFocusOwner() is { } focused && !picker.IsAncestorOf(focused)) return;
        button.GrabFocus();
    }

    private void AddManaAllocationPicker()
    {
        if (_view is null || _sending || GameplayBlocked || !_presentation.PriorityTable)
        { _manaAllocation = null; return; }
        if (_manaAllocation is null || !ReferenceEquals(_manaAllocation.View, _view))
        {
            _manaAllocation = null;
            _manaAllocation?.SelectOption(_selectedOptions.Count == 1 ? _selectedOptions[0] : null);
        }
        if (_manaAllocation is not { } selection) return;
        var control = new ManaAllocationPicker {
            Selection = selection, Player = _view.Players.Single(p => p.Id == _view.Viewer)
        };
        control.ColorRequested += key => {
            if (!CanUseManaAllocation(control, selection) || !selection.Add(key)) return;
            var restoreFocus = GetViewport().GuiGetFocusOwner() is { } focused && control.IsAncestorOf(focused);
            _selectedOptions.Clear();
            if (selection.SelectedOptionId is { } id) _selectedOptions.Add(id);
            BuildActions();
            if (restoreFocus) RestoreManaAllocationFocus(selection, key);
        };
        control.ResetRequested += () => {
            if (!CanUseManaAllocation(control, selection)) return;
            var restoreFocus = GetViewport().GuiGetFocusOwner() is { } focused && control.IsAncestorOf(focused);
            selection.Clear(); _selectedOptions.Clear(); BuildActions();
            if (restoreFocus) RestoreManaAllocationFocus(selection, null);
        };
        _actions.AddChild(control);
    }

    private void RestoreManaAllocationFocus(ManaAllocationSelection selection, string? key)
    {
        if (_actions.GetNodeOrNull<ManaAllocationPicker>("ManaAllocation") is not { } current
            || !CanUseManaAllocation(current, selection)) return;
        if (key is null) current.GetNode<Button>("ResetAllocation").GrabFocus();
        else if (!current.GetNode<ManaPoolPanel>("ManaPool").FocusRequest(key)
            && selection.SelectedOptionId is not null && !_primary.Disabled)
            _primary.GrabFocus();
    }

    private bool CanUseManaAllocation(ManaAllocationPicker control, ManaAllocationSelection selection) =>
        IsInsideTree() && !IsQueuedForDeletion() && IsVisibleInTree() && !GameplayBlocked && !_sending
        && control.IsInsideTree() && !control.IsQueuedForDeletion() && control.IsVisibleInTree()
        && ReferenceEquals(selection, _manaAllocation) && ReferenceEquals(selection.View, _view)
        && ReferenceEquals(selection.Decision, _view?.PendingDecisions.FirstOrDefault());
}
