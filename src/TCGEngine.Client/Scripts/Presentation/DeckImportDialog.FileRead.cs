// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

public partial class DeckImportDialog
{
    private CancellationTokenSource? _fileRead;
    private bool _fileReading;
    private long _draftRevision;

    private bool CanApplyFileRead(CancellationTokenSource read) => IsInstanceValid(this)
        && IsInsideTree() && !IsQueuedForDeletion() && ReferenceEquals(_fileRead, read);

    private void UpdateImportBusy()
    {
        var busy = _fileReading || _importPending;
        _send.Disabled = busy;
        _progress.Visible = busy;
    }

    /// <summary>Reads the chooser's file without blocking the scene thread or replacing newer edits.</summary>
    public async Task LoadDeckFileAsync(string path)
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _importPending) return;
        _fileRead?.Cancel();
        var read = new CancellationTokenSource();
        _fileRead = read;
        var revision = _draftRevision;
        var originalName = _name.Text;
        var originalText = _text.Text;
        bool DraftUnchanged() => _draftRevision == revision && _name.Text == originalName && _text.Text == originalText;
        _fileReading = true;
        SetzeStatus(UiLocalization.Text("deck_import.status.reading"));
        UpdateImportBusy();
        try
        {
            // Let the UI process its busy state before opening/statting even a tiny file.
            var tree = GetTree();
            // The tree, not the removable dialog, owns this one-frame awaiter.
            // Otherwise QueueFree disconnects it before cancellation/finally can run.
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!CanApplyFileRead(read)) return;
            var contents = await DeckTextFileReader.ReadAsync(path, UserDeckStore.MaxDeckChars, read.Token)
                .WaitAsync(TimeSpan.FromSeconds(10), read.Token);
            if (!CanApplyFileRead(read)) return;
            if (!DraftUnchanged())
            {
                SetzeStatus(UiLocalization.Text("deck_import.status.read_discarded"));
                return;
            }
            var name = System.IO.Path.GetFileNameWithoutExtension(path);
            if (!string.IsNullOrWhiteSpace(name)) _name.Text = name;
            _text.Text = contents;
            SetzeStatus(UiLocalization.Text("deck_import.status.read", contents.Length, System.IO.Path.GetFileName(path)));
        }
        catch (OperationCanceledException) when (read.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            if (CanApplyFileRead(read) && DraftUnchanged())
                SetzeStatus(ex is InvalidDataException ? UiLocalization.Text("deck_import.status.read_too_large", UserDeckStore.MaxDeckChars)
                    : ex is TimeoutException ? UiLocalization.Text("deck_import.status.read_timeout")
                    : UiLocalization.Text("deck_import.status.read_failed", ex.Message), true);
        }
        finally
        {
            read.Cancel();
            if (ReferenceEquals(_fileRead, read))
            {
                _fileRead = null; _fileReading = false;
                if (IsInstanceValid(this) && IsInsideTree() && !IsQueuedForDeletion()) UpdateImportBusy();
            }
            read.Dispose();
        }
    }

    public override void _ExitTree() => _fileRead?.Cancel();
}
