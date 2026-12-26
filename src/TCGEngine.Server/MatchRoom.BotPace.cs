// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Server;

/// <summary>The speed bots play at, so that a person at the table can follow them.</summary>
public sealed partial class MatchRoom
{
    private long _botRestsUntil;

    /// <summary>
    /// How long a bot rests after it did something the table can see; zero lets bots play as fast as the server runs.
    /// </summary>
    /// <remarks>
    /// Without it a bot's whole turn - eight actions - reached the players as one view: cards were simply there, and
    /// nobody saw the opponent play. A pass and a land tapped for mana are no such moments and cost no time. Nothing
    /// waits while a bot rests: the room's lock is free, clocks and the other rooms go on, and a person's own action is
    /// answered at once.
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
            var before = watched && Engine is { } engine ? Sight.Of(engine.State) : default;
            var acted = TryRunOneBotAction(out failure);
            if (acted && watched && Engine is { } after && Sight.Of(after.State) is var now && now.Differs(before))
                // A new turn is announced on screen; its first action waits for that.
                Volatile.Write(ref _botRestsUntil, Environment.TickCount64
                    + (long)(BotPace.TotalMilliseconds * (now.Turn != before.Turn ? 1.6 : 1)));
            return acted;
        }
    }

    /// <summary>What a person sees of a position, as three numbers to compare; never sent or kept.</summary>
    private readonly record struct Sight((int Number, PlayerId Player) Turn, int Table, int Tapped, int Pools)
    {
        /// <summary>Taps that filled a pool are mana being made on the way to the action that spends it.</summary>
        public bool Differs(Sight before) => Turn != before.Turn || Table != before.Table
            || Tapped != before.Tapped && Pools == before.Pools;

        public static Sight Of(MatchState state)
        {
            HashCode table = new(), tapped = new(), pools = new();
            foreach (var player in state.Players)
            {
                table.Add(player.Life); table.Add(player.HasLost);
                foreach (var (name, amount) in player.Resources.Amounts.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                { pools.Add(name); pools.Add(amount); }
            }

            foreach (var zone in state.Zones) { table.Add(zone.Id); table.Add(zone.Count); }
            table.Add(state.Stack.Count);
            foreach (var card in state.Cards.All())
            {
                if (card.Zone.Kind is ZoneKind.Library or ZoneKind.Hand) continue;
                table.Add(card.Id); table.Add(card.Zone); table.Add(card.IsFaceDown); table.Add(card.IsAttacking);
                table.Add(card.HasBeenBlocked); table.Add(card.Damage); table.Add(card.AttachedTo);
                tapped.Add(card.IsTapped);
            }

            return new Sight((state.TurnNumber, state.ActivePlayer), table.ToHashCode(), tapped.ToHashCode(), pools.ToHashCode());
        }
    }
}
