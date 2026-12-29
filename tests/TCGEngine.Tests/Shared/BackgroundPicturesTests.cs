// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Tests;

/// <summary>The background loading of card pictures: plan, one request at a time, back-off, restart, two writers in one folder.</summary>
public sealed class BackgroundPicturesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bgpic-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private static CardImageKey Key(int n) => new($"Card {n}", "AW", n.ToString("000"));

    private static byte[] Png() => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[600]];

    private sealed class Provider(Func<CardImageKey, CardImageFetch?> answer) : ICardImageProvider
    {
        public List<string> Asked { get; } = [];
        public string Name => "fake";
        public Task<CardImageFetch?> FetchAsync(CardImageKey key, CancellationToken cancellation = default)
        {
            lock (Asked) Asked.Add(key.Key);
            return Task.FromResult(answer(key));
        }
    }

    private static CardImageFetch Fetch() => new(Png(), "https://example.test/x.png", "x");

    private static BackgroundPictureOptions Fast(Action<BackgroundPictureOptions>? _ = null) => new()
    {
        Pause = TimeSpan.FromMilliseconds(1), MatchPause = TimeSpan.FromMilliseconds(1), Poll = TimeSpan.FromMilliseconds(5),
    };

    private CardImageStore Store() { var s = new CardImageStore(_root, "demo"); s.Load(); return s; }

    private static async Task Until(Func<bool> done, int seconds = 10)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        while (!done() && DateTime.UtcNow < end) await Task.Delay(10);
        Assert.True(done(), "timed out");
    }

    [Fact]
    public void Plan_keeps_tier_order_and_each_key_once()
    {
        var plan = CardPicturePlan.Order([[Key(3), Key(1)], [Key(1), Key(2)], [Key(3)]]);
        Assert.Equal([Key(3), Key(1), Key(2)], plan);
    }

    [Fact]
    public async Task Loads_everything_one_request_at_a_time_and_a_second_start_asks_nobody()
    {
        var keys = Enumerable.Range(1, 6).Select(Key).ToArray();
        var provider = new Provider(_ => Fetch());
        using (var runner = new BackgroundPictureRunner(Store(), provider, keys, Fast()))
        {
            runner.Start();
            await Until(() => runner.Status.Phase == BackgroundPicturesPhase.AllThere && runner.Status.Have == 6);
            Assert.Equal(6, runner.Requests);
            Assert.Equal(keys.Select(k => k.Key), provider.Asked);
        }
        var second = new Provider(_ => throw new InvalidOperationException("must not be asked"));
        using var again = new BackgroundPictureRunner(Store(), second, keys, Fast());
        again.Start();
        await Until(() => again.Status.Phase == BackgroundPicturesPhase.AllThere);
        await Task.Delay(100);
        Assert.Empty(second.Asked);
        Assert.Equal(6, again.Status.Have);
    }

    [Fact]
    public async Task An_interrupted_run_continues_with_what_is_missing()
    {
        var keys = Enumerable.Range(1, 8).Select(Key).ToArray();
        var first = new Provider(_ => Fetch());
        var runner = new BackgroundPictureRunner(Store(), first, keys, Fast());
        runner.Start();
        await Until(() => runner.Status.Have >= 3);
        runner.Dispose();
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(_root, "demo"), "*.partial"));
        var stored = Store().Count;
        Assert.InRange(stored, 3, 8);
        var second = new Provider(_ => Fetch());
        using var next = new BackgroundPictureRunner(Store(), second, keys, Fast());
        next.Start();
        await Until(() => next.Status.Have == 8);
        Assert.Equal(8 - stored, second.Asked.Count);
    }

    [Fact]
    public async Task A_404_is_remembered_across_starts()
    {
        var keys = Enumerable.Range(1, 4).Select(Key).ToArray();
        var provider = new Provider(k => k == Key(2) ? null : Fetch());
        using (var runner = new BackgroundPictureRunner(Store(), provider, keys, Fast()))
        {
            runner.Start();
            await Until(() => runner.Status.Have == 3);
            Assert.Equal(3, runner.Status.Total);
            Assert.Equal(BackgroundPicturesPhase.AllThere, runner.Status.Phase);
        }
        var again = new Provider(_ => throw new InvalidOperationException("no contact expected"));
        using var next = new BackgroundPictureRunner(Store(), again, keys, Fast());
        next.Start();
        await Until(() => next.Status.Phase == BackgroundPicturesPhase.AllThere);
        Assert.Empty(again.Asked);
        Assert.Equal(3, next.Status.Total);
    }

    [Fact]
    public async Task Failures_in_a_row_stop_it_until_the_retry_time()
    {
        var now = DateTime.UtcNow;
        var offline = true;
        var provider = new Provider(_ => offline ? throw new HttpRequestException("down") : Fetch());
        var options = new BackgroundPictureOptions
        {
            Pause = TimeSpan.FromMilliseconds(1), Poll = TimeSpan.FromMilliseconds(5), FailuresInARow = 3,
            RetryAfter = TimeSpan.FromMinutes(5), Now = () => now,
        };
        using var runner = new BackgroundPictureRunner(Store(), provider, Enumerable.Range(1, 5).Select(Key).ToArray(), options);
        runner.Start();
        await Until(() => runner.Status.Phase == BackgroundPicturesPhase.NoConnection);
        await Task.Delay(150);
        Assert.Equal(3, provider.Asked.Count);
        offline = false;
        now += TimeSpan.FromMinutes(6);
        await Until(() => runner.Status.Have == 5);
    }

    [Fact]
    public void The_first_wait_is_short_and_every_further_one_twice_as_long_up_to_the_limit()
    {
        var now = DateTime.UtcNow;
        var backoff = new PictureBackoff(2, TimeSpan.FromSeconds(60), () => now, TimeSpan.FromSeconds(15));
        foreach (var seconds in new[] { 15, 30, 60, 60 })
        {
            Assert.False(backoff.Failed()); Assert.True(backoff.Failed());
            now += TimeSpan.FromSeconds(seconds - 1); Assert.True(backoff.Waiting);
            now += TimeSpan.FromSeconds(1); Assert.False(backoff.Waiting);
        }
        backoff.Succeeded(); backoff.Failed(); backoff.Failed();
        now += TimeSpan.FromSeconds(15); Assert.False(backoff.Waiting);
    }

    [Fact]
    public async Task Asked_to_it_goes_on_at_once_instead_of_waiting_for_the_retry_time()
    {
        var now = DateTime.UtcNow;
        var offline = true;
        var provider = new Provider(_ => offline ? throw new HttpRequestException("down") : Fetch());
        var options = new BackgroundPictureOptions { Pause = TimeSpan.FromMilliseconds(1), Poll = TimeSpan.FromMilliseconds(5), Now = () => now };
        using var runner = new BackgroundPictureRunner(Store(), provider, Enumerable.Range(1, 5).Select(Key).ToArray(), options);
        runner.Start();
        await Until(() => runner.Status.Phase == BackgroundPicturesPhase.NoConnection);
        offline = false;
        await Task.Delay(100);
        Assert.Equal(0, runner.Status.Have); // the clock stands still: only the request below ends the wait
        runner.RetryNow();
        await Until(() => runner.Status.Have == 5);
    }

    [Theory]
    [InlineData(BackgroundPicturesPhase.Working, "pictures.bar")]
    [InlineData(BackgroundPicturesPhase.WaitingForWifi, "pictures.bar.wifi")]
    [InlineData(BackgroundPicturesPhase.NoConnection, "pictures.bar.offline")]
    [InlineData(BackgroundPicturesPhase.DiskFull, "pictures.bar.disk")]
    [InlineData(BackgroundPicturesPhase.Off, "pictures.bar.off")]
    public void The_menus_line_says_why_nothing_moves(BackgroundPicturesPhase phase, string key) =>
        Assert.Equal(key, new BackgroundPicturesStatus(phase, 182, 990, 0).BarKey);

    [Fact]
    public async Task Metered_network_waits_unless_mobile_data_is_allowed()
    {
        var allow = false;
        var provider = new Provider(_ => Fetch());
        var options = new BackgroundPictureOptions
        {
            Pause = TimeSpan.FromMilliseconds(1), Poll = TimeSpan.FromMilliseconds(5), Metered = () => true, AllowMetered = () => allow,
        };
        using var runner = new BackgroundPictureRunner(Store(), provider, [Key(1), Key(2)], options);
        runner.Start();
        await Until(() => runner.Status.Phase == BackgroundPicturesPhase.WaitingForWifi);
        await Task.Delay(100);
        Assert.Empty(provider.Asked);
        allow = true;
        await Until(() => runner.Status.Have == 2);
    }

    [Fact]
    public async Task Switched_off_asks_nothing_and_a_picture_looked_at_goes_first()
    {
        var on = false;
        var provider = new Provider(_ => Fetch());
        var options = new BackgroundPictureOptions
        {
            Pause = TimeSpan.FromMilliseconds(1), Poll = TimeSpan.FromMilliseconds(5), Enabled = () => on,
        };
        using var runner = new BackgroundPictureRunner(Store(), provider, Enumerable.Range(1, 5).Select(Key).ToArray(), options);
        runner.Start();
        await Task.Delay(100);
        Assert.Empty(provider.Asked);
        Assert.True(runner.Promote(Key(5)));
        on = true;
        await Until(() => runner.Status.Have == 5);
        Assert.Equal(Key(5).Key, provider.Asked[0]);
        Assert.False(runner.Promote(Key(5)));
    }

    /// <summary>A match's own pause is long, so that only what the match asked for is loaded within the test.</summary>
    private static BackgroundPictureOptions InMatch() => new()
    {
        Pause = TimeSpan.FromMilliseconds(1), MatchPause = TimeSpan.FromMinutes(10), ShownPause = TimeSpan.FromMilliseconds(1),
        SoonPause = TimeSpan.FromMilliseconds(1), Poll = TimeSpan.FromMilliseconds(5), MatchRunning = () => true,
    };

    [Fact]
    public async Task What_the_match_shows_comes_first_then_the_own_deck_and_the_rest_keeps_its_long_pause()
    {
        var provider = new Provider(_ => Fetch());
        using var runner = new BackgroundPictureRunner(Store(), provider, Enumerable.Range(1, 8).Select(Key).ToArray(), InMatch());
        runner.Want([Key(7), Key(5)], [Key(5), Key(6)]);
        runner.Start();
        await Until(() => runner.Status.Have == 3);
        await Task.Delay(150);
        Assert.Equal([Key(7).Key, Key(5).Key, Key(6).Key], provider.Asked);
    }

    [Fact]
    public async Task A_card_that_comes_into_sight_ends_the_long_pause_of_the_others()
    {
        var provider = new Provider(_ => Fetch());
        using var runner = new BackgroundPictureRunner(Store(), provider, Enumerable.Range(1, 5).Select(Key).ToArray(), InMatch());
        runner.Start();
        await Until(() => runner.Status.Have == 1);
        await Task.Delay(100);
        Assert.Equal([Key(1).Key], provider.Asked);
        runner.Want([Key(4)], []);
        await Until(() => runner.Status.Have == 2);
        runner.Promote(Key(3));
        await Until(() => runner.Status.Have == 3);
        await Task.Delay(100);
        Assert.Equal([Key(1).Key, Key(4).Key, Key(3).Key], provider.Asked);
    }

    [Fact]
    public async Task A_picture_the_plan_did_not_name_is_loaded_when_the_match_shows_it_and_counted_once()
    {
        var provider = new Provider(_ => Fetch());
        using var runner = new BackgroundPictureRunner(Store(), provider, [Key(1)], Fast());
        runner.Want([Key(9)], [Key(9)]); runner.Want([Key(9)], []);
        runner.Start();
        await Until(() => runner.Status.Phase == BackgroundPicturesPhase.AllThere);
        Assert.Equal([Key(9).Key, Key(1).Key], provider.Asked);
        Assert.Equal((2, 2), (runner.Status.Have, runner.Status.Total));
    }

    [Fact]
    public async Task Another_writer_in_the_folder_holds_it_and_its_pictures_are_not_asked_again()
    {
        var held = true;
        var provider = new Provider(_ => Fetch());
        var options = new BackgroundPictureOptions
        {
            Pause = TimeSpan.FromMilliseconds(1), Poll = TimeSpan.FromMilliseconds(5), Held = () => held,
        };
        var keys = Enumerable.Range(1, 4).Select(Key).ToArray();
        using var runner = new BackgroundPictureRunner(Store(), provider, keys, options);
        runner.Start();
        var dialogStore = Store();
        dialogStore.Save(Key(1), Png()); dialogStore.Save(Key(2), Png()); dialogStore.SaveManifest();
        await Task.Delay(100);
        Assert.Empty(provider.Asked);
        held = false;
        await Until(() => runner.Status.Have == 4);
        Assert.Equal([Key(3).Key, Key(4).Key], provider.Asked);
        Assert.Equal(4, Store().Count);
    }

    [Fact]
    public void Two_stores_over_one_folder_keep_each_others_manifest_rows()
    {
        var a = Store(); var b = Store();
        a.Save(Key(1), Png()); a.SaveManifest();
        b.Save(Key(2), Png()); b.SaveManifest();
        a.Save(Key(3), Png()); a.SaveManifest();
        var read = Store();
        Assert.Equal(3, read.Count);
        Assert.NotNull(read.Find(Key(1))); Assert.NotNull(read.Find(Key(2))); Assert.NotNull(read.Find(Key(3)));
    }

    [Theory]
    [InlineData("Image could not be stored: No space left on device", true)]
    [InlineData("Image could not be stored: There is not enough space on the disk.", true)]
    [InlineData("fake could not be reached: down", false)]
    public void Disk_full_is_told_from_other_failures(string detail, bool full) => Assert.Equal(full, CardPicturePlan.IsDiskFull(detail));

    [Fact]
    public void The_state_line_names_each_state()
    {
        Assert.Equal("pictures.state.progress", new BackgroundPicturesStatus(BackgroundPicturesPhase.Working, 214, 549, 130 << 20).Line().Key);
        Assert.Equal([214, 549, 130], new BackgroundPicturesStatus(BackgroundPicturesPhase.Working, 214, 549, 130 << 20).Line().Arguments);
        Assert.Equal("pictures.state.all", new BackgroundPicturesStatus(BackgroundPicturesPhase.AllThere, 549, 549, 1).Line().Key);
        Assert.Equal("pictures.state.wifi", new BackgroundPicturesStatus(BackgroundPicturesPhase.WaitingForWifi, 1, 2, 1).Line().Key);
        Assert.Equal("pictures.state.offline", new BackgroundPicturesStatus(BackgroundPicturesPhase.NoConnection, 1, 2, 1).Line().Key);
        Assert.Equal("pictures.state.disk", new BackgroundPicturesStatus(BackgroundPicturesPhase.DiskFull, 1, 2, 1).Line().Key);
        Assert.Equal("pictures.state.off", BackgroundPicturesStatus.Off.Line().Key);
    }
}
