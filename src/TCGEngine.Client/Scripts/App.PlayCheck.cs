// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client;

/// <summary>
/// <c>--play-check=&lt;folder&gt;</c>: the game shows from inside that it starts and plays, where a script cannot be given
/// (an exported release build ignores <c>--script</c>). It presses the app's own buttons by name, lets the demo
/// autopilot (<see cref="DemoPlay"/>) play the seat against the bot, writes pictures to the folder (none when headless),
/// prints <c>PLAY_CHECK:</c> lines and quits with 0 when the match reached a result and no screen on the way showed a text's
/// key instead of the text (an exported edition carries only the texts its code names).
/// </summary>
/// <remarks>
/// Harmless: without the option nothing of this runs. <c>--play-check-game=&lt;game id&gt;</c> chooses what is played
/// (default: the edition's game), <c>--play-check-pace=N</c> takes a picture every N actions. The game parts are <c>App.PlayCheck.&lt;Game&gt;.cs</c> under Games/.
/// </remarks>
public partial class App
{
    private static bool _playCheckStarted;
    private string? _playCheckOut;
    private int _playCheckShot;
    private int _playCheckWatchShots;
    private DateTime _playCheckNextWatch;
    private readonly HashSet<string> _playCheckBareKeys = new(StringComparer.Ordinal);

    private static string? PlayCheckArg(string name)
    {
        var prefix = "--" + name + "=";
        foreach (var argument in OS.GetCmdlineUserArgs())
            if (argument.StartsWith(prefix, StringComparison.Ordinal)) return argument[prefix.Length..];
        return null;
    }

    /// <summary>Starts the check once, the first time the menu stands.</summary>
    private void StartPlayCheckIfAsked()
    {
        if (_playCheckStarted || PlayCheckArg("play-check") is not { Length: > 0 } folder) return;
        _playCheckStarted = true;
        _playCheckOut = System.IO.Path.GetFullPath(folder);
        System.IO.Directory.CreateDirectory(_playCheckOut);
        _ = RunPlayCheck();
    }

    private async Task RunPlayCheck()
    {
        var ok = false;
        try
        {
            await PlayCheckWait(2500);
            await PlayCheckShot("menu");
            var game = PlayCheckArg("play-check-game") ?? ClientEdition.DefaultGameId;
            GD.Print("PLAY_CHECK: game ", game);
            ok = await PlayCheckGame(game) && _playCheckBareKeys.Count == 0;
        }
        catch (Exception ex)
        {
            GD.PrintErr("PLAY_CHECK: failed with ", ex.GetType().Name, ": ", ex.Message);
        }
        GD.Print("PLAY_CHECK: DONE ", ok ? "ok" : "FAILED");
        await PlayCheckWait(500);
        GetTree().Quit(ok ? 0 : 1);
    }

    private Task<bool> PlayCheckGame(string game) => game switch
    {
        TCGEngine.Games.VCard.VCardOffer.GameId => PlayCheckVCard(),
        _ => PlayCheckOnline(),
    };

    /// <summary>The online page, for an edition whose matches are played on another server.</summary>
    private async Task<bool> PlayCheckOnline()
    {
        if (!PlayCheckPress("OpenOnline")) return false;
        await PlayCheckWait(1500);
        await PlayCheckShot("online");
        return PlayCheckFind<BaseButton>("ConnectServer") is { } connect && connect.IsVisibleInTree();
    }

    /// <summary>Waits for the match, lets the autopilot play the seat to the result and takes its pictures.</summary>
    private async Task<bool> PlayCheckMatch()
    {
        if (!await PlayCheckWaitFor(() => _matchScreen is not null && _model.Game is not null, 240))
        {
            GD.Print("PLAY_CHECK: match started false");
            await PlayCheckShot("no-match");
            return false;
        }
        GD.Print("PLAY_CHECK: match started true");
        await PlayCheckWait(3000);
        await PlayCheckShot("opening");
        var until = DateTime.UtcNow.AddMinutes(double.TryParse(PlayCheckArg("play-check-minutes"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var minutes) ? minutes : 20);
        var pictures = 0;
        // --play-check-pace=N: a picture after every N actions, up to twelve, to look at a match closely.
        var pace = int.TryParse(PlayCheckArg("play-check-pace"), out var asked) && asked > 0 ? asked : 0;
        while (_matchOver is null && DateTime.UtcNow < until)
        {
            await DemoPlay(pace > 0 ? pace : 80);
            if (pictures < (pace > 0 ? 12 : 3) && _matchOver is null) await PlayCheckShot("play-" + ++pictures);
            // --play-check-wish=watch: a picture every six seconds with the notice line, to see what a leaving or returning player causes.
            if ((PlayCheckArg("play-check-wish") ?? "").Contains("watch", StringComparison.Ordinal) && _matchOver is null && DateTime.UtcNow >= _playCheckNextWatch && _playCheckWatchShots < 16)
            {
                _playCheckNextWatch = DateTime.UtcNow.AddSeconds(6);
                GD.Print("PLAY_CHECK: watch ", ++_playCheckWatchShots, " connected=", IsConnected, " returning=", _returnPanel?.State ?? "no", " status=", _status.Text);
                await PlayCheckShot("watch-" + _playCheckWatchShots);
            }
        }
        var over = _matchOver is not null;
        GD.Print("PLAY_CHECK: result ", over ? Ergebnis ?? "(shown)" : "none after 20 minutes");
        await PlayCheckWait(4000);
        await PlayCheckShot("result");
        return over;
    }

    private static Task PlayCheckWait(int milliseconds) => Task.Delay(milliseconds);

    private async Task<bool> PlayCheckWaitFor(Func<bool> condition, double seconds)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            if (condition()) return true;
            await Task.Delay(200);
        }
        return condition();
    }

    private T? PlayCheckFind<T>(string name) where T : Node => GetTree().Root.FindChild(name, true, false) as T;

    /// <summary>Presses a visible, enabled button of the app by its node name, as a click does.</summary>
    private bool PlayCheckPress(string name)
    {
        if (PlayCheckFind<BaseButton>(name) is not { Disabled: false } button || !button.IsVisibleInTree())
        {
            GD.Print("PLAY_CHECK: no button ", name);
            return false;
        }
        button.EmitSignal(BaseButton.SignalName.Pressed);
        return true;
    }

    private async Task PlayCheckShot(string name)
    {
        // Pages and dialogs fade in and out for a quarter of a second; a picture taken meanwhile shows two of them at once.
        await PlayCheckWait(450);
        for (var i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        PlayCheckTexts(GetTree().Root, name);
        if (DisplayServer.GetName() == "headless" || _playCheckOut is null)
        {
            GD.Print("PLAY_CHECK: step ", name);
            return;
        }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var path = System.IO.Path.Combine(_playCheckOut, $"{++_playCheckShot:00}-{name}.png");
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print("PLAY_CHECK: shot ", path);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^[a-z][a-z0-9_]*(\.[a-z0-9_]+)+$")]
    private static partial System.Text.RegularExpressions.Regex BareKey();

    /// <summary>Finds texts on the screen that are still catalogue keys: the player would read "lesson.title".</summary>
    private void PlayCheckTexts(Node node, string step)
    {
        if (node is CanvasItem { Visible: false } or Window { Visible: false }) return;
        var text = node switch { Label label => label.Text, Button button => button.Text, RichTextLabel rich => rich.Text, _ => "" };
        if (text.Length > 0 && node.Atr(text) is var shown && BareKey().IsMatch(shown) && _playCheckBareKeys.Add(shown))
            GD.Print("PLAY_CHECK: bare key ", shown, " at ", step, " in ", node.GetPath());
        foreach (var child in node.GetChildren()) PlayCheckTexts(child, step);
    }

    /// <summary>
    /// The number of card pictures a check may fetch from a remote source (<c>--play-check-pictures=N</c>); null outside a check.
    /// </summary>
    internal static int? PlayCheckPictureBudget =>
        _playCheckStarted && int.TryParse(PlayCheckArg("play-check-pictures"), out var n) ? Math.Max(0, n) : null;
}

/// <summary>A remote picture source that stops after a fixed number of fetches (a check's budget).</summary>
internal sealed class LimitedCardImageProvider(ICardImageProvider inner, int budget) : ICardImageProvider
{
    private int _left = budget;

    public string Name => inner.Name;

    public Task<CardImageFetch?> FetchAsync(CardImageKey key, CancellationToken cancellation = default) =>
        Interlocked.Decrement(ref _left) >= 0 ? inner.FetchAsync(key, cancellation) : Task.FromResult<CardImageFetch?>(null);

    public static ICardImageProvider Wrap(ICardImageProvider remote) =>
        App.PlayCheckPictureBudget is { } budget ? new LimitedCardImageProvider(remote, budget) : remote;
}
