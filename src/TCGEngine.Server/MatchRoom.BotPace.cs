// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Server;

/// <summary>The speed bots play at, so that a person at the table can follow them.</summary>
public sealed partial class MatchRoom
{
    private long _botRestsUntil;
    private Sight? _seen;
    private bool _botFast;
    private int _restTurn = -1;
    private long _restSpentMs;

    /// <summary>Whether the person at the table asked for the quick pace (<see cref="TrySetBotSpeed"/>).</summary>
    public bool BotFast => Volatile.Read(ref _botFast);

    /// <summary>
    /// A person who plays alone against bots chooses the quick pace; it takes hold at once, in the middle of a rest too.
    /// </summary>
    /// <remarks>
    /// Only a seated person may ask, and only when every other seat is a bot: at a table of people the pace is nobody's to
    /// set. The choice is the room's and gone with it; a client sends it again for the next match.
    /// </remarks>
    public bool TrySetBotSpeed(string sessionId, bool fast, out string? error)
    {
        lock (_gate)
        {
            var mine = _seats.FirstOrDefault(seat => seat.Occupied && !seat.IsBot && seat.SessionId == sessionId);
            if (mine is null) { error = "You do not sit at this table."; return false; }
            if (_seats.Any(seat => seat.Occupied && !seat.IsBot && seat != mine) || !_seats.Any(seat => seat.Occupied && seat.IsBot))
            { error = "The pace of the bots is for a table of one person against bots."; return false; }
            Volatile.Write(ref _botFast, fast);
            if (fast && BotPace > TimeSpan.Zero)
            {
                // What was a long rest ends with the quick one: the switch is felt in the same second.
                var quick = Environment.TickCount64 + (long)BotRestPlan.Clamp(BotPace, BotPace).TotalMilliseconds;
                if (Volatile.Read(ref _botRestsUntil) > quick) Volatile.Write(ref _botRestsUntil, quick);
            }
            error = null; return true;
        }
    }

    /// <summary>
    /// How long a bot rests after it did something the table can see; zero lets bots play as fast as the server runs.
    /// </summary>
    /// <remarks>
    /// Without it a bot's whole turn - eight actions - reached the players as one view: cards were simply there, and
    /// nobody saw the opponent play. A pass and a land tapped for mana are no such moments and cost no time. Nothing
    /// waits while a bot rests: the room's lock is free, clocks and the other rooms go on, and a person's own action is
    /// answered at once. After an entrance on a stage or a combat won there the rest is longer, whoever's action brought
    /// it: the table shows these at length, and a bot that plays on would play behind that picture.
    /// </remarks>
    public TimeSpan BotPace { get; init; }

    /// <summary>Whether the bots of this room rest now.</summary>
    public bool BotRests => BotPace > TimeSpan.Zero && Environment.TickCount64 < Volatile.Read(ref _botRestsUntil);

    /// <summary>One bot action (<see cref="TryRunOneBotAction"/>), followed by a rest when the table saw it.</summary>
    public bool TryRunOneBotActionAtPace(out string? failure)
    {
        if (BotPace <= TimeSpan.Zero) return TryRunOneBotAction(out failure);
        lock (_gate)
        {
            // Only bots at the table (or everybody gone): nobody to play slowly for.
            var watched = _seats.Any(seat => seat.Occupied && !seat.IsBot && !seat.HeldForDisconnect);
            var before = watched && Engine is { } engine ? Sight.Of(engine) : default;
            if (watched && _seen is { } seen && before.IsMomentAfter(seen))
            {
                // A person's action brought it: the bot looks on first.
                _seen = before; Rest(BotRestPlan.Moment); failure = null;
                return false;
            }

            var hand = watched && Engine is { } start ? HandCards(start) : null;
            var acted = TryRunOneBotAction(out failure);
            if (!watched || Engine is not { } after) return acted;
            var now = Sight.Of(after);
            if (acted && now.Differs(before))
            {
                // A new turn is announced on screen; its first action waits for that.
                var played = hand is null ? -1 : PlayedTextLength(after, hand);
                var times = BotRestPlan.Times(BotFast, now.IsMomentAfter(before), played >= 0 || now.Stack != before.Stack, Math.Max(played, 0),
                    now.Turn != before.Turn);
                Rest(times);
            }
            _seen = now;
            return acted;
        }

        void Rest(double times)
        {
            var turn = Engine?.State.TurnNumber ?? 0;
            if (turn != _restTurn) { _restTurn = turn; _restSpentMs = 0; }
            var rest = BotRestPlan.Clamp(BotPace, TimeSpan.FromMilliseconds(BotPace.TotalMilliseconds * times));
            // A turn's rests never take more than a part of its clock: a bot must not run a person's limit out.
            if (Uhr.Ueberwacht)
                rest = TimeSpan.FromMilliseconds(Math.Max(0, Math.Min(rest.TotalMilliseconds, Uhr.LimitSeconds * 400.0 - _restSpentMs)));
            _restSpentMs += (long)rest.TotalMilliseconds;
            Volatile.Write(ref _botRestsUntil, Environment.TickCount64 + (long)rest.TotalMilliseconds);
        }
    }

    private static HashSet<CardInstanceId> HandCards(MatchEngine engine) =>
        engine.State.Zones.Where(zone => zone.Kind == ZoneKind.Hand).SelectMany(zone => zone.Order).ToHashSet();

    /// <summary>The length of the rules text of the card that left a hand for the table, or -1 when none did.</summary>
    private static int PlayedTextLength(MatchEngine engine, HashSet<CardInstanceId> hand)
    {
        var left = hand.Where(id => engine.State.Cards.TryGet(id) is { } card && card.Zone.Kind is not (ZoneKind.Hand or ZoneKind.Library)).ToList();
        return left.Count == 0 ? -1 : left.Max(id => engine.State.Cards.GetDefinition(id).OracleText?.Length ?? 0);
    }

    /// <summary>What a person sees of a position, as numbers to compare; never sent.</summary>
    /// <param name="Curtains">Cards that wait face down in a stage's Active Spot.</param>
    /// <param name="Points">The points won on a stage; 0 in a game without one.</param>
    private readonly record struct Sight((int Number, PlayerId Player) Turn, int Table, int Tapped, int Pools, int Curtains, int Points, int Stack = 0)
    {
        /// <summary>Somebody entered a stage, or a combat there was won.</summary>
        public bool IsMomentAfter(Sight before) => Curtains < before.Curtains || Points > before.Points;

        /// <summary>Taps that filled a pool are mana being made on the way to the action that spends it.</summary>
        public bool Differs(Sight before) => Turn != before.Turn || Table != before.Table
            || Tapped != before.Tapped && Pools == before.Pools;

        public static Sight Of(MatchEngine engine)
        {
            var state = engine.State; var curtains = 0; var stage = false;
            HashCode table = new(), tapped = new(), pools = new();
            foreach (var player in state.Players)
            {
                table.Add(player.Life); table.Add(player.HasLost);
                foreach (var (name, amount) in player.Resources.Amounts.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                { pools.Add(name); pools.Add(amount); }
            }

            foreach (var zone in state.Zones)
            {
                table.Add(zone.Id); table.Add(zone.Count);
                if (zone.Kind != ZoneKind.ActiveSpot) continue;
                stage = true; curtains += zone.Order.Count(card => state.Cards.Get(card).IsFaceDown);
            }

            table.Add(state.Stack.Count);
            foreach (var card in state.Cards.All())
            {
                if (card.Zone.Kind is ZoneKind.Library or ZoneKind.Hand) continue;
                table.Add(card.Id); table.Add(card.Zone); table.Add(card.IsFaceDown); table.Add(card.IsAttacking);
                table.Add(card.HasBeenBlocked); table.Add(card.Damage); table.Add(card.AttachedTo);
                tapped.Add(card.IsTapped);
            }

            return new Sight((state.TurnNumber, state.ActivePlayer), table.ToHashCode(), tapped.ToHashCode(), pools.ToHashCode(),
                curtains, stage ? state.Players.Sum(player => engine.Rules.ScoreSystem.ScoreOf(state, player.Id)) : 0, state.Stack.Count);
        }
    }
}

/// <summary>How long a bot rests after a move, in times of <see cref="MatchRoom.BotPace"/>, and the bounds of a rest.</summary>
/// <remarks>
/// A card played, attached or an effect resolved is what a person reads, so it rests longest and longer still when the card
/// has rules text; every other visible move rests less. The quick pace keeps the old single rest for all of them. A pass and
/// a land tapped for mana are no moves and cost nothing (<see cref="MatchRoom.TryRunOneBotActionAtPace"/> never asks).
/// </remarks>
public static class BotRestPlan
{
    /// <summary>After an entrance on a stage or a combat won there: the table shows it at length.</summary>
    public const double Moment = 5;
    /// <summary>A card played or an effect resolved, at the normal pace (1.8 s at 550 ms).</summary>
    public const double Card = 3.3;
    /// <summary>What the longest rules text adds to <see cref="Card"/>.</summary>
    public const double TextExtra = 1.45;
    /// <summary>Any other visible move at the normal pace (0.8 s at 550 ms).</summary>
    public const double Other = 1.45;
    /// <summary>Rules text of this many characters or more adds all of <see cref="TextExtra"/>.</summary>
    public const int LongText = 240;
    /// <summary>No rest of a public server is longer or shorter than these (while the pace is on at all).</summary>
    public static readonly TimeSpan Longest = TimeSpan.FromSeconds(4), Shortest = TimeSpan.FromMilliseconds(120);

    /// <param name="fast">The quick pace was chosen.</param>
    /// <param name="moment">An entrance or a combat won.</param>
    /// <param name="card">A card was played or an effect resolved.</param>
    /// <param name="textLength">Characters of that card's rules text.</param>
    /// <param name="newTurn">The move began a turn.</param>
    public static double Times(bool fast, bool moment, bool card, int textLength, bool newTurn)
    {
        if (moment) return Moment;
        if (fast) return newTurn ? 1.6 : 1;
        if (card) return Card + TextExtra * Math.Clamp(textLength / (double)LongText, 0, 1);
        return newTurn ? 1.6 : Other;
    }

    /// <summary>A rest inside the bounds; the pace zero (a scripted run) stays zero.</summary>
    public static TimeSpan Clamp(TimeSpan pace, TimeSpan rest) =>
        pace <= TimeSpan.Zero ? TimeSpan.Zero : rest < Shortest ? Shortest : rest > Longest ? Longest : rest;
}
