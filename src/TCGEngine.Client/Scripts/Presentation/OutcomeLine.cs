// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text.RegularExpressions;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The result screen's outcome line ("Host won (Seat 0 wins)") in the reader's language.
/// </summary>
/// <remarks>
/// <para>
/// <b>From the server's structure, not from its sentence.</b> A current server sends the kind of ending
/// (<see cref="MatchOutcomeKinds"/>) and the winners' seats beside its English sentence; the line is composed from
/// catalogue keys with the winners' names as received. An older server sends only the sentence; its fixed shapes
/// (<c>Draw</c>, <c>&lt;names&gt; won (Seat N wins)</c>, <c>&lt;names&gt; won (Concluded)</c>, <c>Concluded</c>) are recognised
/// when the names in it are exactly the announced winners. Anything else is server prose and goes through the
/// server-text catalogue, which leaves unknown text as received.
/// </para>
/// <para>Godot-free: it returns a key and arguments, the scene words them with <c>UiLocalization.Text</c>.</para>
/// </remarks>
public sealed record OutcomeLine(string? Key, IReadOnlyList<object> Arguments, string? Supplied)
{
    public const string DrawKey = "result.outcome.draw";
    public const string SeatWinsKey = "result.outcome.seat_wins";
    public const string ConcludedWinnersKey = "result.outcome.concluded_winners";
    public const string ConcludedKey = "result.outcome.concluded";
    /// <summary>Put between two winners' names (", " is not used: a name may contain a comma).</summary>
    public const string JoinerKey = "result.outcome.joiner";

    private static readonly Regex LegacySeat = new(@"^(?<names>.+) won \(Seat (?<seat>\d+) wins\)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);
    private static readonly Regex LegacyConcluded = new(@"^(?<names>.+) won \(Concluded\)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    public static OutcomeLine From(MatchOverMessage result)
    {
        var winners = result.Winners ?? Array.Empty<string>();
        switch (result.Kind)
        {
            case MatchOutcomeKinds.Draw when winners.Count == 0:
                return new(DrawKey, Array.Empty<object>(), null);
            case MatchOutcomeKinds.SeatWins when winners.Count == 1 && result.WinnerSeats is [var seat]:
                return new(SeatWinsKey, new object[] { new WinnerNames(winners), SeatNumber(seat) }, null);
            case MatchOutcomeKinds.Concluded when winners.Count == 0:
                return new(ConcludedKey, Array.Empty<object>(), null);
            case MatchOutcomeKinds.Concluded:
                return new(ConcludedWinnersKey, new object[] { new WinnerNames(winners) }, null);
        }
        return Legacy(result.Detail ?? string.Empty, winners);
    }

    /// <summary>
    /// The seat as players see it: the wire counts seats from 0, while the room ("SEAT 01"), the seat badges and the
    /// presence notices count from 1 - a winner shown as "Seat 0" sat in the room's first seat.
    /// </summary>
    private static int SeatNumber(int index) => index + 1;

    /// <summary>The sentence of a server that sends no structure: only its exact fixed shapes are reworded.</summary>
    private static OutcomeLine Legacy(string detail, IReadOnlyList<string> winners)
    {
        if (detail == "Draw" && winners.Count == 0) return new(DrawKey, Array.Empty<object>(), null);
        if (detail == "Concluded" && winners.Count == 0) return new(ConcludedKey, Array.Empty<object>(), null);
        var joined = string.Join(" and ", winners);
        if (winners.Count == 1 && LegacySeat.Match(detail) is { Success: true } seat && seat.Groups["names"].Value == joined
            && int.TryParse(seat.Groups["seat"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            return new(SeatWinsKey, new object[] { new WinnerNames(winners), SeatNumber(index) }, null);
        if (winners.Count > 0 && LegacyConcluded.Match(detail) is { Success: true } concluded && concluded.Groups["names"].Value == joined)
            return new(ConcludedWinnersKey, new object[] { new WinnerNames(winners) }, null);
        return new(null, Array.Empty<object>(), detail);
    }

    /// <summary>The line in the language <paramref name="text"/> looks keys up in; unknown server prose through <paramref name="serverText"/>.</summary>
    public string Format(Func<string, object[], string> text, Func<string, string> serverText)
    {
        if (Key is null) return serverText(Supplied ?? string.Empty);
        var arguments = Arguments.Select(argument => argument is WinnerNames names
            ? (object)string.Join(text(JoinerKey, Array.Empty<object>()), names.Names) : argument).ToArray();
        return text(Key, arguments);
    }

    /// <summary>Winners' names exactly as the server announced them, joined in the reader's language.</summary>
    public sealed record WinnerNames(IReadOnlyList<string> Names);
}
