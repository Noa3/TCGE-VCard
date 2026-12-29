#!/usr/bin/env python3
# Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
# No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

"""Plays one VCard match on a running server with two scripted clients over a real WebSocket.

    python3 play_match.py --port 5000 [--host 127.0.0.1] [--seed 7] [--max-actions 4000]

Both clients say Hello, the first creates a two-seat VCard Standard room, the second joins, both
get ready, the host starts, and each client answers its own view: a pending decision with its first
allowed options, otherwise one of its legal actions (seeded random, never a concession). It stops at
the MatchOver message and prints the result; exit code 0 = the match reached a result.
Needs the Python package "websockets".
"""
from __future__ import annotations

import argparse
import asyncio
import json
import random
import sys

import websockets


# WireTransport.Version of src/TCGEngine.Protocol/Protocol.Transport.cs: the server takes no other.
PROTOCOL = 2


class Client:
    def __init__(self, name: str, url: str, rng: random.Random):
        self.name, self.url, self.rng = name, url, rng
        self.ws = None
        self.lobby_id: str | None = None
        self.over: dict | None = None
        self.submitted = 0
        self.rejected = 0
        self.last_key: str | None = None

    async def send(self, kind: str, **fields):
        fields["$type"] = kind
        if Client.trace:
            Client.trace.write(f"{self.name} -> {json.dumps(fields)[:300]}\n")
        await self.ws.send(json.dumps(fields))

    trace = None

    async def recv(self) -> dict:
        message = json.loads(await self.ws.recv())
        if Client.trace:
            view = message.get("view") or {}
            Client.trace.write(f"{self.name} <- {message.get('$type')} "
                               f"{json.dumps({k: v for k, v in message.items() if k != 'view'})[:300]} "
                               f"decisions={len(view.get('pendingDecisions') or [])} legal={[o.get('label') for o in (view.get('legalActions') or [])][:8]}\n")
        return message

    async def until(self, kind: str, timeout: float = 20) -> dict:
        async def wait():
            while True:
                message = await self.recv()
                if message.get("$type") == kind:
                    return message
                if message.get("$type") == "Error":
                    raise RuntimeError(f"{self.name}: {message}")
        return await asyncio.wait_for(wait(), timeout)

    async def act(self, view: dict, max_actions: int):
        decisions = view.get("pendingDecisions") or []
        legal = view.get("legalActions") or []
        key = json.dumps([decisions, legal, view.get("turnNumber"), view.get("phase")], sort_keys=True)
        if key == self.last_key or self.submitted >= max_actions:
            return
        self.last_key = key
        if decisions:
            decision = decisions[0]
            options = decision.get("options") or []
            count = max(decision.get("minSelections", 0), min(1, decision.get("maxSelections", 0)))
            chosen = [o.get("id") for o in options[:count]]
            await self.send("SubmitDecision", lobbyId=self.lobby_id, decisionId=decision["id"], selectedOptionIds=chosen)
            self.submitted += 1
            return
        offers = [o for o in legal if "concede" not in json.dumps(o.get("action", {})).lower()]
        if not offers:
            return
        passes = [o for o in offers if "pass" in json.dumps(o.get("action", {})).lower()]
        others = [o for o in offers if o not in passes]
        pick = self.rng.choice(others) if others and (not passes or self.rng.random() < 0.75) else self.rng.choice(passes or offers)
        await self.send("SubmitAction", lobbyId=self.lobby_id, action=pick["action"])
        self.submitted += 1

    async def play(self, max_actions: int):
        while self.over is None:
            message = await asyncio.wait_for(self.recv(), 60)
            kind = message.get("$type")
            if kind == "MatchOver":
                self.over = message
            elif kind == "View" and message.get("view"):
                if message.get("outcome") is not None or message.get("outcomeKind") is not None:
                    self.over = self.over or {"winners": message.get("winners"), "detail": message.get("outcome"),
                                              "kind": message.get("outcomeKind"), "winnerSeats": message.get("winnerSeats")}
                    continue
                await self.act(message["view"], max_actions)
            elif kind == "ActionRejected":
                self.rejected += 1
                self.last_key = None
                await self.send("RequestView", lobbyId=self.lobby_id)


def choose_format(welcome: dict, args) -> str:
    """--format auto: the first format the server offers for --game (its id, or its gameId field)."""
    if args.format != "auto":
        return args.format
    for entry in welcome.get("availableGameFormats") or []:
        ident = entry if isinstance(entry, str) else (entry.get("id") or entry.get("name") or "")
        game = None if isinstance(entry, str) else entry.get("gameId")
        if game == args.game or (game is None and ident.startswith(args.game)):
            return ident
    # A server of one game names its formats without the game: then every format it offers is that game's.
    games = sorted((welcome.get("availableDecksByGame") or {}).keys())
    offered = welcome.get("availableGameFormats") or []
    if games == [args.game] and offered:
        first = offered[0]
        return first if isinstance(first, str) else (first.get("id") or first.get("name"))
    raise SystemExit(f"no format of {args.game} in {offered}")


async def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, required=True)
    parser.add_argument("--seed", type=int, default=7)
    parser.add_argument("--max-actions", type=int, default=4000)
    parser.add_argument("--format", default="vcard-standard")
    parser.add_argument("--game", default="vcard")
    parser.add_argument("--deck-text", action="append", help="upload this deck text for a seat (twice: one per seat)")
    parser.add_argument("--trace", help="write every message sent and received to this file")
    parser.add_argument("--bot", action="store_true",
                        help="one scripted client hosts and plays against the server's own bot in seat 1")
    args = parser.parse_args()
    if args.trace:
        Client.trace = open(args.trace, "w", encoding="utf-8")
    url = f"ws://{args.host}:{args.port}/ws"
    rng = random.Random(args.seed)
    if args.bot:
        return await bot_match(url, args, Client("Alpha", url, rng))
    a, b = Client("Alpha", url, rng), Client("Beta", url, rng)
    async with websockets.connect(url, max_size=None) as wa, websockets.connect(url, max_size=None) as wb:
        a.ws, b.ws = wa, wb
        for c in (a, b):
            await c.send("Hello", displayName=c.name, protocol=PROTOCOL)
            welcome = await c.until("Welcome")
            c.decks = (welcome.get("availableDecksByGame") or {}).get(args.game) or welcome.get("availableDecks") or []
            print(f"{c.name}: welcome, server {welcome.get('serverVersion')}, decks by game "
                  f"{sorted((welcome.get('availableDecksByGame') or {}).keys())}, formats {welcome.get('availableGameFormats')}")
        await a.send("CreateLobby", name="scripted match", maxPlayers=2, gameFormat=choose_format(welcome, args), seed=args.seed)
        state = await a.until("LobbyState")
        a.lobby_id = b.lobby_id = state["lobby"]["id"] if "id" in state["lobby"] else state["lobby"]["lobbyId"]
        print(f"lobby {a.lobby_id}: game {state['lobby'].get('gameId')}, "
              f"format {state['lobby'].get('gameFormat')}")
        await b.send("JoinLobby", lobbyId=a.lobby_id)
        await b.until("LobbyState")
        for i, c in enumerate((a, b)):
            if args.deck_text:
                text = open(args.deck_text[i % len(args.deck_text)], encoding="utf-8").read()
                await c.send("ImportDeck", lobbyId=a.lobby_id, name=f"{c.name} deck", text=text)
                imported = await c.until("DeckImported")
                print(f"{c.name}: imported deck {imported.get('deckId')!r} ({imported.get('cardCount', imported.get('cards'))} cards), "
                      f"refusals {imported.get('unresolved')}")
            else:
                await c.send("ChooseDeck", lobbyId=a.lobby_id, deckId=c.decks[i % len(c.decks)])
        for c in (a, b):
            await c.send("SetReady", lobbyId=a.lobby_id, ready=True)
        await asyncio.sleep(0.5)
        await a.send("StartMatch", lobbyId=a.lobby_id)
        await asyncio.wait_for(asyncio.gather(a.play(args.max_actions), b.play(args.max_actions)), 900)
    over = a.over or b.over
    print(f"result: winners {over.get('winners')} seats {over.get('winnerSeats')} kind {over.get('kind')} "
          f"detail {over.get('detail')!r}; submitted {a.submitted}+{b.submitted}, rejected {a.rejected}+{b.rejected}")
    return 0 if over else 1


async def bot_match(url: str, args, a: Client) -> int:
    """The host alone: a room of two seats, the server's bot in seat 1 with the second deck, played to the result."""
    async with websockets.connect(url, max_size=None) as wa:
        a.ws = wa
        await a.send("Hello", displayName=a.name, protocol=PROTOCOL)
        welcome = await a.until("Welcome")
        decks = (welcome.get("availableDecksByGame") or {}).get(args.game) or welcome.get("availableDecks") or []
        print(f"{a.name}: welcome, server {welcome.get('serverVersion')}, decks {decks}")
        await a.send("CreateLobby", name="bot match", maxPlayers=2, gameFormat=choose_format(welcome, args), seed=args.seed)
        state = await a.until("LobbyState")
        a.lobby_id = state["lobby"]["id"] if "id" in state["lobby"] else state["lobby"]["lobbyId"]
        await a.send("SetSeatBot", lobbyId=a.lobby_id, seat=1, isBot=True)
        await a.until("LobbyState")
        await a.send("ChooseDeck", lobbyId=a.lobby_id, deckId=decks[0])
        await a.send("ChooseDeck", lobbyId=a.lobby_id, deckId=decks[1 % len(decks)], seat=1)
        await a.send("SetReady", lobbyId=a.lobby_id, ready=True)
        await asyncio.sleep(0.5)
        await a.send("StartMatch", lobbyId=a.lobby_id)
        await asyncio.wait_for(a.play(args.max_actions), 900)
    over = a.over or {}
    print(f"result: winners {over.get('winners')} seats {over.get('winnerSeats')} kind {over.get('kind')} "
          f"detail {over.get('detail')!r}; host submitted {a.submitted}, rejected {a.rejected}; seat 1 played by the server's bot")
    return 0 if a.over else 1


if __name__ == "__main__":
    sys.exit(asyncio.run(main()))
