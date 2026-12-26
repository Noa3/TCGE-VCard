// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// Fetches the pictures of cards as they are first seen: one at a time, through one provider, into one store.
/// </summary>
/// <remarks>
/// <para>
/// <b>Serial, deduplicated, bounded.</b> A key is asked once per session; a hand of five identical faces is one request.
/// The provider keeps its own pause between requests (a source's rate limit is its business), and the queue holds at
/// most <c>maximumPending</c> keys, so a gallery scrolled past cannot queue thousands of requests.
/// </para>
/// <para>
/// <b>What a miss does.</b> A card the source does not have, or whose file was refused, is remembered as missing in the
/// store and never asked again. A failure (no connection, a slow server, a pause the source asked for) stops the feed for
/// <c>offlinePause</c>: the key is forgotten so a later sight may ask again, and nothing is retried in a loop.
/// </para>
/// </remarks>
public sealed class CardImageFeed : IDisposable
{
    private readonly CardImageStore _store;
    private readonly CardImageDownloader _downloader;
    private readonly TimeSpan _offlinePause;
    private readonly int _maximumPending;
    private readonly Func<DateTime> _now;
    private readonly object _gate = new();
    private readonly Queue<CardImageKey> _pending = new();
    private readonly HashSet<string> _asked = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _worker;
    private DateTime _pausedUntil = DateTime.MinValue;
    private int _busy;

    public CardImageFeed(CardImageStore store, ICardImageProvider provider, TimeSpan? offlinePause = null, int maximumPending = 120,
        Func<DateTime>? now = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(provider);
        _store = store;
        _downloader = new CardImageDownloader(store, provider);
        _offlinePause = offlinePause ?? TimeSpan.FromMinutes(1);
        _maximumPending = maximumPending;
        _now = now ?? (() => DateTime.UtcNow);
        _worker = Task.Run(WorkAsync);
    }

    /// <summary>Raised on the feed's own thread after every answered key.</summary>
    public event Action<CardImageResult>? Result;

    /// <summary>Requests made so far (keys the store already had or knew missing are not requests).</summary>
    public int Requests { get; private set; }

    /// <summary>Whether a failure has stopped the feed for now.</summary>
    public bool Paused { get { lock (_gate) return _now() < _pausedUntil; } }

    /// <summary>Asks for a card's picture; false when it is stored, known missing, already asked, the queue is full or the feed paused.</summary>
    public bool Enqueue(CardImageKey key)
    {
        if (_stop.IsCancellationRequested || _downloader.Missing([key]).Count == 0) return false;
        lock (_gate)
        {
            if (_now() < _pausedUntil || _pending.Count >= _maximumPending || !_asked.Add(key.Key)) return false;
            _pending.Enqueue(key);
        }
        _signal.Release();
        return true;
    }

    /// <summary>Completes when nothing is queued or being asked (for checks and tests).</summary>
    public async Task IdleAsync(TimeSpan limit)
    {
        var until = DateTime.UtcNow + limit;
        while (DateTime.UtcNow < until)
        {
            lock (_gate) if (_pending.Count == 0 && Volatile.Read(ref _busy) == 0) return;
            await Task.Delay(20).ConfigureAwait(false);
        }
    }

    private async Task WorkAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try { await _signal.WaitAsync(_stop.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
            CardImageKey key;
            lock (_gate)
            {
                if (_pending.Count == 0) continue;
                key = _pending.Dequeue();
                if (_now() < _pausedUntil) { _asked.Remove(key.Key); continue; }
                Interlocked.Exchange(ref _busy, 1);
            }
            try
            {
                var results = await _downloader.RunAsync([key], budget: 1, TimeSpan.Zero, cancellation: _stop.Token).ConfigureAwait(false);
                foreach (var result in results)
                {
                    if (result.Outcome is CardImageOutcome.Saved or CardImageOutcome.NotOffered or CardImageOutcome.Rejected) Requests++;
                    if (result.Outcome == CardImageOutcome.Saved || result.Outcome is CardImageOutcome.NotOffered or CardImageOutcome.Rejected)
                    {
                        if (result.Outcome != CardImageOutcome.Saved) _store.MarkMissing(key);
                        TrySaveManifest();
                    }
                    else if (result.Outcome == CardImageOutcome.Failed)
                    {
                        Requests++;
                        Pause(key);
                    }
                    Result?.Invoke(result);
                }
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { return; }
            catch (Exception) { Pause(key); }
            finally { Interlocked.Exchange(ref _busy, 0); }
        }
    }

    private void Pause(CardImageKey key)
    {
        lock (_gate)
        {
            _pausedUntil = _now() + _offlinePause;
            _asked.Remove(key.Key);
            // What was queued behind a failure is not asked against a server that just failed; a later sight asks again.
            while (_pending.Count > 0) _asked.Remove(_pending.Dequeue().Key);
        }
    }

    private void TrySaveManifest()
    {
        try { _store.SaveManifest(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _worker.Wait(TimeSpan.FromSeconds(2)); } catch (AggregateException) { }
        _signal.Dispose(); _stop.Dispose();
    }
}
