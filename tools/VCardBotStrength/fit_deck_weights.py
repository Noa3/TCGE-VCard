#!/usr/bin/env python3
# Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
# No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

"""Fits what each card is worth in a VCard deck from sampled bot matches and writes the deck completer's weights file.

Usage:
  VCardBotStrength --completer Normal --sample 1 --decks 100 --element Water --first-deck 20000 --first-seed 3000000 --out s-Water.jsonl
  (once per Element, other first-deck / first-seed ranges)
  python3 tools/VCardBotStrength/fit_deck_weights.py --lambdas 5,10,20,40 --out src/TCGEngine.Games.VCard/Data/vcard-deck-weights.json s-*.jsonl

Every game line carries the deck's cards (distinct ids), its Element and whether the generated deck won. The model is a
binomial logistic regression per deck: win odds = element intercept + sum of the weights of the cards the deck holds,
ridge-penalised so a card seen in few decks stays near zero. The penalty is picked by five-fold cross-validation over
decks; the printed cross-validated log-likelihood is compared with the element-only model so a fit that learned nothing
shows. Needs numpy.
"""
import argparse, collections, json, os
import numpy as np

ap = argparse.ArgumentParser()
ap.add_argument('--lambdas', default='5,10,20,40')
ap.add_argument('--out', required=True)
ap.add_argument('--catalogue', default=os.path.join(os.path.dirname(__file__), '..', '..', 'src', 'TCGEngine.Games.VCard', 'Data', 'vcard-cards.json'))
ap.add_argument('files', nargs='+')
a = ap.parse_args()

rows = [json.loads(l) for f in a.files for l in open(f)]
decks = {}
for r in rows:
    d = decks.setdefault(r['deck'], {'cards': r['cards'], 'el': r['element'], 'w': 0, 'n': 0})
    d['w'] += int(r['won']); d['n'] += 1
ids = sorted({c for d in decks.values() for c in d['cards']})
els = sorted({d['el'] for d in decks.values()})
cidx = {c: i for i, c in enumerate(ids)}; eidx = {e: i for i, e in enumerate(els)}
D = list(decks.values()); N = len(D)
X = np.zeros((N, len(ids) + len(els)))
for k, d in enumerate(D):
    for c in d['cards']: X[k, cidx[c]] = 1
    X[k, len(ids) + eidx[d['el']]] = 1
n = np.array([d['n'] for d in D], float); w = np.array([d['w'] for d in D], float)


def fit(X, n, w, lam, iters=50):
    p = X.shape[1]; b = np.zeros(p); pen = np.full(p, lam); pen[len(ids):] = 1e-3
    for _ in range(iters):
        mu = 1 / (1 + np.exp(-(X @ b)))
        g = X.T @ (w - n * mu) - pen * b
        H = (X * (n * mu * (1 - mu))[:, None]).T @ X + np.diag(pen)
        step = np.linalg.solve(H, g); b += step
        if np.abs(step).max() < 1e-6: break
    return b


def loglik(mu, n, w):
    mu = np.clip(mu, 1e-9, 1 - 1e-9)
    return float((w * np.log(mu) + (n - w) * np.log(1 - mu)).sum())


perm = np.random.default_rng(1).permutation(N); folds = np.array_split(perm, 5)
best = None
for lam in [float(x) for x in a.lambdas.split(',')]:
    tot = sum(loglik(1 / (1 + np.exp(-(X[f] @ fit(X[np.setdiff1d(perm, f)], n[np.setdiff1d(perm, f)], w[np.setdiff1d(perm, f)], lam)))), n[f], w[f]) for f in folds)
    print('lambda', lam, 'cross-validated log-likelihood', round(tot, 2))
    if best is None or tot > best[0]: best = (tot, lam)
Xe = X[:, len(ids):]; base = 0
for f in folds:
    tr = np.setdiff1d(perm, f); p = Xe[tr].T @ w[tr] / (Xe[tr].T @ n[tr]).clip(1)
    base += loglik(Xe[f] @ p, n[f], w[f])
print('element-only model', round(base, 2), '-> best lambda', best[1])
b = fit(X, n, w, best[1])
cat = json.load(open(a.catalogue))
out = {
    'formatVersion': '1',
    'generator': 'tools/VCardBotStrength/fit_deck_weights.py',
    'catalogueDataVersion': cat.get('dataVersion'),
    'sample': {'decks': N, 'games': int(n.sum()), 'lambda': best[1], 'crossValidatedLogLikelihood': round(best[0], 2), 'elementOnlyLogLikelihood': round(base, 2)},
    'cards': {c: round(float(b[cidx[c]]), 3) for c in ids},
}
with open(a.out, 'w', newline='\n') as fh:
    json.dump(out, fh, indent=1, sort_keys=False); fh.write('\n')
print('wrote', a.out, len(ids), 'cards')
