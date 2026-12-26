// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// One player's mana pool, as six counters the player can click.
/// </summary>
/// <remarks>
/// <para>
/// <b>Six fields with a number on each, because that is what the choice needs.</b> CR 202.3b
/// gives the player the choice of how to pay generic mana, and a choice is only offered if the
/// numbers behind it are visible. A line of text saying "Mana 5" cannot be chosen from; five
/// separate fields can. A bridged client draws exactly this - one button per colour, the count on the
/// button - and the reason it works is the same reason it is not decoration.
/// </para>
/// <para>
/// <b>Private, so it is only built for the viewer.</b> The server sends a player's own pool and
/// nobody else's, so this panel has nothing to show for an opponent and says so rather than
/// drawing zeroes: "they have no mana" and "you may not see their mana" are different facts and
/// a zero panel would read as the first one.
/// </para>
/// <para>
/// <b>A click is a REQUEST, not a payment.</b> Which lands get tapped is a different question
/// and the rules do not ask it at payment time, so this raises a request with a colour and lets
/// whoever owns the decision decide what it means. A panel that paid directly would be a second
/// implementation of the payment rule in the client, and a client that re-implements rules
/// disagrees with the server.
/// </para>
/// </remarks>
public partial class ManaPoolPanel : GridContainer
{
    /// <summary>Enable request buttons only where the owner has connected a payment consumer.</summary>
    public bool RequestsEnabled { get; init; } = true;
    /// <summary>The colours a pool can hold, in the order the rules name them.</summary>
    private static readonly (string Key, string Letter, string Name)[] Farben =
    [
        ("mana:White", "W", "Weiß"),
        ("mana:Blue", "U", "Blau"),
        ("mana:Black", "B", "Schwarz"),
        ("mana:Red", "R", "Rot"),
        ("mana:Green", "G", "Grün"),
        ("mana:Colorless", "C", "Farblos"),
    ];

    private readonly Dictionary<string, Button> _knöpfe = [];
    private Label _hinweis = null!;
    private string _noticeKey = "match.mana_pool.unavailable";

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _hinweis is not null)
            Callable.From(RefreshNoticeLanguage).CallDeferred();
    }

    private void RefreshNoticeLanguage()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _hinweis is null) return;
        _hinweis.Text = UiLocalization.Text(_noticeKey);
        _hinweis.TooltipText = _hinweis.Text;
    }

    /// <summary>
    /// Raised when a player clicks a colour.
    /// </summary>
    /// <remarks>
    /// The colour's resource key, not the letter: the letter is a label, and a key is what the
    /// action and the replay carry. Handing out "G" would make every consumer map it back.
    /// </remarks>
    public event Action<string>? PoolColourClicked;

    public override void _Ready()
    {
        Name = "ManaPool";
        Columns = 3;
        AddThemeConstantOverride("h_separation", 4);
        AddThemeConstantOverride("v_separation", 4);

        foreach (var (key, letter, name) in Farben)
        {
            var knopf = Build(key, letter, name);
            AddChild(knopf);
            _knöpfe[key] = knopf;
        }

        _hinweis = MatchStyle.Label("—", 12, MatchStyle.Muted);
        _hinweis.Name = "PoolNotice";
        _hinweis.MouseFilter = MouseFilterEnum.Pass;
        _hinweis.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _hinweis.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(_hinweis);
        RefreshNoticeLanguage();
    }

    private Button Build(string key, string letter, string name)
    {
        var knopf = new Button
        {
            Name = "Mana" + letter,
            Text = letter,
            CustomMinimumSize = new Vector2(48, 32),
            TooltipText = name + " mana",
            FocusMode = RequestsEnabled ? FocusModeEnum.All : FocusModeEnum.None,
        };

        var tint = PoolTint(key);
        knopf.AddThemeFontSizeOverride("font_size", 12);
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_disabled_color" })
            knopf.AddThemeColorOverride(state, tint);
        MatchStyle.AddBox(knopf, "normal", MatchStyle.Ink, tint.Darkened(.4f), 4);
        MatchStyle.AddBox(knopf, "disabled", MatchStyle.Ink, tint.Darkened(.55f), 4);
        knopf.Pressed += () =>
        {
            if (RequestsEnabled && knopf.IsVisibleInTree() && !knopf.Disabled) PoolColourClicked?.Invoke(key);
        };

        return knopf;
    }

    private static Color PoolTint(string key) => new(key switch
    {
        "mana:White" => "f4dfa4", "mana:Blue" => "64d9ee", "mana:Black" => "ad95c2",
        "mana:Red" => "f08974", "mana:Green" => "97c68d", _ => "a1c1cc"
    });

    public bool FocusRequest(string preferredKey)
    {
        if (!RequestsEnabled || !IsInsideTree() || IsQueuedForDeletion() || !IsVisibleInTree()) return false;
        static bool Available(Button button) => button.IsVisibleInTree() && !button.Disabled;
        var target = _knöpfe.TryGetValue(preferredKey, out var preferred) && Available(preferred)
            ? preferred : _knöpfe.Values.FirstOrDefault(Available);
        if (target is null) return false;
        target.GrabFocus();
        return target.HasFocus();
    }

    public void SetAllocationRequests(IReadOnlySet<string> allowed, IReadOnlyDictionary<string, int> selected)
    {
        if (!RequestsEnabled) return;
        foreach (var (key, button) in _knöpfe)
        {
            button.Disabled |= !allowed.Contains(key);
            if (!selected.TryGetValue(key, out var count) || count <= 0 || !button.Visible) continue;
            button.Text += " [" + (count > 999 ? "999+" : count.ToString(System.Globalization.CultureInfo.InvariantCulture)) + "]";
            button.TooltipText += "\n" + UiLocalization.Text("match.mana_allocation.selected", count);
        }
    }

    /// <summary>
    /// Shows a player's pool, or says that it is not visible.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Empty is a different answer from zero.</b> A colour the player holds none of shows a
    /// zero and stays clickable-but-dead; a pool that was not sent shows nothing clickable at
    /// all. Merging the two would tell an opponent's number is zero, which is a lie the rules
    /// do not permit anyone to speak.
    /// </para>
    /// <para>
    /// <b>The counts come from the view, not from here.</b> There is no local bookkeeping of
    /// what was tapped, because a client that keeps its own copy of the pool disagrees with the
    /// server the moment a mana ability resolves off-screen - a card this client never saw
    /// resolve.
    /// </para>
    /// </remarks>
    // An edition's own pool symbols (its game's Look folder).
    partial void DressEditionPool(bool shown);

    /// <summary>The label that says why no pool is shown; an edition's plate may place it itself.</summary>
    internal Label Notice => _hinweis;
    internal IReadOnlyDictionary<string, Button> Pips => _knöpfe;

    public void SetPool(PlayerViewEntry player, bool isViewer)
    {
        // Use the same authorization and row validation as the aggregate HUD caption.
        var pools = PlayerHudPresentation.ManaPools(player, isViewer);

        var sichtbar = pools is { Count: > 0 };
        Columns = sichtbar ? 3 : 1;

        foreach (var (key, knopf) in _knöpfe)
        {
            var identity = Farben.Single(color => color.Key == key);
            var amount = pools is null ? 0 : pools.FirstOrDefault(pool => pool.Key == key).Amount;
            knopf.Visible = sichtbar;
            knopf.Text = sichtbar ? identity.Letter + " " + (amount > 999 ? "999+" : amount.ToString()) : string.Empty;
            knopf.Disabled = !RequestsEnabled || !sichtbar || amount <= 0;
            knopf.TooltipText = !sichtbar ? string.Empty : identity.Name + " · " + amount + " Mana im Pool"
                + (RequestsEnabled && amount > 0 ? " · Farbe anfragen" : " · Anzeige");
        }

        // The text is cleared, not just hidden. A button that keeps "0" behind a hidden flag is
        // one layout change away from showing a player that their opponent has no mana, and the
        // difference between the two facts is the whole reason the pool is private.
        foreach (var knopf in _knöpfe.Values)
            if (!sichtbar)
                knopf.Text = string.Empty;

        _hinweis.Visible = !sichtbar;
        DressEditionPool(sichtbar);
        _noticeKey = !isViewer ? "match.mana_pool.hidden"
            : pools is null ? "match.mana_pool.unavailable" : "match.mana_pool.empty";
        RefreshNoticeLanguage();
    }
}
