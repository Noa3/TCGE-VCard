// Shows what just happened, after the state that holds it is on the table: a move flies from its old place,
// the bot's card is held up large with one line, a combat sets both Power Levels against each other, a point
// flies to the counter. One press skips; holding keeps a show; reduced motion drops all movement.
import { $, fill, h, t, sleep, reducedMotion, showTime } from './util.js';
import { cardEl } from './card.js';
import { announce } from './layers.js';

export class Show {
  constructor(table) {
    this.table = table; this.running = false; this.skipping = false; this.skipNow = false; this.holding = false;
    this.box = $('#show');
    this.box.addEventListener('pointerdown', e => { if (this.box.classList.contains('over')) return; this.downAt = performance.now(); this.holding = true; e.preventDefault(); });
    this.box.addEventListener('pointerup', () => { if (!this.holding) return; this.holding = false; if (performance.now() - this.downAt < 350) this.skipOne(); });
    this.box.addEventListener('pointercancel', () => { this.holding = false; });
  }

  skipOne() { this.skipNow = true; }
  skipAll() { this.skipping = true; this.skipNow = true; }
  clear() { fill(this.box, ); this.box.hidden = true; this.box.className = 'show'; }

  /** Waits ms, paused while held, cut short by a press. */
  async wait(ms) {
    let left = ms;
    while (left > 0 && !this.skipNow) { await sleep(40); if (!this.holding) left -= 40; }
    const skipped = this.skipNow; this.skipNow = this.skipping; return skipped;
  }
  async pause(ms) { if (this.skipping) return; this.running = true; this.table.renderMain(); await this.wait(ms * (showTime() / 1800)); this.running = false; this.skipping = false; this.skipNow = false; }

  async play(events, before, state) {
    this.running = true; this.skipping = false; this.skipNow = false;
    this.table.renderMain();
    try {
      for (const e of events) {
        if (this.table.state !== state) break;
        await this.one(e, before, state);
      }
    } finally {
      this.clear();
      this.running = false; this.skipping = false; this.skipNow = false;
    }
  }

  async one(e, before, state) {
    const still = reducedMotion() || this.skipping;
    const showBig = !e.yours && e.card && ['play', 'evolve', 'ability', 'token', 'reveal'].includes(e.kind) && state.mode === 'match' || (!e.yours && e.kind === 'play' && e.card);
    if (e.kind === 'combat' && e.combat) return this.combat(e.combat, still);
    if (showBig && !this.skipping) await this.showcase(e, still);
    if (e.kind === 'turn' && !this.skipping) return this.flashTurn(e, still);
    if (e.kind === 'point') return this.point(e, before, still, state);
    if (still) return;
    if (e.card?.id != null && (e.to || e.from)) this.fly(e, before);
    if (e.kind === 'status' || e.kind === 'token') this.pulse(e.to);
    if (e.kind === 'reveal') this.flip(e.card?.id);
    if (e.kind === 'evolve') this.pulse(e.to, 'evolve');
  }

  async showcase(e, still) {
    this.box.hidden = false; this.box.className = `show big${still ? ' still' : ''}`;
    const line = e.text || t('show.played', e.card.name);
    fill(this.box, h('div.show-card', null, cardEl(e.card, { size: 'l', full: true }), h('p.show-line', null, line), h('p.show-tip', null, t('show.tip'))));
    announce(line);
    await this.wait(showTime());
    this.box.hidden = true; fill(this.box, );
  }

  async combat(c, still) {
    this.box.hidden = false; this.box.className = `show combat${still ? ' still' : ''}`;
    const side = (card, pl, who, win) => h('div.fighter', { class: `${who}${win === true ? ' wins' : win === false ? ' loses' : ''}` },
      h('p.f-who', null, who === 'you' ? t('table.you') : this.table.state.foe.name), cardEl(card, { size: 'm' }), h('p.f-pl', null, h('b', null, String(pl)), h('span', null, t('card.pl'))));
    const result = c.won === true ? t('show.combat_won') : c.won === false ? t('show.combat_lost') : t('show.combat_tie');
    fill(this.box, h('div.clash', null, h('h2.clash-h', null, t('show.combat')),
      h('div.clash-row', null, side(c.you, c.youPl, 'you', c.won), h('span.vs', null, `${c.youPl} : ${c.foePl}`), side(c.foe, c.foePl, 'foe', c.won === null ? null : !c.won)),
      h('p.clash-result', { class: c.won === true ? 'good' : c.won === false ? 'bad' : '' }, result), h('p.show-tip', null, t('show.tip'))));
    announce(`${t('show.combat')}: ${c.youPl} : ${c.foePl}. ${result}`);
    if (!this.skipping) await this.wait(showTime() * 1.1);
    this.box.hidden = true; fill(this.box, );
  }

  async flashTurn(e, still) {
    const b = $('#banner');
    b.classList.remove('flash'); void b.offsetWidth; if (!still) b.classList.add('flash');
    await this.wait(still ? 250 : 520);
  }

  /** The point flies from the winner's spot to the counter; the last one gets a big moment. */
  async point(e, before, still, state) {
    const pips = $(`[data-place="${e.to}"]`);
    const last = state.over && (e.amount ?? 0) >= state.pointsToWin;
    if (!pips) return;
    if (!still) {
      const from = before.places.get(e.from) || $(`[data-place="${e.from}"]`)?.getBoundingClientRect();
      const to = pips.getBoundingClientRect();
      if (from) {
        const star = h('div.fly-star', null, '✦');
        $('#fx').append(star);
        const x0 = from.left + from.width / 2, y0 = from.top + from.height / 2, x1 = to.left + to.width / 2, y1 = to.top + to.height / 2;
        const anim = star.animate([{ transform: `translate(${x0}px, ${y0}px) scale(1.6)`, opacity: 1 }, { transform: `translate(${(x0 + x1) / 2}px, ${Math.min(y0, y1) - 60}px) scale(2.2)`, opacity: 1, offset: .5 },
          { transform: `translate(${x1}px, ${y1}px) scale(.8)`, opacity: .9 }], { duration: 760, easing: 'cubic-bezier(.4,0,.2,1)' });
        await Promise.race([anim.finished.catch(() => {}), this.wait(800)]);
        star.remove();
      }
      pips.classList.remove('pop'); void pips.offsetWidth; pips.classList.add('pop');
    }
    if (last && !this.skipping) {
      this.box.hidden = false; this.box.className = `show finale ${e.yours ? 'won' : 'lost'}${still ? ' still' : ''}`;
      fill(this.box, h('div.finale-in', null, h('p', null, t(e.yours ? 'show.last_point_you' : 'show.last_point_foe')), h('strong', null, `${state.you.points} : ${state.foe.points}`)));
      await this.wait(1600);
    }
  }

  fly(e, before) {
    const el = this.table.board.querySelector(`[data-card-id="${e.card.id}"]`);
    if (!el) return;
    const to = el.getBoundingClientRect();
    const from = before.cards.get(e.card.id) || before.places.get(e.from);
    if (!from || !to.width) return;
    const dx = from.left + from.width / 2 - (to.left + to.width / 2), dy = from.top + from.height / 2 - (to.top + to.height / 2);
    const s = Math.max(.3, Math.min(2.5, from.width / to.width || 1));
    if (Math.abs(dx) + Math.abs(dy) < 4) return;
    el.animate([{ transform: `translate(${dx}px, ${dy}px) scale(${s})`, zIndex: 5 }, { transform: 'none', zIndex: 5 }], { duration: 380, easing: 'cubic-bezier(.2,.7,.2,1)' });
  }
  pulse(place, kind = 'pulse') {
    const el = place && $(`[data-place="${place}"]`);
    if (!el) return;
    el.classList.remove(kind); void el.offsetWidth; el.classList.add(kind);
    setTimeout(() => el.classList.remove(kind), 900);
  }
  flip(id) {
    const el = id != null && this.table.board.querySelector(`[data-card-id="${id}"]`);
    el?.animate([{ transform: 'perspective(600px) rotateY(90deg)' }, { transform: 'none' }], { duration: 360, easing: 'ease-out' });
  }
}
