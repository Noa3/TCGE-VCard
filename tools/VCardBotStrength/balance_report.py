#!/usr/bin/env python3
# Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
# No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

"""Summarise a `VCardBotStrength --balance` run (one JSON line per game) into the deck balance tables.

usage: balance_report.py games.jsonl [more.jsonl ...]
"""
import collections
import json
import math
import sys


def wilson(wins, n, z=1.959963984540054):
    if n == 0:
        return 0.0, 0.0
    p = wins / n
    d = 1 + z * z / n
    c = (p + z * z / (2 * n)) / d
    h = z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / d
    return c - h, c + h


def short(deck):
    return deck.split('-')[0].capitalize() + '/' + deck.split('-', 1)[1]


def main(paths):
    games = [json.loads(line) for path in paths for line in open(path, encoding='utf-8') if line.strip()]
    decks = sorted({g['deck0'] for g in games} | {g['deck1'] for g in games})
    n = len(games)
    print(f'{n} games from {", ".join(paths)}')
    print()
    print('| Deck | Games | Wins | Win rate | 95% Wilson | as seat 0 | as seat 1 |')
    print('| --- | ---: | ---: | ---: | --- | ---: | ---: |')
    for deck in decks:
        mine = [(g, 0) for g in games if g['deck0'] == deck] + [(g, 1) for g in games if g['deck1'] == deck]
        wins = sum(1 for g, s in mine if g['winner'] == s)
        lo, hi = wilson(wins, len(mine))
        seat = []
        for s in (0, 1):
            part = [g for g, k in mine if k == s]
            seat.append(f'{100 * sum(1 for g in part if g["winner"] == s) / max(1, len(part)):.1f}%')
        print(f'| {short(deck)} | {len(mine)} | {wins} | {100 * wins / max(1, len(mine)):.1f}% | {100 * lo:.1f}-{100 * hi:.1f}% | {seat[0]} | {seat[1]} |')
    print()
    print('| Pair (row deck wins) | Games | Row wins | Rate | 95% Wilson |')
    print('| --- | ---: | ---: | ---: | --- |')
    for i, a in enumerate(decks):
        for b in decks[i + 1:]:
            part = [(g, 0) for g in games if g['deck0'] == a and g['deck1'] == b] + [(g, 1) for g in games if g['deck1'] == a and g['deck0'] == b]
            wins = sum(1 for g, s in part if g['winner'] == s)
            lo, hi = wilson(wins, len(part))
            print(f'| {short(a)} vs {short(b)} | {len(part)} | {wins} | {100 * wins / max(1, len(part)):.1f}% | {100 * lo:.1f}-{100 * hi:.1f}% |')
    print()
    first = sum(1 for g in games if g['winner'] == 0)
    print(f'seat 0 wins {first}/{n} ({100 * first / max(1, n):.1f}%)')

    def share(pred):
        k = sum(1 for g in games if pred(g))
        return f'{k}/{n} ({100 * k / max(1, n):.1f}%)'

    print('matches with an evolution to PL9:', share(lambda g: any(g['pl9'])))
    print('matches with an evolution to PL10:', share(lambda g: any(g['pl10'])))
    print('matches with a World in play:', share(lambda g: g['world']))
    print('matches in which a deck ran empty (reshuffled, rule 8.2.10.1, not a loss):', share(lambda g: any(e > 0 for e in g['empties'])))
    print('matches unfinished at the action cap:', share(lambda g: g['unfinished']))
    print('matches ended by an error (refused action, missing answer, exception):', share(lambda g: g['error']))
    print(f'average turns {sum(g["turns"] for g in games) / max(1, n):.1f}, average actions {sum(g["actions"] for g in games) / max(1, n):.0f}, '
          f'average ms per game {sum(g["ms"] for g in games) / max(1, n):.0f}')
    offered = sum(sum(g['evoOfferedTurns']) for g in games)
    missed = sum(sum(g['evoMissedTurns']) for g in games)
    taken = sum(sum(g['evoTakenTurns']) for g in games)
    wo = sum(sum(g['worldOfferedTurns']) for g in games)
    wt = sum(sum(g['worldTakenTurns']) for g in games)
    print(f'seat-turns with an evolution offered {offered}, with an evolution taken {taken}, offered but none taken {missed} '
          f'({100 * missed / max(1, offered):.1f}%)')
    print(f'seat-turns with a World offered {wo}, with a World played {wt} ({100 * wt / max(1, wo):.1f}%)')
    per = collections.defaultdict(lambda: [0, 0, 0, 0])
    for g in games:
        for s, deck in ((0, g['deck0']), (1, g['deck1'])):
            per[deck][0] += 1
            per[deck][1] += g['pl9'][s]
            per[deck][2] += g['pl10'][s]
            per[deck][3] += g['worldTakenTurns'][s] > 0
    for deck in decks:
        k, a, b, w = per[deck]
        print(f'  {short(deck)}: own PL9 in {100 * a / k:.1f}%, own PL10 in {100 * b / k:.1f}%, played a World in {100 * w / k:.1f}% of its {k} matches')
    errors = collections.Counter(g['error'][:120] for g in games if g['error'])
    for message, count in errors.most_common(5):
        print(f'  error x{count}: {message}')


if __name__ == '__main__':
    main(sys.argv[1:])
