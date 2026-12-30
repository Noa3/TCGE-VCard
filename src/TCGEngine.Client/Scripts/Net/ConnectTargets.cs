// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Net;

// Pure C# on purpose: no Godot type appears in this file, so the choice a player makes on the
// connect screen is testable without an engine, exactly like ServerConnection and FriendHosting.

/// <summary>
/// One entry in the server choice on the connect screen: where to connect, what the client calls it,
/// what the player is told about it, and whether the display name has to satisfy a guest-name rule.
/// </summary>
/// <param name="Id">Stable identifier stored with the selection; never shown and never translated.</param>
/// <param name="DisplayKey">UI key of the caption in the picker.</param>
/// <param name="Address">The address this target puts in the field, or <see langword="null"/> for a
/// target that means "whatever the player typed".</param>
/// <param name="NoteKey">UI key of the one-line note under the address field, or
/// <see langword="null"/> for no note at all — which is what the default target uses, so a player who
/// never touches the picker sees exactly the form they saw before.</param>
/// <param name="BridgeEndpoint">The host a local bridge is asked to forward to, or
/// <see langword="null"/> when this target is reached directly.</param>
/// <param name="RequiresGuestName">True when the server behind this target accepts only the guest names
/// <see cref="ConnectTargets.IsUsableGuestName"/> allows.</param>
public sealed record ConnectTarget(
    string Id,
    string DisplayKey,
    string? Address,
    string? NoteKey,
    string? BridgeEndpoint,
    bool RequiresGuestName)
{
    /// <summary>True when this target is reached through a local bridge instead of directly.</summary>
    public bool IsBridged => BridgeEndpoint is not null;

    /// <summary>The address to connect to: this target's own, or the text field for a custom target.</summary>
    public string ResolveAddress(string? typedAddress) => Address ?? (typedAddress ?? string.Empty).Trim();
}

/// <summary>
/// The list of servers the connect screen offers, and the rules that belong to them.
/// </summary>
/// <remarks>
/// <b>The first entry is the whole point.</b> <see cref="TcgEngineId"/> is the application's own
/// server at the address the client has always defaulted to. It carries no note and no name rule, so
/// a player who leaves the picker alone gets the previous screen, the previous address and the
/// previous connect request. Every other server is something a player selects, never something the
/// client falls into. A game whose servers are reached through a bridge adds its entries in
/// <see cref="AddGameTargets"/>, between the own server and the custom entry.
/// </remarks>
public static partial class ConnectTargets
{
    /// <summary>The application's own server. The default, and unchanged in every way.</summary>
    public const string TcgEngineId = "tcgengine";

    /// <summary>The server of whoever built this program (<see cref="OfficialServer"/>); offered first when the build names one.</summary>
    public const string OfficialId = "official";

    /// <summary>Whatever is in the address field. The state the picker moves to when the player types.</summary>
    public const string CustomId = "custom";

    /// <summary>The address the connect field has always started with, and the one the quick-match host uses.</summary>
    public const string TcgEngineAddress = "ws://127.0.0.1:8787/ws";

    /// <summary>A guest name has at least this many characters …</summary>
    public const int GuestNameMinimum = 1;

    /// <summary>… and at most this many, each one an ASCII letter, digit or underscore.</summary>
    public const int GuestNameMaximum = 40;

    /// <summary>The choices, in the order the picker shows them. The first is the default.</summary>
    public static IReadOnlyList<ConnectTarget> All { get; } = Build(OfficialServer.Current is not null);

    /// <summary>
    /// Whether a saved address is only what the form was filled with before there was an official server, and nobody's choice.
    /// Somebody who ticked "connect automatically" there would otherwise dial their own device at every start.
    /// </summary>
    /// <param name="address">The saved address.</param>
    /// <param name="besideOfficial">Whether the build that saved it offered the official server: then it was a choice.</param>
    /// <param name="account">Whether an account was saved with it: that only happens after a sign-in that worked.</param>
    /// <param name="official">Whether this build has an official server.</param>
    public static bool IsFormerDefault(string address, bool besideOfficial, bool account, bool official) =>
        official && !besideOfficial && !account && string.Equals(address.Trim(), TcgEngineAddress, StringComparison.OrdinalIgnoreCase);

    /// <summary>The name of the person who starts a server of his own and has not saved one.</summary>
    public const string OwnServerGuest = "Host";

    /// <summary>
    /// Whether a saved login is what starting a server of one's own left behind: up to 2.1 that took the place of the saved
    /// login, and every later start dialled the server that was long gone.
    /// </summary>
    public static bool IsOwnServerLeftover(string address, string name, bool account) =>
        !account && name == OwnServerGuest && Uri.TryCreate(address.Trim(), UriKind.Absolute, out var saved) && saved.IsLoopback;

    /// <summary>The choices of a build with or without an official server.</summary>
    public static ConnectTarget[] Build(bool official)
    {
        // With an official server nobody has to know what an address on this device means; the custom entry still takes one.
        var targets = new List<ConnectTarget>
        {
            official ? new(OfficialId, "login.preset_official", OfficialServer.Alias, "login.preset_note_official", BridgeEndpoint: null, RequiresGuestName: false)
                : new(TcgEngineId, "login.preset_tcgengine", TcgEngineAddress, NoteKey: null, BridgeEndpoint: null, RequiresGuestName: false),
        };
        AddGameTargets(targets);
        targets.Add(new(CustomId, "login.preset_custom", null, NoteKey: null, BridgeEndpoint: null, RequiresGuestName: false));
        return targets.ToArray();
    }

    /// <summary>Adds a game's own server entries after the default one; none when no game has any.</summary>
    static partial void AddGameTargets(List<ConnectTarget> targets);

    /// <summary>Sets <paramref name="bridge"/> when an address is a game's local bridge.</summary>
    static partial void MatchLocalBridge(string address, ref bool bridge);

    /// <summary>The selection a fresh connect screen shows.</summary>
    public static ConnectTarget Default => All[0];

    /// <summary>The target the picker shows when the address came from the keyboard or a saved file.</summary>
    public static ConnectTarget Custom => All[^1];

    /// <summary>The target with this id, or <see langword="null"/>. Unknown ids are never guessed at.</summary>
    public static ConnectTarget? Find(string? id) =>
        All.FirstOrDefault(target => string.Equals(target.Id, id, StringComparison.Ordinal));

    /// <summary>
    /// The address to connect to for a selection. A custom or unknown selection means the typed text,
    /// so a picker that never got a valid id cannot invent a server.
    /// </summary>
    public static string AddressFor(string? id, string? typedAddress) => Resolve(id).ResolveAddress(typedAddress);

    /// <summary>Like <see cref="Find"/>, but falls back to <see cref="Custom"/> for anything unknown.</summary>
    public static ConnectTarget Resolve(string? id) => Find(id) ?? Custom;

    /// <summary>
    /// Which choice an address belongs to, used when a remembered connection is restored. An address
    /// that is not one of the offered ones is <see cref="Custom"/>, and that is correct: the saved
    /// value wins over a label, and the field still shows what will actually be dialed.
    /// </summary>
    public static ConnectTarget ForAddress(string? address)
    {
        var typed = (address ?? string.Empty).Trim();
        if (typed.Length == 0) return Default;
        // Entries that share one address resolve to the first of them.
        return All.FirstOrDefault(target => target.Address is { } own && string.Equals(own, typed, StringComparison.OrdinalIgnoreCase))
            ?? Custom;
    }

    /// <summary>
    /// True when an address is a local bridge on this computer, whichever host name was typed.
    /// Used to turn a plain "connection refused" into the command that would have started the bridge.
    /// Always false when no game brings a bridge.
    /// </summary>
    public static bool IsLocalBridge(string? address)
    {
        var bridge = false;
        MatchLocalBridge((address ?? string.Empty).Trim(), ref bridge);
        return bridge;
    }

    /// <summary>
    /// The guest-name rule of a target with <see cref="ConnectTarget.RequiresGuestName"/>: 1-40 ASCII
    /// letters, digits or underscores. The server enforces it, so the client says so in the player's
    /// language instead of letting the server refuse after a connect attempt.
    /// </summary>
    public static bool IsUsableGuestName(string? name)
    {
        if (name is null || name.Length < GuestNameMinimum || name.Length > GuestNameMaximum) return false;
        foreach (var character in name)
            if (character is not ((>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_')) return false;
        return true;
    }
}
