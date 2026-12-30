// The table: renders a State of the contract, lets the player act, and paces the bot through show.js.
import { $, fill, $$, h, icon, t, store, settings, sleep } from './util.js';
import { cardEl, cardLabel, statusEl } from './card.js';
import { openLayer, closeLayer, isOpen, setGuard, confirmBox, toast, announce, showDialog } from './layers.js';
import { Show } from './show.js';

const SIZE = w => (w < 84 ? 'xs' : w < 124 ? 's' : w < 190 ? 'm' : 'l');

export class Table {
  constructor(app) {
    this.app = app;
    this.root = $('#table');
    this.board = $('#board');
    this.state = null; this.sel = null; this.picks = []; this.busy = false; this.hintOpen = false;
    this.show = new Show(this);
    this.zones = Object.fromEntries($$('.zone', this.board).map(z => [z.className.match(/z-(\w+)/)[1], z]));
    $('#main').addEventListener('click', () => this.pressMain());
    $('#log-btn').addEventListener('click', () => this.openLog());
    // a press beside the enlarged card or the drawer closes it, as the back button does
    for (const id of ['sheet', 'drawer']) $(`#${id}`).addEventListener('click', e => { if (e.target.id === id) id === 'sheet' ? this.deselect() : closeLayer(id); });
    $('#menu-btn').addEventListener('click', () => this.openMatchMenu());
    this.board.addEventListener('click', e => this.onBoardClick(e));
    this.board.addEventListener('keydown', e => { if ((e.key === 'Enter' || e.key === ' ') && e.target.matches('[data-card-id], .slot')) { e.preventDefault(); this.onBoardClick(e); } });
    this.board.addEventListener('pointerdown', e => this.dragStart(e));
    addEventListener('resize', () => this.queueLayout());
    addEventListener('keydown', e => this.onKey(e));
    if (window.ResizeObserver) { const ro = new ResizeObserver(() => this.queueLayout()); ro.observe(this.root); ro.observe(this.board); }
  }

  // ---- entering and leaving ---------------------------------------------------------------------------------
  enter(state) {
    this.state = null; this.sel = null; this.picks = [];
    $('#menu').hidden = true; this.root.hidden = false;
    document.body.classList.add('playing');
    sessionStorage.setItem('tcge-vcard.view', 'table');
    setGuard(() => this.askLeave());
    this.handle(state);
  }
  leave() {
    this.show.skipAll();
    setGuard(null);
    for (const name of ['sheet', 'drawer']) if (isOpen(name)) closeLayer(name);
    this.root.hidden = true; document.body.classList.remove('playing');
    sessionStorage.removeItem('tcge-vcard.view');
    this.state = null;
    this.app.showMenu();
  }
  async askLeave() {
    if (!this.state || this.state.over) return this.leave();
    const lesson = this.state.mode === 'lesson';
    if (await confirmBox(t(lesson ? 'leave.lesson_title' : 'leave.title'), t(lesson ? 'leave.lesson_text' : 'leave.text'), t('leave.yes'), t('leave.no'))) this.leave();
  }

  // ---- the loop: show what happened, then let the bot move when it is its turn -------------------------------
  async handle(state) {
    if (!state) return;
    const before = this.snapshot();
    const prev = this.state;
    if (state.refused) toast(t('table.refused', state.refused));
    this.state = state;
    if (this.sel != null && !this.findCard(this.sel)) this.sel = null;
    if (!prev || prev.ask?.id !== state.ask?.id) this.picks = [];
    this.render();
    this.app.persist(state);
    this.announceNew(prev, state);
    if (prev && state.events?.length && !state.refused) await this.show.play(state.events, before, state);
    if (this.state !== state) return;
    this.renderMain();
    if (state.over && state.mode === 'match') return this.showOver(state);
    if ((state.next === 'foe' || state.next === 'auto') && !state.ask) {
      if (!state.events?.some(e => !e.yours)) await this.show.pause(state.next === 'auto' ? 500 : 380);
      if (this.state !== state) return;
      this.call(() => this.app.engine.step());
    }
  }

  async call(fn) {
    if (this.busy) return;
    this.busy = true; this.renderMain();
    let next;
    try { next = await fn(); } catch (err) { this.busy = false; return this.app.lost(err); }
    this.busy = false;
    await this.handle(next);
  }

  act(i) {
    const a = this.state?.actions.find(x => x.i === i);
    if (!a) return;
    if (isOpen('sheet')) closeLayer('sheet');
    this.sel = null;
    this.call(() => this.app.engine.act(i));
  }

  pressMain() {
    const s = this.state;
    if (!s) return;
    if (this.show.running) return this.show.skipAll();
    if (s.over) return s.mode === 'match' ? this.showOver(s) : this.leave();
    const main = s.actions.find(a => a.main);
    if (main && !s.ask) this.act(main.i);
    else if (s.lesson?.canNext && !s.ask) this.call(() => this.app.engine.lesson('next'));
  }

  // ---- rendering ----------------------------------------------------------------------------------------------
  findCard(id) {
    const s = this.state; if (!s || id == null) return null;
    const all = [];
    for (const side of ['you', 'foe']) {
      const seat = s[side];
      all.push(...(seat.hand || []), ...seat.trash, ...seat.supports, ...seat.mascots);
      for (const spot of [seat.active, ...seat.backstage]) if (spot.card) all.push(spot.card, ...(spot.card.attached || []), ...(spot.card.under || []));
    }
    if (s.world) all.push(s.world);
    for (const q of s.queue) if (q.card) all.push(q.card);
    for (const o of s.ask?.options || []) if (o.card) all.push(o.card);
    return all.find(c => c && c.id === id) || null;
  }
  actionsFor(id) { return (this.state?.actions || []).filter(a => a.card === id && !a.main); }

  render() {
    const s = this.state;
    this.root.dataset.mode = s.mode;
    this.root.classList.toggle('window', !!s.window);
    this.root.classList.toggle('your-turn', !!s.yourTurn);
    $('#respond').hidden = !s.window;
    const z = this.zones;
    fill(z.fbk, ...s.foe.backstage.map((sp, i) => this.slot(sp, t('place.backstage', i + 1))));
    fill(z.fa, this.slot(s.foe.active, t('place.active'), 'active'));
    fill(z.fr, ...this.extras(s.foe, 'foe'));
    fill(z.wo, this.slot({ id: 'world', card: s.world, status: [] }, t('place.world'), 'world'));
    fill(z.ya, this.slot(s.you.active, t('place.active'), 'active'));
    fill(z.yr, ...this.extras(s.you, 'you'));
    fill(z.ybk, ...s.you.backstage.map((sp, i) => this.slot(sp, t('place.backstage', i + 1))));
    fill(z.qu, ...s.queue.map(q => h('div.q', { class: q.yours ? 'mine' : 'theirs' }, q.card ? this.cardButton(q.card, 'xs') : null, h('span', null, q.text))));
    fill(z.hand, ...(s.you.hand || []).map(c => this.cardButton(c, 'm', 'hand')), (s.you.hand || []).length ? null : h('p.hand-empty', null, t('table.hand_empty')));
    $('#banner-phase').textContent = s.phase?.name || '';
    this.renderScore();
    this.renderCoach();
    this.renderAsk();
    this.renderReader();
    this.renderMain();
    this.mark();
    this.layout();
  }

  slot(spot, caption, kind = '') {
    const card = spot.card;
    const el = h('div.slot', { 'data-place': spot.id, class: kind, 'aria-label': caption },
      card ? this.cardButton(card) : h('span.cap', null, caption), statusEl(spot.status));
    if (spot.status?.some(x => x.id === 'burn')) el.classList.add('burn');
    return el;
  }

  extras(seat, side) {
    const top = seat.trash[seat.trash.length - 1];
    const pile = (place, label, count, inner) => h('div.pile', { 'data-place': place, 'aria-label': `${label}: ${count}`, role: 'button', tabindex: '0' },
      inner, h('span.count', null, h('b', null, String(count)), h('span', null, label)));
    return [
      h('div.slot.mini', { 'data-place': `${side}:mascot`, 'aria-label': t('place.mascot') }, seat.mascots[0] ? this.cardButton(seat.mascots[0]) : h('span.cap', null, icon('mascot'), t('place.mascot'))),
      h('div.slot.mini', { 'data-place': `${side}:support`, 'aria-label': t('place.support') }, seat.supports.length ? this.cardButton(seat.supports[seat.supports.length - 1]) : h('span.cap', null, icon('support'), t('place.support')),
        seat.supports.length > 1 ? h('span.count.over', null, h('b', null, String(seat.supports.length))) : null),
      pile(`${side}:deck`, t('place.deck'), seat.deckCount ?? seat.deck, h('div.card.back.s-xs', null, h('span.back-star', null, icon('star', 'i back-i')))),
      pile(`${side}:trash`, t('place.trash'), seat.trash.length, top ? cardEl(top, { size: 'xs' }) : h('div.card.ghost.s-xs')),
    ];
  }

  cardButton(card, size = 'm', where = '') {
    const el = cardEl(card, { size });
    el.setAttribute('role', 'button'); el.tabIndex = 0;
    el.setAttribute('aria-label', cardLabel(card));
    if (where === 'hand') el.classList.add('in-hand');
    return el;
  }

  /** Outline what can be played, light the places the selected card can go, the lesson's anchors and the ask's spots. */
  mark() {
    const s = this.state;
    const playable = new Set(s.ask ? [] : s.actions.filter(a => a.card != null && !a.main).map(a => a.card));
    for (const el of $$('[data-card-id]', this.root)) {
      const id = el.dataset.cardId === '' ? null : +el.dataset.cardId;
      el.classList.toggle('can', playable.has(id));
      el.classList.toggle('sel', id != null && id === this.sel);
    }
    const targets = new Set();
    if (this.sel != null && !s.ask) for (const a of this.actionsFor(this.sel)) if (a.spot) targets.add(a.spot);
    for (const o of s.ask?.options || []) if (o.spot && o.enabled) targets.add(o.spot);
    for (const el of $$('[data-place]', this.root)) {
      el.classList.toggle('target', targets.has(el.dataset.place));
      el.classList.toggle('picked', !!s.ask && this.picks.includes(s.ask.options.find(o => o.spot === el.dataset.place)?.id));
    }
    const anchors = new Set(s.lesson?.anchors || []);
    this.root.classList.toggle('spotlight', anchors.size > 0 && s.lesson?.kind !== 'done');
    this.root.classList.toggle('asking', !!s.ask); this.root.classList.toggle('reading', this.sel != null && !s.ask);
    for (const el of $$('[data-place]', this.root)) el.classList.toggle('lit', anchors.has(el.dataset.place));
  }

  renderScore() {
    const s = this.state, goal = s.pointsToWin;
    const row = (seat, side) => h('div.seat', { class: side },
      h('span.who', null, side === 'you' ? t('table.you') : seat.name),
      h('span.pips', { 'data-place': `${side}:points`, role: 'img', 'aria-label': t('table.points', seat.points, goal) },
        Array.from({ length: Math.max(goal, seat.points) }, (_, i) => h('i', { class: i < seat.points ? 'on' : '' })), h('b', null, `${seat.points}/${goal}`)),
      h('span.meta', null, side === 'foe' ? t('table.hand_count', seat.handCount) : '', ' ', t('table.deck_count', seat.deckCount ?? seat.deck)));
    fill($('#score'), row(s.foe, 'foe'), h('div.turn', null, t('table.turn', s.turn), ' · ', s.yourTurn ? t('table.your_turn') : t('table.foe_turn')), row(s.you, 'you'));
  }

  renderMain() {
    const s = this.state, btn = $('#main');
    if (!s) return;
    let label, enabled = true, kind = 'primary';
    const main = s.actions.find(a => a.main);
    if (this.show.running) { label = t('table.go_on'); kind = 'quiet'; }
    else if (s.over) label = s.mode === 'match' ? t('table.result') : t('table.to_menu');
    else if (s.ask) { label = t('table.answer_first'); enabled = false; }
    else if (main) { label = main.label; if (s.window) kind = 'is-respond'; }
    else if (s.lesson?.canNext) label = t('lesson.next');
    else if (s.next === 'foe' || s.next === 'auto' || this.busy) { label = s.next === 'auto' ? t('table.resolving') : t('table.bot_moves'); enabled = false; kind = 'quiet'; }
    else { label = t('table.choose_card'); enabled = false; kind = 'quiet'; }
    btn.querySelector('.btn-label').textContent = label;
    btn.disabled = !enabled;
    // a long label (or a CJK one, which has no spaces to break at) gets a smaller size instead of a broken line
    const long = /[\u3040-\u9fff]/.test(label) ? label.length > 8 : label.length > 20;
    btn.className = `btn main ${kind}${long ? ' long' : ''}`;
    $('#banner-line').textContent = s.over ? s.over.title : s.window ? t('table.respond') : s.yourTurn ? t('table.your_turn') : t('table.foe_turn');
  }

  // ---- the reading panel (side on wide screens, a sheet on phones) ------------------------------------------
  wide() { return this.root.dataset.layout === 'wide'; }

  renderReader() {
    const box = $('#reader');
    const s = this.state;
    box.hidden = !!s.ask;
    const card = this.findCard(this.sel);
    if (this.wide()) {
      fill(box, card ? this.readerBody(card) : h('div.r-empty', null, h('p', null, t('table.read_hint')), this.pendingLine(), this.recent()));
    } else {
      fill(box, );
      if (isOpen('sheet')) { if (card) fill($('#sheet'), this.sheetBody(card)); else closeLayer('sheet'); }
    }
  }
  pendingLine() {
    const s = this.state;
    const n = new Set(s.actions.filter(a => a.card != null && !a.main).map(a => a.card)).size;
    return h('p.muted', null, n ? t('table.can_play', n) : '');
  }

  recent() {
    const log = (this.state?.log || []).slice(-6).reverse();
    return log.length ? h('div.r-recent', null, h('h3', null, t('table.log')), h('ol', null, log.map(l => h('li', null, l)))) : null;
  }

  readerBody(card) {
    const acts = this.state.ask ? [] : this.actionsFor(card.id);
    const extra = [...(card.attached || []).map(c => [c, t('card.attached_one')]), ...(card.under || []).map(c => [c, t('card.under_one')])];
    const pl = card.kind === 'vt' && card.pl != null ? h('p.r-pl', null, h('span.disc', null, String(card.pl)), ' ', t('card.pl'),
      card.printedPl != null && card.printedPl !== card.pl ? h('span.muted', null, ' ', t('card.printed', card.printedPl)) : null) : null;
    const rel = [card.strength && t('card.strong', card.strength), card.weakness && t('card.weak', card.weakness)].filter(Boolean).join(' · ');
    return h('div.r', null,
      h('div.r-pic', null, cardEl(card, { size: 'm', full: true })),
      h('div.r-body', null,
        h('h2.r-name', null, card.name || t('card.hidden')),
        h('p.r-type', null, card.type),
        pl, rel ? h('p.r-rel', null, rel) : null,
        card.text ? h('p.r-text', { lang: 'en' }, card.text) : null,
        card.textLocal ? h('p.r-local', null, card.textLocal) : null,
        card.explain ? h('div.r-explain', null, String(card.explain).split('\n').filter(Boolean).map(line => h('p', null, line))) : null,
        card.note ? h('p.r-note', null, card.note) : null,
        card.locked ? h('p.r-flag', null, icon('lock'), t('card.locked_help')) : null,
        (card.tokens || []).length ? h('ul.r-tokens', null, card.tokens.map(x => h('li', null, h('b', null, `${x.good === false ? '−' : '+'}${x.amount}`), ' ', x.name))) : null,
        extra.length ? h('div.r-extra', null, extra.map(([c, what]) => h('button.r-mini', { type: 'button', onclick: () => this.select(c.id) }, cardEl(c, { size: 'xs' }), h('span', null, h('small', null, what), h('b', null, c.name))))) : null,
        card.rarity || card.set ? h('p.r-set', null, [card.set, card.number, card.rarity].filter(Boolean).join(' · ')) : null),
      acts.length ? h('div.r-actions', null, acts.map((a, n) => this.actionButton(a, n))) : null);
  }
  sheetBody(card) {
    return h('div.sheet-in', null, h('button.btn.round.close', { type: 'button', 'aria-label': t('close'), onclick: () => this.deselect() }, h('img', { src: 'img/act/close.svg', alt: '' })), this.readerBody(card));
  }
  actionButton(a, n) {
    const play = ['play', 'place', 'evolve'].includes(a.kind);
    return h('button.act', { type: 'button', class: play ? 'is-play' : `is-${a.kind}`, onclick: () => this.act(a.i) },
      h('span.play-dot', null, play ? h('img', { src: 'img/act/play.svg', alt: '' }) : a.kind === 'ability' ? h('img', { src: 'img/act/ability.svg', alt: '' }) : h('img', { src: 'img/act/target.svg', alt: '' })),
      h('span.act-label', null, a.label), n < 9 ? h('kbd', { 'aria-hidden': 'true' }, String(n + 1)) : null);
  }

  select(id) {
    if (id == null) return this.deselect();
    this.sel = id;
    const card = this.findCard(id);
    if (!this.wide() && card) {
      const sheet = $('#sheet');
      fill(sheet, this.sheetBody(card));
      if (!isOpen('sheet')) { sheet.hidden = false; openLayer('sheet', () => { sheet.hidden = true; this.sel = null; this.mark(); }); }
      sheet.querySelector('.act, .close')?.focus({ preventScroll: true });
    }
    this.renderReader(); this.mark();
  }
  deselect() { this.sel = null; if (isOpen('sheet')) closeLayer('sheet'); this.renderReader(); this.mark(); }

  onBoardClick(e) {
    if (this.dragged) { this.dragged = false; return; }
    const s = this.state; if (!s) return;
    const place = e.target.closest('[data-place]')?.dataset.place;
    // a lit place: the selected card goes there, or the ask's option on that spot is chosen
    if (place && s.ask) {
      const opt = s.ask.options.find(o => o.spot === place && o.enabled);
      if (opt) return this.togglePick(opt.id);
    }
    if (place && this.sel != null) {
      const a = this.actionsFor(this.sel).find(x => x.spot === place);
      if (a && (!e.target.closest('[data-card-id]') || e.target.closest('.slot')?.dataset.place === place)) return this.act(a.i);
    }
    const cardNode = e.target.closest('[data-card-id]');
    if (cardNode && cardNode.dataset.cardId !== '') return this.select(+cardNode.dataset.cardId);
    if (place?.endsWith(':trash')) return this.openTrash(place.startsWith('you') ? 'you' : 'foe');
    if (this.sel != null) this.deselect();
  }

  // ---- drag and drop with a mouse, a shortcut for select + target ------------------------------------------
  dragStart(e) {
    if (e.pointerType !== 'mouse' || e.button !== 0 || this.state?.ask) return;
    const node = e.target.closest('[data-card-id].can'); if (!node) return;
    const id = +node.dataset.cardId;
    const acts = this.actionsFor(id).filter(a => a.spot);
    if (!acts.length) return;
    const x0 = e.clientX, y0 = e.clientY; let ghost = null;
    const move = ev => {
      if (!ghost && Math.hypot(ev.clientX - x0, ev.clientY - y0) < 8) return;
      if (!ghost) {
        this.sel = id; this.mark();
        ghost = node.cloneNode(true); ghost.classList.add('ghost-drag');
        const r = node.getBoundingClientRect(); ghost.style.setProperty('--gw', `${r.width}px`); ghost.style.width = `${r.width}px`; ghost.style.height = `${r.height}px`;
        $('#fx').append(ghost);
      }
      ghost.style.transform = `translate(${ev.clientX - 40}px, ${ev.clientY - 50}px) rotate(-4deg)`;
      for (const el of $$('.target', this.root)) el.classList.toggle('hover', el.contains(document.elementFromPoint(ev.clientX, ev.clientY)));
    };
    const up = ev => {
      removeEventListener('pointermove', move); removeEventListener('pointerup', up);
      if (!ghost) return;
      ghost.remove(); this.dragged = true; setTimeout(() => { this.dragged = false; }, 0);
      const over = document.elementFromPoint(ev.clientX, ev.clientY)?.closest('[data-place]')?.dataset.place;
      const a = acts.find(x => x.spot === over);
      if (a) this.act(a.i); else { this.select(id); }
    };
    addEventListener('pointermove', move); addEventListener('pointerup', up);
  }

  // ---- questions ------------------------------------------------------------------------------------------------
  renderAsk() {
    const s = this.state, box = $('#ask');
    if (!s.ask) { box.hidden = true; fill(box, ); return; }
    const ask = s.ask; box.hidden = false;
    const valid = this.picks.length >= ask.min && this.picks.length <= ask.max;
    const count = ask.max > 1 || ask.min !== ask.max ? h('p.ask-count', null, t('ask.chosen', this.picks.length, ask.max)) : null;
    const confirmBtn = valid ? h('button.btn.primary.ask-ok', { type: 'button', onclick: () => this.answer() }, t('ask.confirm')) :
      h('p.ask-need', null, ask.min - this.picks.length > 0 ? t('ask.need', ask.min - this.picks.length) : t('ask.too_many', ask.max));
    fill(box, 
      h('h2#ask-title', null, ask.title), ask.text ? h('p.ask-text', null, ask.text) : null, count,
      h('div.ask-opts', { role: 'group', 'aria-label': ask.title }, ask.options.map((o, n) => {
        const at = this.picks.indexOf(o.id);
        return h('button.opt', { type: 'button', class: `${at >= 0 ? 'on' : ''}${o.card ? ' has-card' : ''}`, disabled: !o.enabled, 'aria-pressed': at >= 0 ? 'true' : 'false',
          onclick: () => this.togglePick(o.id) },
          o.card ? cardEl(o.card, { size: 'm' }) : null,
          h('span.opt-label', null, o.label),
          at >= 0 ? h('span.order', { 'aria-label': ask.ordered ? t('ask.order', at + 1) : t('ask.picked') }, ask.ordered ? String(at + 1) : '✓') : null,
          n < 9 ? h('kbd', { 'aria-hidden': 'true' }, String(n + 1)) : null,
          o.card ? h('span.opt-read', { role: 'button', tabindex: '-1', 'aria-hidden': 'true', onclick: ev => { ev.stopPropagation(); this.readOption(o.card); } }, 'i') : null);
      })),
      h('div.ask-foot', null, confirmBtn));
    if (!box.contains(document.activeElement)) requestAnimationFrame(() => box.querySelector('.opt:not([disabled])')?.focus({ preventScroll: true }));
  }
  togglePick(id) {
    const ask = this.state.ask; if (!ask) return;
    const at = this.picks.indexOf(id);
    if (at >= 0) this.picks.splice(at, 1);
    else if (ask.max === 1) this.picks = [id];
    else if (this.picks.length < ask.max) this.picks.push(id);
    else return toast(t('ask.too_many', ask.max));
    this.renderAsk(); this.mark();
    $(`#ask .opt[aria-pressed="true"]`)?.focus({ preventScroll: true });
  }
  readOption(card) {
    const sheet = $('#sheet');
    fill(sheet, h('div.sheet-in', null, h('button.btn.round.close', { type: 'button', 'aria-label': t('close'), onclick: () => closeLayer('sheet') }, h('img', { src: 'img/act/close.svg', alt: '' })), this.readerBody(card)));
    sheet.hidden = false; openLayer('sheet', () => { sheet.hidden = true; });
  }
  answer() {
    const ask = this.state.ask; if (!ask) return;
    const picks = [...this.picks]; this.picks = [];
    this.call(() => this.app.engine.answer(ask.id, picks));
  }

  // ---- lessons --------------------------------------------------------------------------------------------------
  renderCoach() {
    const s = this.state, box = $('#coach'), L = s.lesson;
    box.hidden = !L;
    if (!L) return fill(box, );
    const lesson = this.app.lessonIndex(L.id);
    if (L.kind === 'done') this.app.lessonDone(L.id);
    const nav = [];
    const eng = this.app.engine;
    if (L.kind === 'done') {
      const nextL = L.nextLesson ? { id: L.nextLesson } : L.nextLesson === null ? null : this.app.info.lessons[lesson + 1];
      nav.push(nextL ? h('button.btn.primary', { type: 'button', onclick: () => this.app.startLesson(nextL.id) }, L.nextLabel || t('lesson.next_lesson')) : null,
        h('button.btn', { type: 'button', class: nextL ? 'quiet' : 'primary', onclick: () => this.app.startMatch() }, t('lesson.play_match')),
        h('button.btn.quiet', { type: 'button', onclick: () => this.leave() }, t('lesson.menu')));
    } else {
      if (L.canBack) nav.push(h('button.btn.quiet', { type: 'button', onclick: () => this.call(() => this.app.engine.lesson('back')) }, t('lesson.back')));
      if (L.canNext) nav.push(h('button.btn.primary', { type: 'button', onclick: () => this.call(() => this.app.engine.lesson('next')) }, t('lesson.next')));
      const failed = L.kind === 'failed' || L.failed;
      if (L.canRetry || L.kind === 'solve' || failed) nav.push(h('button.btn', { type: 'button', class: failed ? 'primary' : 'quiet',
        onclick: () => (L.canRetry !== undefined ? this.call(() => eng.lesson('retry')) : this.app.startLesson(L.id)) }, t('lesson.retry')));
      if (L.hint) nav.push(h('button.btn.quiet', { type: 'button', 'aria-expanded': String(this.hintOpen), onclick: () => { this.hintOpen = !this.hintOpen; this.renderCoach(); } }, t('lesson.hint')));
      else if (L.hintsLeft > 0) nav.push(h('button.btn.quiet', { type: 'button', onclick: () => { this.hintOpen = true; this.call(() => eng.lesson('hint')); } }, t('lesson.hint')));
    }
    fill(box, 
      h('p.c-step', null, h('span', null, t('lesson.step', L.step, L.steps)), h('span.c-bar', { role: 'img', 'aria-label': t('lesson.step', L.step, L.steps) }, Array.from({ length: L.steps }, (_, i) => h('i', { class: i < L.step ? 'on' : '' })))),
      h('h2', null, L.title), h('p.coach-text', null, L.text),
      L.hint && (this.hintOpen || L.failed || L.kind === 'failed') ? h('p.c-hint', null, L.hint) : null,
      L.kind === 'do' ? h('p.c-do', null, t('lesson.your_move')) : null,
      h('div.c-nav', null, nav, L.kind !== 'done' ? h('button.c-skip', { type: 'button', onclick: () => this.call(() => this.app.engine.lesson('skip')) }, t('lesson.skip')) : null));
  }

  // ---- drawers: last moves, a discard pile, the match menu ----------------------------------------------------
  openDrawer(title, body) {
    const d = $('#drawer');
    fill(d, h('div.drawer-in', null, h('div.drawer-head', null, h('h2#drawer-h', null, title),
      h('button.btn.round', { type: 'button', 'aria-label': t('close'), onclick: () => closeLayer('drawer') }, h('img', { src: 'img/act/close.svg', alt: '' }))), body));
    if (!isOpen('drawer')) { d.hidden = false; openLayer('drawer', () => { d.hidden = true; $('#log-btn').focus({ preventScroll: true }); }); }
    d.querySelector('button')?.focus({ preventScroll: true });
  }
  openLog() {
    const log = [...(this.state?.log || [])].reverse();
    this.openDrawer(t('table.log'), log.length ? h('ol.log', { reversed: true }, log.map(line => h('li', null, line))) : h('p.muted', null, t('table.log_empty')));
  }
  openTrash(side) {
    const seat = this.state[side];
    this.openDrawer(`${t('place.trash')} · ${side === 'you' ? t('table.you') : seat.name}`, seat.trash.length ?
      h('div.cards-grid', null, [...seat.trash].reverse().map(c => { const b = this.cardButton(c, 's'); b.addEventListener('click', () => { closeLayer('drawer'); this.select(c.id); }); return b; })) : h('p.muted', null, t('table.trash_empty')));
  }
  openMatchMenu() {
    const lesson = this.state?.mode === 'lesson';
    this.openDrawer(t('table.menu'), h('div.menu-list', null,
      h('button.btn.quiet', { type: 'button', onclick: () => { closeLayer('drawer'); this.app.openSettings(); } }, t('menu.settings')),
      h('button.btn.quiet', { type: 'button', onclick: () => { closeLayer('drawer'); this.askLeave(); } }, t(lesson ? 'table.leave_lesson' : 'table.leave')),
      !lesson && !this.state?.over ? h('button.btn.danger', { type: 'button', onclick: async () => { closeLayer('drawer');
        if (await confirmBox(t('concede.title'), t('concede.text'), t('concede.yes'), t('leave.no'))) this.call(() => this.app.engine.concede()); } }, t('table.concede')) : null));
  }

  showOver(s) {
    const box = $('#show');
    this.show.clear();
    box.hidden = false; box.className = `show over ${s.over.won ? 'won' : 'lost'}`;
    fill(box, h('div.over-card.panel', { role: 'dialog', 'aria-modal': 'true', 'aria-labelledby': 'over-h' },
      h('p.over-kicker', null, s.over.won ? t('over.kicker_won') : t('over.kicker_lost')),
      h('h2#over-h', null, s.over.title), h('p', null, s.over.reason),
      h('p.over-score', null, h('span', null, t('table.you')), h('b', null, `${s.you.points} : ${s.foe.points}`), h('span', null, s.foe.name)),
      h('div.over-nav', null,
        h('button.btn.primary', { type: 'button', onclick: () => { box.hidden = true; this.app.startMatch(true); } }, t('over.again')),
        h('button.btn.quiet', { type: 'button', onclick: () => { box.hidden = true; this.leave(); } }, t('over.menu')),
        h('button.btn.quiet', { type: 'button', onclick: () => { box.hidden = true; this.renderMain(); } }, t('over.look')))));
    box.querySelector('.btn.primary').focus({ preventScroll: true });
  }

  // ---- keyboard ---------------------------------------------------------------------------------------------------
  onKey(e) {
    if (this.root.hidden || document.querySelector('dialog[open]')) return;
    if (e.key === 'Escape') {
      if (this.show.running) { this.show.skipAll(); return e.preventDefault(); }
      if (isOpen('drawer')) return closeLayer('drawer');
      if (isOpen('sheet')) return this.deselect();
      if (this.sel != null) return this.deselect();
      return;
    }
    if (this.show.running && (e.key === ' ' || e.key === 'Enter') && !e.target.closest?.('button')) { e.preventDefault(); return this.show.skipOne(); }
    if (/^[1-9]$/.test(e.key) && !e.altKey && !e.ctrlKey && !e.metaKey) {
      const n = +e.key - 1;
      if (this.state?.ask) { const o = this.state.ask.options[n]; if (o?.enabled) this.togglePick(o.id); return; }
      const list = this.sel != null ? this.actionsFor(this.sel) : [];
      if (list[n]) this.act(list[n].i);
    }
  }

  // ---- announcements for screen readers ---------------------------------------------------------------------------
  announceNew(prev, s) {
    if (!prev) return;
    const old = prev.log || [], now = s.log || [];
    let k = 0; while (k < old.length && old[k] !== now[0]) k++;
    const fresh = now.slice(Math.max(0, old.length - k));
    if (fresh.length && fresh.length < 8) announce(fresh.join(' '));
  }

  // ---- sizes: every zone fits its cards; the hand overlaps before it scrolls ----------------------------------
  queueLayout() { if (!this.layoutQueued) { this.layoutQueued = true; requestAnimationFrame(() => { this.layoutQueued = false; this.layout(); }); } }
  layout() {
    if (this.root.hidden || !this.state) return;
    const W = innerWidth, H = innerHeight;
    // larger text needs more room before the side panel fits beside the board
    const ts = Math.min(1.5, (+settings.text || 100) / 100);
    const mode = W >= 1000 * ts && H >= 600 * ts ? 'wide' : W < H ? 'tall' : 'short';
    if (this.root.dataset.layout !== mode) {
      const was = this.root.dataset.layout; this.root.dataset.layout = mode;
      if (was) { if (mode === 'wide' && isOpen('sheet')) closeLayer('sheet'); this.renderReader(); }
    }
    const fit = (zone, cols, rows = 1, gap = 8) => {
      const W = zone.clientWidth, H = zone.clientHeight;
      if (!W || !H) return;
      const w = Math.max(26, Math.floor(Math.min((W - gap * (cols - 1)) / cols, ((H - gap * (rows - 1)) / rows) * 0.716)));
      zone.style.setProperty('--w', `${w}px`);
      zone.classList.toggle('tiny', w < 56);
      for (const c of $$('.card', zone)) c.className = c.className.replace(/\bs-(xs|s|m|l)\b/, `s-${SIZE(w)}`);
      return w;
    };
    // a short phone with the coach open drops the World and the bot's piles so the own cards stay large
    this.root.classList.toggle('cramped', mode === 'tall' && H < 700 && !!this.state.lesson);
    const z = this.zones;
    fit(z.fbk, 4); fit(z.ybk, 4); const wa = fit(z.fa, 1); fit(z.ya, 1); const ww = fit(z.wo, 1);
    if (mode === 'wide' && wa && ww > wa * .9) z.wo.style.setProperty('--w', `${Math.round(wa * .9)}px`);
    fit(z.fr, 4, 1); fit(z.yr, 4, 1);
    if (mode === 'wide') { fit(z.fr, 2, 2); fit(z.yr, 2, 2); }
    if (mode === 'tall') { fit(z.yr, 2, 2); fit(z.fr, 4, 1, 4); fit(z.fbk, 4, 1, 5); fit(z.ybk, 4, 1, 5); }
    const hand = z.hand, n = Math.max(1, (this.state.you.hand || []).length);
    const HH = hand.clientHeight, HW = hand.clientWidth - 10;
    const w = Math.floor(Math.min(HH * 0.716 - 6, mode === 'wide' ? 210 : 190));
    let overlap = 0;
    if (n * w + (n - 1) * 8 > HW) overlap = Math.min(w * 0.55, (n * w - HW) / (n - 1) + 2);
    hand.style.setProperty('--w', `${w}px`);
    hand.style.setProperty('--overlap', `${overlap > 0 ? -overlap : 8}px`);
    hand.classList.toggle('scrolls', n * w - (n - 1) * overlap > HW + 2);
    for (const c of $$('.card', hand)) c.className = c.className.replace(/\bs-(xs|s|m|l)\b/, `s-${SIZE(w)}`);
  }

  /** Where every card and place is now, for the moves show.js animates after the next render. */
  snapshot() {
    const snap = { cards: new Map(), places: new Map() };
    if (this.root.hidden) return snap;
    for (const el of $$('[data-card-id]', this.board)) if (el.dataset.cardId !== '') snap.cards.set(+el.dataset.cardId, el.getBoundingClientRect());
    for (const el of $$('[data-place]', this.root)) snap.places.set(el.dataset.place, el.getBoundingClientRect());
    return snap;
  }
}

export { sleep, store, settings };
