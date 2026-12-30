// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Asks before downloading card illustrations, then downloads what the player agreed to.
/// </summary>
/// <remarks>
/// <para>
/// <b>Nothing starts without the button.</b> The constructor does not download; the player reads
/// how many images, from where, into which folder, and presses start. A library that filled
/// itself while a player was reading a dialog is a library that filled a disk they did not
/// agree to fill, and the confirmation is the only part of this that cannot be added later.
/// </para>
/// <para>
/// <b>One image at a time, with a count that moves.</b> A progress bar that jumps from zero to
/// full, or a spinner, tells the player nothing about how long is left. A counter of
/// "37 / 120" does, and it is the difference between waiting and closing the window.
/// </para>
/// <para>
/// <b>Cancelling keeps what arrived.</b> The store writes each image as it completes, so a
/// player who stops at 37 has 37. The label says so, because a player who cancels and comes back
/// to a dialog claiming 0 would reasonably assume the first 37 are gone.
/// </para>
/// <para>
/// <b>The report is per outcome, not one line.</b> "Fertig" and "3 abgelehnt" are different
/// results and merging them would leave a player unable to tell a missing card from a corrupt
/// download - which is the one distinction that decides whether they should try again.
/// </para>
/// </remarks>
public partial class CardImageDialog : Control
{
    private CardImageStore _store = null!;
    private ICardImageProvider _provider = null!;
    private readonly Func<(CardImageStore Store, ICardImageProvider Provider, IDisposable? Owner, string? StorageFallback)>? _sourceFactory;
    private (CardImageStore Store, ICardImageProvider Provider, IDisposable? Owner, string? StorageFallback)? _preparedSource;
    private readonly IReadOnlyList<CardImageKey> _wanted;
    private CardImagePlan? _plan;
    private readonly bool _prepareInBackground;
    private bool _preparing;

    private Label _status = null!;
    private Label _counts = null!;
    private Label _reuseNotice = null!;
    private ProgressBar _progress = null!, _dockProgress = null!;
    private Label _summary = null!, _have = null!;
    private Button _start = null!;
    private Button _stop = null!;
    private readonly System.Collections.Concurrent.ConcurrentQueue<object> _updates = new();
    private sealed record Started(int Total);
    private sealed record Finished(bool Cancelled, string? Error, bool CacheFailure, CardImagePlan? Plan, bool NoRequests);
    private sealed record Prepared(CardImagePlan? Plan, string? Error,
        (CardImageStore Store, ICardImageProvider Provider, IDisposable? Owner, string? StorageFallback)? Source = null);
    private ColorRect _shade = null!;
    private CenterContainer _center = null!;
    private PanelContainer _dock = null!;
    private Label _dockStatus = null!;
    private Button _background = null!;
    private Button _dockAction = null!;
    private CancellationTokenSource? _run;
    private Task? _worker;
    private Task? _cancellationTask;
    private int _cancellationFailureReported;
    private int _processed, _total, _saved, _rejected, _failed, _skipped;
    private bool _closeWhenFinished;
    private bool _exited;
    private bool _manifestRetryNeeded;
    private bool _checkingStart;
    private readonly IDisposable? _ownedProvider;
    public bool IsRunning => _run is not null;
    public event Action? Closed;

    /// <summary>The player pressed the download button: consent for this source, which a game may keep for later sights.</summary>
    public event Action? DownloadStarted;
    private bool CanInteract => !_exited && GodotObject.IsInstanceValid(this) && IsInsideTree() && !IsQueuedForDeletion();

    /// <summary>Creates the dialog over one deck's illustrations.</summary>
    /// <param name="store">Where the images land.</param>
    /// <param name="provider">Which service is asked.</param>
    /// <param name="wanted">The distinct cards the deck names, in deck order.</param>
    public CardImageDialog(
        CardImageStore store,
        ICardImageProvider provider,
        IReadOnlyList<CardImageKey> wanted, IDisposable? ownedProvider = null)
        : this(store, provider, wanted, ownedProvider, false) { }

    public CardImageDialog(CardImageStore store, ICardImageProvider provider,
        IReadOnlyList<CardImageKey> wanted, IDisposable? ownedProvider, bool prepareInBackground)
    {
        _store = store;
        _provider = provider;
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(wanted);
        _wanted = CardImageLibrary.NeededFor(wanted).DistinctBy(key => key.Key, StringComparer.OrdinalIgnoreCase).ToArray();
        _ownedProvider = ownedProvider;
        _prepareInBackground = prepareInBackground;
        if (!prepareInBackground) _plan = new CardImageDownloader(store, provider).Plan(_wanted);
    }

    internal CardImageDialog(Func<(CardImageStore Store, ICardImageProvider Provider, IDisposable? Owner, string? StorageFallback)> sourceFactory,
        IReadOnlyList<CardImageKey> wanted)
    {
        ArgumentNullException.ThrowIfNull(sourceFactory);
        ArgumentNullException.ThrowIfNull(wanted);
        _sourceFactory = sourceFactory;
        _wanted = CardImageLibrary.NeededFor(wanted).DistinctBy(key => key.Key, StringComparer.OrdinalIgnoreCase).ToArray();
        _prepareInBackground = true;
    }

    public override void _Ready()
    {
        Name = "CardImageDialog";
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var shade = _shade = new ColorRect
        {
            Color = new Color(0, 0, 0, .82f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var center = _center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var panel = _detailsPanel = new PanelContainer { CustomMinimumSize = new Vector2(670, 0) };
        MatchStyle.AddBox(panel, "panel", MatchStyle.Panel, MatchStyle.Gold, 12);
        center.AddChild(panel);
        // The words may scroll under a finger; everything else of the window moves it.
        WindowDrag.Attach(panel, by => _center.Position += by, point => _detailsScroll.GetGlobalRect().HasPoint(point)
            && _detailsScroll.GetVScrollBar() is { } bar && bar.MaxValue > bar.Page);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 16);
        panel.AddChild(content);

        content.AddChild(MatchStyle.Label("images.title", 27, MatchStyle.Gold));

        _detailsScroll = new ScrollContainer { Name = "ImageDetailsScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        content.AddChild(_detailsScroll);
        _detailsBody = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _detailsBody.AddThemeConstantOverride("separation", 16);
        _detailsScroll.AddChild(_detailsBody);

        // Show the selected-card scope before consent; locale refresh must not rerun disk planning.
        _summary = MatchStyle.Label("", 17); _detailsBody.AddChild(_summary);
        _have = MatchStyle.Label("", 16, MatchStyle.Muted); _detailsBody.AddChild(_have);
        if (_prepareInBackground) RefreshPlanText(); else RefreshPlan();

        _sourceLabel = MatchStyle.Label("", 16, MatchStyle.Muted); _detailsBody.AddChild(_sourceLabel);
        _destinationLabel = MatchStyle.Label("", 15, MatchStyle.Muted); _detailsBody.AddChild(_destinationLabel);

        // Preserve the fallback folder as supplied data, while translating the sentence and caption around it.
        _storageFallback = CardImageLoader.FallbackFolder;
        _storageNote = MatchStyle.Label("", 15, MatchStyle.Danger);
        _storageNote.Visible = ShowStorageNote;
        _detailsBody.AddChild(_storageNote);

        _status = MatchStyle.Label(string.Empty, 17);
        _detailsBody.AddChild(_status);
        _reuseNotice = MatchStyle.Label("images.notice.existing_selection", 16, MatchStyle.Gold);
        _reuseNotice.Name = "ExistingImageSelectionNotice";
        _reuseNotice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _reuseNotice.Visible = false;
        _detailsBody.AddChild(_reuseNotice);

        _counts = MatchStyle.Label(string.Empty, 15, MatchStyle.Muted);
        _detailsBody.AddChild(_counts);
        _progress = new ProgressBar { Name = "DownloadProgress", CustomMinimumSize = new Vector2(0, 14), ShowPercentage = false };
        _detailsBody.AddChild(_progress);

        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 12);
        content.AddChild(actions);

        _start = MatchStyle.Button("images.action.start");
        _start.Name = "Start";
        FrontendStyle.StyleAction(_start, primary: true);
        UiActionGlyphs.Apply(_start, UiActionGlyph.Artwork);
        _start.Pressed += Start;
        actions.AddChild(_start);

        _stop = MatchStyle.Button("images.action.cancel");
        _stop.Name = "Stop";
        _stop.Pressed += Cancel;
        _stop.Visible = false;
        actions.AddChild(_stop);

        var schliessen = MatchStyle.Button("images.action.close");
        schliessen.Name = "Close";
        schliessen.Pressed += Close; BackKey.Leaves(schliessen, BackKey.Dialog);
        actions.AddChild(schliessen);
        _background = MatchStyle.Button("images.action.background"); _background.Name = "Background";
        _background.Pressed += Background; _background.Visible = false; actions.AddChild(_background);
        actions.MoveChild(_background, _start.GetIndex() + 1);
        _dock = FrontendStyle.Panel(10); _dock.Name = "ImageDownloadDock"; AddChild(_dock);
        _dock.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _dock.OffsetLeft = -440; _dock.OffsetRight = -14; _dock.OffsetTop = 68; _dock.OffsetBottom = 140;
        var dockContent = _dockContent = FrontendStyle.Column(6); _dock.AddChild(dockContent);
        _dockStatus = MatchStyle.Label("", 14); dockContent.AddChild(_dockStatus);
        _dockStatus.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _dockProgress = new ProgressBar { Name = "BackgroundProgress", CustomMinimumSize = new Vector2(0, 8), ShowPercentage = false };
        dockContent.AddChild(_dockProgress);
        var dockActions = _dockActions = FrontendStyle.Row(8); dockContent.AddChild(dockActions);
        var details = MatchStyle.Button("images.action.details"); details.Name = "Details"; details.Pressed += ShowDetails; dockActions.AddChild(details);
        var stop = _dockAction = MatchStyle.Button("images.action.stop"); stop.Name = "BackgroundStop"; stop.Pressed += DockAction; dockActions.AddChild(stop);
        _dock.Visible = false;
        InitializeDockLayout();
        SetProcess(false);

        // Supplied provider/path/error data must not become the modal's minimum
        // width. Keep the complete text, wrap it inside the existing consent panel.
        foreach (var label in new[] { _sourceLabel, _destinationLabel, _storageNote!, _status })
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            label.MouseFilter = MouseFilterEnum.Pass;
        }
        _localizationReady = true;
        if (_prepareInBackground) BeginPreparation();
        else
        {
            SetStatus(_plan!.Requests > 0 ? "images.status.not_started" : "images.status.no_requests");
            RefreshLanguage(); RefreshBackgroundButton();
        }
        InitializeKeyboardFocus(schliessen);
        Resized += QueueDetailsLayout; Resized += CentreDetails;
        _detailsBody.MinimumSizeChanged += QueueDetailsLayout;
        _detailsPanel.MinimumSizeChanged += QueueDetailsLayout;
        QueueDetailsLayout();
    }

    private void BeginPreparation()
    {
        if (!CanInteract || _preparing || IsRunning) return;
        _preparing = true; _showTerminalDock = true;
        _start.Disabled = true; _stop.Visible = false; _background.Visible = false;
        SetStatus("images.status.preparing"); RefreshLanguage(); SetProcess(true);
        // Manifest parsing and initial file-presence checks belong to the worker, not the scene.
        // This only prepares consent; RunAsync still requires an explicit Start.
        _worker = Task.Run(() =>
        {
            try
            {
                // The factory captures engine facts on the scene thread, but performs root probes and source setup here.
                if (_sourceFactory is not null && _preparedSource is null) _preparedSource = _sourceFactory();
                var store = _preparedSource?.Store ?? _store;
                var provider = _preparedSource?.Provider ?? _provider;
                store.Load();
                _updates.Enqueue(new Prepared(new CardImageDownloader(store, provider).Plan(_wanted), null, _preparedSource));
            }
            catch (Exception error) { _updates.Enqueue(new Prepared(null, error.Message, _preparedSource)); }
        });
    }

    public void ShowDetails()
    {
        if (!CanInteract) return;
        var wasBackground = !_center.Visible;
        _shade.Visible = _center.Visible = true; _dock.Visible = false; ZIndex = FrontendStyle.DialogLayer;
        QueueDockLayout();
        MouseFilter = MouseFilterEnum.Stop;
        if (wasBackground) FocusDetails();
    }

    /// <summary>Keep the consented scope and worker unchanged while explaining why a new request was not added.</summary>
    public void ShowExistingSelection()
    {
        if (!CanInteract) return;
        ShowDetails();
        _reuseNotice.Visible = true;
    }

    /// <summary>
    /// One word, one meaning: while nothing runs the button starts the download and then docks the window ("download in
    /// the background"); while a download runs it only docks. An idle dialog is never docked.
    /// </summary>
    private void RefreshBackgroundButton()
    {
        if (_background is null || !IsInstanceValid(_background)) return;
        var idleReady = !IsRunning && !_preparing && _plan is { Requests: > 0 } && _start is { Disabled: false, Visible: true } && !_closeWhenFinished;
        _background.Visible = IsRunning || idleReady;
        var key = IsRunning ? "images.action.background" : "images.action.start_background";
        if (_background.Text != key) _background.Text = key;
    }

    private void Background()
    {
        if (!CanInteract) return;
        if (!IsRunning)
        {
            Start();
            if (!IsRunning) return;
        }
        _shade.Visible = _center.Visible = false; _dock.Visible = true; ZIndex = FrontendStyle.DockLayer;
        QueueDockLayout();
        MouseFilter = MouseFilterEnum.Ignore;
        _start.ReleaseFocus(); _background.ReleaseFocus();
        RestoreScreenFocus();
    }

    private void Start()
    {
        // Tree exit retires the owned provider; even a reattached retained dialog cannot reuse it.
        if (!CanInteract) return;
        // Consent belongs to the live details panel, not a moved or unavailable button.
        if (_start is null || !IsInstanceValid(_start) || _start.IsQueuedForDeletion()
            || !_start.IsVisibleInTree() || _start.Disabled
            || _center is null || !IsInstanceValid(_center) || _center.IsQueuedForDeletion()
            || !IsAncestorOf(_center) || !_center.IsAncestorOf(_start)) return;
        // One writer owns this store; refresh missing images rather than reusing the initial preview.
        if (_preparing || IsRunning || _closeWhenFinished) return;
        if (_plan is null) { BeginPreparation(); return; }
        var downloader = new CardImageDownloader(_store, _provider);
        var repairManifest = _manifestRetryNeeded;
        _run = new CancellationTokenSource(); var cancellation = _run.Token;
        DownloadStarted?.Invoke();
        _cancellationTask = null; _cancellationFailureReported = 0;
        _start.Disabled = true; _stop.Visible = _background.Visible = true;
        _showTerminalDock = false; _checkingStart = true;
        SetStatus("images.status.preparing");
        UpdateCounts(); SetProcess(true);
        // Blocking providers and filesystem work must also stay off Godot's main thread.
        _worker = Task.Run(async () =>
        {
            var cancelled = false; string? failure = null; var cacheFailure = false;
            var saveManifest = repairManifest; var noRequests = false;
            try
            {
                var missing = downloader.Missing(_wanted).ToArray();
                cancellation.ThrowIfCancellationRequested();
                // Revalidate after consent, including deleted files and zero-fetch index repairs.
                noRequests = missing.Length == 0 && !repairManifest;
                if (!noRequests)
                {
                    saveManifest = true;
                    _updates.Enqueue(new Started(missing.Length));
                    await downloader.RunAsync(missing, missing.Length, TimeSpan.FromMilliseconds(750),
                        result =>
                        {
                            try
                            {
                                if (result.Outcome == CardImageOutcome.Saved) _store.SaveManifest();
                            }
                            finally
                            {
                                // Pixels are already committed; a failed index must not erase their outcome.
                                // On success, persist first so artwork refresh still sees the accepted manifest.
                                _updates.Enqueue(result);
                            }
                        }, cancellation).ConfigureAwait(false);
                }
                cancelled = cancellation.IsCancellationRequested;
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { cancelled = true; }
            catch (Exception ex) { failure = ex.Message; }
            finally
            {
                try { if (saveManifest) { Directory.CreateDirectory(_store.Root); _store.SaveManifest(); } }
                catch (Exception ex) { failure = ex.Message; cacheFailure = true; }
                // The final selected-file scan can block too; only publish its result to the scene.
                CardImagePlan? plan = null;
                try { plan = downloader.Plan(_wanted); }
                catch (Exception ex) { failure ??= ex.Message; }
                // Translate on the scene thread, including after a language change during this worker.
                _updates.Enqueue(new Finished(cancelled || cancellation.IsCancellationRequested, failure, cacheFailure, plan, noRequests));
            }
        });
    }

    private void Cancel()
    {
        if (!CanInteract) return;
        RequestCancellation(_run);
        if (IsRunning) SetStatus("images.status.cancelling");
    }

    private void RequestCancellation(CancellationTokenSource? cancellation)
    {
        // CancelAsync sets the token immediately without running provider callbacks on the scene thread.
        if (cancellation is not null) _cancellationTask ??= cancellation.CancelAsync();
    }

    private void ObserveCancellationFailure()
    {
        if (_cancellationTask?.Exception is { } error && Interlocked.Exchange(ref _cancellationFailureReported, 1) == 0)
            Console.Error.WriteLine($"[CardImage] Cancellation callback failed ({error.GetType().Name}).");
    }

    private void DockAction()
    {
        if (!CanInteract) return;
        if (IsRunning) Cancel();
        else Close();
    }

    private void Close()
    {
        if (!CanInteract) return;
        if (!IsRunning) { QueueFree(); return; }
        _closeWhenFinished = true; Cancel();
    }

    public override void _Process(double delta)
    {
        if (!CanInteract) return;
        RefreshBackgroundButton();
        // Finished may already be queued while a provider's cancellation callback still owns resources.
        if (_cancellationTask is { IsCompleted: false }) return;
        ObserveCancellationFailure();
        // The worker never touches Godot objects; progress and lifetime changes happen here.
        // A resumed UI must yield between batches of artwork refreshes, even after a long stall.
        // Keep Finished in FIFO order so retries cannot overlap unconsumed results.
        const int updatesPerFrame = 16;
        for (var consumed = 0; consumed < updatesPerFrame && _updates.TryDequeue(out var update); consumed++)
        {
            if (update is Prepared prepared)
            {
                if (prepared.Source is { } source)
                {
                    _store = source.Store; _provider = source.Provider;
                    _storageFallback = source.StorageFallback;
                }
                _preparing = false; _plan = _displayPlan = prepared.Plan;
                _start.Disabled = false;
                if (prepared.Error is not null)
                {
                    _start.Text = "images.action.retry";
                    SetStatus("images.status.failed", prepared.Error);
                }
                else
                {
                    _start.Text = "images.action.start";
                    SetStatus(_plan!.Requests > 0 ? "images.status.not_started" : "images.status.no_requests");
                }
                RefreshLanguage(); SetProcess(false); RefreshBackgroundButton();
            }
            else if (update is Started started)
            {
                _checkingStart = false;
                _total = started.Total; _processed = _saved = _failed = _rejected = _skipped = 0;
                SetStatus(_run?.IsCancellationRequested == true ? "images.status.cancelling" : "images.status.running");
                UpdateCounts();
            }
            else if (update is CardImageResult result)
            {
                _processed++;
                switch (result.Outcome)
                {
                    case CardImageOutcome.Saved:
                        _saved++; CardArtworkCache.Refresh(GetTree(), _store.GameId, result.Key); break;
                    case CardImageOutcome.Failed: _failed++; break;
                    case CardImageOutcome.Rejected: _rejected++; break;
                    case CardImageOutcome.NotOffered: _skipped++; break;
                }
                if (result.Outcome is CardImageOutcome.Failed or CardImageOutcome.Rejected)
                    // Provider/storage details can contain credentials, paths or private card identities.
                    GD.Print($"[CardImage] Background image request: {result.Outcome}. The image remains retryable.");
                UpdateCounts();
            }
            else if (update is Finished finished)
            {
                if (_checkingStart && !finished.NoRequests)
                    _total = _processed = _saved = _failed = _rejected = _skipped = 0;
                _checkingStart = false;
                _plan = _displayPlan = finished.Plan;
                _manifestRetryNeeded = finished.CacheFailure;
                _run?.Dispose(); _run = null;
                _start.Disabled = false; _start.Text = "images.action.retry";
                _stop.Visible = false;
                _showTerminalDock = true;
                if (finished.Cancelled && finished.CacheFailure)
                    SetStatus("images.status.cancelled_cache_failed", _saved, finished.Error ?? string.Empty);
                else if (finished.Cancelled && finished.Error is not null)
                    SetStatus("images.status.cancelled_failed", _saved, finished.Error);
                else if (finished.Error is not null) SetStatus(finished.CacheFailure ? "images.status.cache_failed" : "images.status.failed", finished.Error);
                else if (finished.Cancelled) SetStatus("images.status.cancelled", _saved);
                else if (finished.NoRequests) SetStatus("images.status.no_available");
                else SetStatus("images.status.complete", _saved, _failed, _rejected, _skipped);
                RefreshLanguage(); SetProcess(false); RefreshBackgroundButton();
                if (_closeWhenFinished) QueueFree();
            }
        }
    }

    private void RefreshPlan()
    {
        _displayPlan = new CardImageDownloader(_store, _provider).Plan(_wanted);
        RefreshPlanText();
    }

    private void UpdateCounts()
    {
        _counts.Text = UiLocalization.Text("images.counts", _processed, _total, _saved, _failed, _rejected, _skipped);
        _counts.Visible = _progress.Visible = _dockProgress.Visible = !_checkingStart;
        var showStatus = ShowDockStatus;
        _dockStatus.Text = showStatus ? DockStatusText : UiLocalization.Text("images.dock", _processed, _total, _saved);
        if (_backgroundSlot is not null && !showStatus) _dockStatus.Text = $"{_processed} / {_total}";
        _dockStatus.TooltipText = showStatus ? _status.Text : _counts.Text;
        // Completed attempts are not necessarily saved images; the outcome counters remain explicit.
        foreach (var bar in new[] { _progress, _dockProgress })
        {
            bar.MaxValue = Math.Max(1, _total);
            bar.Value = _processed;
            bar.TooltipText = _counts.Text;
        }
    }

    public override void _ExitTree()
    {
        if (_exited) return;
        RetireKeyboardFocus();
        RetireDetailsLayout();
        RetireDockLayout();
        _exited = true;
        var cancellation = _run; _run = null;
        RequestCancellation(cancellation);
        // Both the real fetch and every cancellation callback must release the owned provider.
        var lifetime = _worker;
        if (_cancellationTask is { } callbacks)
            lifetime = lifetime is null ? callbacks : Task.WhenAll(lifetime, callbacks);
        if (lifetime is not null)
            _ = lifetime.ContinueWith(completed => {
                _ = completed.Exception; ObserveCancellationFailure();
                cancellation?.Dispose(); (_ownedProvider ?? _preparedSource?.Owner)?.Dispose(); },
                CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        else (_ownedProvider ?? _preparedSource?.Owner)?.Dispose();
        Closed?.Invoke();
    }
}
