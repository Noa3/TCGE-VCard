// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>What the background loading of card pictures does right now.</summary>
public enum BackgroundPicturesPhase
{
    /// <summary>The player switched it off, or never agreed.</summary>
    Off,
    /// <summary>Asking for pictures, or about to.</summary>
    Working,
    /// <summary>Everything the source offers is stored.</summary>
    AllThere,
    /// <summary>The network is metered and the player did not allow mobile data.</summary>
    WaitingForWifi,
    /// <summary>Several requests failed in a row; the next try comes later.</summary>
    NoConnection,
    /// <summary>The disk is full; nothing more is asked until the next try.</summary>
    DiskFull,
}

/// <summary>A snapshot of the background loading, for the options line and the main menu's bar.</summary>
/// <param name="Have">Pictures of the plan that are stored.</param>
/// <param name="Total">Pictures the source is believed to offer (the plan without the ones it answered 404 for).</param>
/// <param name="Bytes">What the stored pictures of the plan take on disk.</param>
public sealed record BackgroundPicturesStatus(BackgroundPicturesPhase Phase, int Have, int Total, long Bytes)
{
    public static BackgroundPicturesStatus Off { get; } = new(BackgroundPicturesPhase.Off, 0, 0, 0);

    /// <summary>Pictures the source offers that are not stored yet.</summary>
    public int Missing => Math.Max(0, Total - Have);

    /// <summary>The catalogue key of the main menu's short line; its arguments are always Have and Total. A loading that stands still says why.</summary>
    public string BarKey => Phase switch
    {
        BackgroundPicturesPhase.WaitingForWifi => "pictures.bar.wifi",
        BackgroundPicturesPhase.NoConnection => "pictures.bar.offline",
        BackgroundPicturesPhase.DiskFull => "pictures.bar.disk",
        BackgroundPicturesPhase.Off => "pictures.bar.off",
        _ => "pictures.bar",
    };

    /// <summary>The catalogue key of the one line that tells the state, and its arguments (Have, Total, megabytes).</summary>
    public (string Key, object[] Arguments) Line()
    {
        var megabytes = (int)Math.Round(Bytes / 1048576.0);
        return Phase switch
        {
            BackgroundPicturesPhase.AllThere => ("pictures.state.all", [Total]),
            BackgroundPicturesPhase.WaitingForWifi => ("pictures.state.wifi", [Have, Total]),
            BackgroundPicturesPhase.NoConnection => ("pictures.state.offline", [Have, Total]),
            BackgroundPicturesPhase.DiskFull => ("pictures.state.disk", [Have, Total]),
            BackgroundPicturesPhase.Off => Have > 0 ? ("pictures.state.off_some", [Have, megabytes]) : ("pictures.state.off", []),
            _ => ("pictures.state.progress", [Have, Total, megabytes]),
        };
    }
}

/// <summary>Which pictures the background loading asks for, and in which order.</summary>
public static class CardPicturePlan
{
    /// <summary>The keys of every tier in order, each key once (its first place counts).</summary>
    public static IReadOnlyList<CardImageKey> Order(IEnumerable<IEnumerable<CardImageKey>> tiers)
    {
        ArgumentNullException.ThrowIfNull(tiers);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ordered = new List<CardImageKey>();
        foreach (var tier in tiers)
            foreach (var key in tier)
                if (seen.Add(key.Key)) ordered.Add(key);
        return ordered;
    }

    /// <summary>Whether a failure text says the disk has no room (Linux, Android and Windows wording).</summary>
    public static bool IsDiskFull(string? message) => message is not null
        && (message.Contains("No space left", StringComparison.OrdinalIgnoreCase)
            || message.Contains("not enough space", StringComparison.OrdinalIgnoreCase)
            || message.Contains("disk is full", StringComparison.OrdinalIgnoreCase)
            || message.Contains("insufficient disk space", StringComparison.OrdinalIgnoreCase));
}

/// <summary>When the background loading gives up for a while after failures, and when it tries again.</summary>
/// <param name="failuresInARow">So many failures in a row end a run of tries.</param>
/// <param name="retryAfter">The longest wait for the next run.</param>
/// <param name="firstRetry">
/// The first wait; each further one is twice as long, up to <paramref name="retryAfter"/>. A phone that wakes up has no network for some
/// seconds, and the full wait for that looked like a loading that had stopped for good.
/// </param>
public sealed class PictureBackoff(int failuresInARow, TimeSpan retryAfter, Func<DateTime>? now = null, TimeSpan? firstRetry = null)
{
    private readonly Func<DateTime> _now = now ?? (() => DateTime.UtcNow);
    private int _failures;
    private DateTime _until = DateTime.MinValue;
    private TimeSpan _wait = firstRetry ?? retryAfter;

    /// <summary>Whether the loading is waiting for its next try.</summary>
    public bool Waiting => _now() < _until;

    /// <summary>Failures since the last success.</summary>
    public int Failures => _failures;

    public void Succeeded() { _wait = firstRetry ?? retryAfter; Reset(); }

    /// <summary>Tries again now: the network came back, or the player asked for it.</summary>
    public void Reset() { _failures = 0; _until = DateTime.MinValue; }

    /// <summary>Counts a failure; true when this one ended the run of tries.</summary>
    public bool Failed()
    {
        if (++_failures < failuresInARow) return false;
        _until = _now() + _wait;
        _wait = _wait * 2 < retryAfter ? _wait * 2 : retryAfter;
        _failures = 0;
        return true;
    }

    /// <summary>Waits for the next try without counting a failure (a full disk).</summary>
    public void Stop() => _until = _now() + retryAfter;
}

/// <summary>What the runner needs to know about its surroundings; every member is polled, none blocks.</summary>
public sealed class BackgroundPictureOptions
{
    /// <summary>False while the player has it switched off.</summary>
    public Func<bool> Enabled { get; init; } = () => true;
    public Func<bool> Metered { get; init; } = () => false;
    public Func<bool> AllowMetered { get; init; } = () => false;
    public Func<bool> MatchRunning { get; init; } = () => false;
    /// <summary>True while another writer (a download dialog) works in the same folder.</summary>
    public Func<bool> Held { get; init; } = () => false;
    public TimeSpan Pause { get; init; } = TimeSpan.FromMilliseconds(1500);
    public TimeSpan MatchPause { get; init; } = TimeSpan.FromSeconds(6);
    /// <summary>The pause before a picture the running match shows now: nobody should look at an empty card for the sake of the others.</summary>
    public TimeSpan ShownPause { get; init; } = TimeSpan.FromMilliseconds(250);
    /// <summary>The pause before a picture the running match may show soon (the rest of the player's own deck).</summary>
    public TimeSpan SoonPause { get; init; } = TimeSpan.FromMilliseconds(1200);
    public TimeSpan Poll { get; init; } = TimeSpan.FromMilliseconds(500);
    public TimeSpan RetryAfter { get; init; } = TimeSpan.FromMinutes(5);
    /// <summary>The wait after the first run of failures; it doubles up to <see cref="RetryAfter"/>.</summary>
    public TimeSpan FirstRetry { get; init; } = TimeSpan.FromSeconds(15);
    public int FailuresInARow { get; init; } = 3;
    public Func<DateTime> Now { get; init; } = () => DateTime.UtcNow;
}

/// <summary>
/// Loads the pictures of a plan in the background: one request at a time, a pause between, until all are stored.
/// </summary>
/// <remarks>
/// Built on <see cref="CardImageDownloader"/> and <see cref="CardImageStore"/> (atomic writes). A card the source answered
/// 404 for is written to a file of its own and never asked again; a failure is counted and, after a few in a row, the
/// runner waits some minutes. A picture that is looked at is moved to the front by <see cref="Promote"/>, and a running match
/// says with <see cref="Want"/> which ones it shows and which it may show soon; those do not wait out the match's long pause.
/// </remarks>
public sealed class BackgroundPictureRunner : IDisposable
{
    private const string MissingFileName = "background-missing.txt";
    private readonly CardImageStore _store;
    private readonly CardImageDownloader _downloader;
    private readonly BackgroundPictureOptions _options;
    private readonly PictureBackoff _backoff;
    private readonly object _gate = new();
    private readonly List<CardImageKey> _pending = [];
    private readonly List<CardImageKey> _plan = [];
    private readonly HashSet<string> _planKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _notOffered = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _skipped = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _stop = new();
    // Not disposed: a late caller may still release it, and it holds nothing of the system's.
    private readonly SemaphoreSlim _wake = new(0);
    private readonly List<string> _looked = [];
    private IReadOnlyList<string> _shown = [], _soon = [];
    private Task? _worker;
    private int _have, _total, _requests;
    private long _bytes;
    private BackgroundPicturesPhase _phase = BackgroundPicturesPhase.Working;
    private bool _wasHeld;
    private volatile bool _retryNow;

    public BackgroundPictureRunner(CardImageStore store, ICardImageProvider provider, IReadOnlyList<CardImageKey> plan,
        BackgroundPictureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(plan);
        _store = store;
        _options = options ?? new BackgroundPictureOptions();
        _downloader = new CardImageDownloader(store, provider);
        _backoff = new PictureBackoff(_options.FailuresInARow, _options.RetryAfter, _options.Now, _options.FirstRetry);
        foreach (var line in ReadMissing()) _notOffered.Add(line);
        foreach (var key in plan)
        {
            if (!_planKeys.Add(key.Key)) continue;
            _plan.Add(key);
            if (_notOffered.Contains(key.Key)) { _store.MarkMissing(key); continue; }
            _total++;
            if (Stored(key)) { _have++; _bytes += _store.Find(key)!.Size; }
            else _pending.Add(key);
        }
    }

    /// <summary>Raised on the worker's thread after a picture was stored.</summary>
    public event Action<CardImageKey>? Saved;

    /// <summary>Raised on the worker's thread whenever the status changed.</summary>
    public event Action<BackgroundPicturesStatus>? Changed;

    /// <summary>Requests made so far.</summary>
    public int Requests => Volatile.Read(ref _requests);

    public int Pending { get { lock (_gate) return _pending.Count; } }

    public BackgroundPicturesStatus Status
    {
        get
        {
            lock (_gate)
                return new BackgroundPicturesStatus(_pending.Count == 0 && _phase == BackgroundPicturesPhase.Working
                    ? BackgroundPicturesPhase.AllThere : _phase, _have, _total, _bytes);
        }
    }

    /// <summary>Starts the worker; nothing is requested when nothing is missing.</summary>
    public void Start() => _worker ??= Task.Run(WorkAsync);

    /// <summary>Ends a wait after failures; the worker asks again within its next poll.</summary>
    public void RetryNow() => _retryNow = true;

    /// <summary>Moves a picture that is looked at now to the front, or queues it when the plan did not name it.</summary>
    public bool Promote(CardImageKey key)
    {
        lock (_gate)
        {
            if (_notOffered.Contains(key.Key) || Stored(key)) return false;
            var at = _pending.FindIndex(k => string.Equals(k.Key, key.Key, StringComparison.OrdinalIgnoreCase));
            if (at >= 0) _pending.RemoveAt(at);
            else if (_planKeys.Add(key.Key)) { _plan.Add(key); _total++; }
            _pending.Insert(0, key);
            _skipped.Remove(key.Key);
            _looked.RemoveAll(name => string.Equals(name, key.Key, StringComparison.OrdinalIgnoreCase));
            _looked.Insert(0, key.Key);
        }
        Wake();
        return true;
    }

    /// <summary>
    /// What the running match needs, the most wanted first; it replaces what was said before, and two empty lists end it.
    /// </summary>
    /// <param name="shown">Cards the player sees now: they come before everything else.</param>
    /// <param name="soon">Cards the player may see soon; they come next.</param>
    public void Want(IReadOnlyList<CardImageKey> shown, IReadOnlyList<CardImageKey> soon)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(soon);
        lock (_gate)
        {
            foreach (var key in shown.Concat(soon))
            {
                if (_notOffered.Contains(key.Key) || !_planKeys.Add(key.Key)) continue;
                _plan.Add(key); _total++;
                if (Stored(key)) { _have++; _bytes += _store.Find(key)!.Size; }
                else _pending.Add(key);
            }
            _shown = shown.Select(key => key.Key).ToArray(); _soon = soon.Select(key => key.Key).ToArray();
        }
        Wake();
    }

    private void Wake() { if (_wake.CurrentCount == 0) _wake.Release(); }

    /// <summary>The next picture to ask for and the pause it keeps after the last request; null when none is left. Call it under the gate.</summary>
    private (CardImageKey Key, TimeSpan Pause)? Next()
    {
        if (_pending.Count == 0) return null;
        var match = _options.MatchRunning();
        var usual = match ? _options.MatchPause : _options.Pause;
        TimeSpan AtMost(TimeSpan pause) => pause < usual ? pause : usual;
        if (_shown.Count + _looked.Count + _soon.Count > 0)
        {
            var open = new Dictionary<string, CardImageKey>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in _pending) if (!_skipped.Contains(key.Key)) open.TryAdd(key.Key, key);
            foreach (var name in _shown) if (open.TryGetValue(name, out var key)) return (key, AtMost(_options.ShownPause));
            // Outside a match somebody leafs through a thousand cards: the usual pause stays.
            foreach (var name in _looked) if (open.TryGetValue(name, out var key)) return (key, match ? AtMost(_options.ShownPause) : usual);
            foreach (var name in _soon) if (open.TryGetValue(name, out var key)) return (key, AtMost(_options.SoonPause));
        }
        foreach (var key in _pending) if (!_skipped.Contains(key.Key)) return (key, usual);
        return null;
    }

    private bool Stored(CardImageKey key) => _store.Find(key) is { } image && File.Exists(image.Path);

    private async Task WorkAsync()
    {
        var token = _stop.Token;
        System.Diagnostics.Stopwatch? asked = null;
        try
        {
            while (!token.IsCancellationRequested)
            {
                var held = _options.Held();
                if (held != _wasHeld)
                {
                    _wasHeld = held;
                    if (!held) Resync();
                }
                if (held || !_options.Enabled()) { Set(BackgroundPicturesPhase.Working, quiet: true); await Task.Delay(_options.Poll, token).ConfigureAwait(false); continue; }
                if (_retryNow) { _retryNow = false; _backoff.Reset(); }
                if (_backoff.Waiting) { await Task.Delay(_options.Poll, token).ConfigureAwait(false); continue; }
                if (_options.Metered() && !_options.AllowMetered())
                {
                    Set(BackgroundPicturesPhase.WaitingForWifi);
                    await Task.Delay(_options.Poll, token).ConfigureAwait(false);
                    continue;
                }
                (CardImageKey Key, TimeSpan Pause)? next;
                lock (_gate) next = Next();
                if (next is not { } ask)
                {
                    SaveManifest();
                    Set(BackgroundPicturesPhase.AllThere);
                    await Task.Delay(_options.Poll, token).ConfigureAwait(false);
                    continue;
                }
                Set(BackgroundPicturesPhase.Working);
                // The pause belongs to the picture that comes next, and a card that comes into sight meanwhile ends it.
                if (asked is not null && ask.Pause - asked.Elapsed is { } left && left > TimeSpan.Zero)
                {
                    await _wake.WaitAsync(left < _options.Poll ? left : _options.Poll, token).ConfigureAwait(false);
                    continue;
                }
                await AskAsync(ask.Key, token).ConfigureAwait(false);
                asked = System.Diagnostics.Stopwatch.StartNew();
            }
        }
        catch (OperationCanceledException) { }
        finally { SaveManifest(); }
    }

    private async Task AskAsync(CardImageKey key, CancellationToken token)
    {
        IReadOnlyList<CardImageResult> results;
        try { results = await _downloader.RunAsync([key], 1, TimeSpan.Zero, cancellation: token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
        catch (Exception) { results = [new CardImageResult(key, CardImageOutcome.Failed, "unexpected")]; }
        foreach (var result in results)
        {
            switch (result.Outcome)
            {
                case CardImageOutcome.Saved:
                    Interlocked.Increment(ref _requests);
                    _backoff.Succeeded();
                    // The manifest first: a count that says "stored" never runs ahead of the file that names the picture.
                    SaveManifest();
                    lock (_gate)
                    {
                        Remove(key);
                        _have++; _bytes += _store.Find(key)?.Size ?? 0;
                    }
                    Saved?.Invoke(key);
                    break;
                case CardImageOutcome.AlreadyPresent:
                    lock (_gate) { Remove(key); _have++; _bytes += _store.Find(key)?.Size ?? 0; }
                    break;
                case CardImageOutcome.NotOffered:
                    Interlocked.Increment(ref _requests);
                    _backoff.Succeeded();
                    lock (_gate) { Remove(key); _total--; _notOffered.Add(key.Key); }
                    WriteMissing();
                    break;
                case CardImageOutcome.Rejected:
                    // A file that arrived broken is asked again at the next start, not again and again now.
                    Interlocked.Increment(ref _requests);
                    lock (_gate) _skipped.Add(key.Key);
                    break;
                default:
                    Interlocked.Increment(ref _requests);
                    if (CardPicturePlan.IsDiskFull(result.Detail))
                    {
                        _backoff.Stop();
                        Set(BackgroundPicturesPhase.DiskFull);
                    }
                    else if (_backoff.Failed()) Set(BackgroundPicturesPhase.NoConnection);
                    break;
            }
        }
        Changed?.Invoke(Status);
    }

    private void Remove(CardImageKey key)
    {
        _pending.RemoveAll(k => string.Equals(k.Key, key.Key, StringComparison.OrdinalIgnoreCase));
        _looked.RemoveAll(name => string.Equals(name, key.Key, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>After another writer was in the folder: read what it stored and recount.</summary>
    private void Resync()
    {
        try { _store.Load(); } catch (IOException) { return; }
        lock (_gate)
        {
            _pending.RemoveAll(Stored);
            _have = 0; _bytes = 0;
            foreach (var key in _plan)
                if (!_notOffered.Contains(key.Key) && _store.Find(key) is { } image && File.Exists(image.Path)) { _have++; _bytes += image.Size; }
        }
        Changed?.Invoke(Status);
    }

    private void Set(BackgroundPicturesPhase phase, bool quiet = false)
    {
        bool changed;
        lock (_gate)
        {
            if (_phase == BackgroundPicturesPhase.DiskFull && phase == BackgroundPicturesPhase.Working && _backoff.Waiting) return;
            if (_phase == BackgroundPicturesPhase.NoConnection && phase == BackgroundPicturesPhase.Working && _backoff.Waiting) return;
            changed = _phase != phase;
            _phase = phase;
        }
        if (changed && !quiet) Changed?.Invoke(Status);
    }

    private string MissingPath => Path.Combine(_store.Root, MissingFileName);

    private IEnumerable<string> ReadMissing()
    {
        try { return File.Exists(MissingPath) ? File.ReadAllLines(MissingPath).Where(l => l.Length > 0).ToArray() : []; }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    private void WriteMissing()
    {
        try
        {
            Directory.CreateDirectory(_store.Root);
            string[] lines;
            lock (_gate) lines = _notOffered.Order(StringComparer.Ordinal).ToArray();
            var temp = MissingPath + "." + Guid.NewGuid().ToString("N") + ".partial";
            File.WriteAllLines(temp, lines);
            File.Move(temp, MissingPath, overwrite: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void SaveManifest()
    {
        try { if (_store.Count > 0) _store.SaveManifest(); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (InvalidOperationException) { }
    }

    /// <summary>Stops after the request in flight; no half file stays (the store writes through a temporary file).</summary>
    public void Dispose()
    {
        _stop.Cancel();
        try { _worker?.Wait(TimeSpan.FromSeconds(3)); } catch (AggregateException) { }
        _stop.Dispose();
    }
}
