// Start of the page: the menu is usable at once while the runtime loads in its worker; a button that needs it
// shows the real progress and goes on by itself when it is ready.
import { $, fill, $$, h, icon, t, loadTexts, pickLocale, locale, applyTexts, store, settings, saveSettings, applySettings } from './util.js';
import { Table } from './table.js';
import { showDialog, failureBox, toast, loadError } from './layers.js';

// What a browser needs for the runtime: WebAssembly with SIMD and with exception handling (tiny probe modules).
const SIMD = new Uint8Array([0, 97, 115, 109, 1, 0, 0, 0, 1, 5, 1, 96, 0, 1, 123, 3, 2, 1, 0, 10, 10, 1, 8, 0, 65, 0, 253, 15, 253, 98, 11]);
const EH = new Uint8Array([0, 97, 115, 109, 1, 0, 0, 0, 1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 8, 1, 6, 0, 6, 64, 25, 11, 11]);
const supported = () => { try { return typeof WebAssembly === 'object' && WebAssembly.validate(SIMD) && WebAssembly.validate(EH) && typeof Worker === 'function'; } catch { return false; } };

// The four starter decks as the menu shows them before the runtime has told their names.
const DECKS = [
  { el: 'water', pic: 'img/deck-water.webp' }, { el: 'fire', pic: 'img/deck-fire.webp' },
  { el: 'grass', pic: 'img/deck-grass.webp' }, { el: 'divine', pic: 'img/deck-divine.webp' },
];
const FORMATS = [1, 3, 5];
const LEVELS = ['easy', 'normal', 'hard'];

class App {
  constructor() {
    this.info = null; this.progress = 0; this.pending = null; this.engine = null;
    this.table = new Table(this);
  }

  async init() {
    applySettings();
    await loadTexts(pickLocale(settings.locale)).catch(() => {});
    $('#lang-select').value = locale();
    if (!supported()) return this.sorry();
    this.bindMenu();
    this.renderMenu();
    this.bindSettings();
    this.boot();
  }

  sorry() {
    for (const s of $$('.screen')) s.hidden = s.id !== 'unsupported';
    document.body.classList.add('sorry-page');
  }

  // ---- the runtime ----------------------------------------------------------------------------------------------
  boot() {
    this.progress = 0; this.setProgress(0);
    this.ready = import('../engine.js').then(({ Engine }) => {
      this.engine = new Engine({ onProgress: f => this.setProgress(f) });
      return this.engine.boot({ locale: locale() });
    }).then(info => {
      this.info = info; this.setProgress(1); document.body.classList.add('ready');
      this.renderMenu();
      return true;
    }, async err => {
      if (err?.code === 'unsupported') { this.sorry(); return false; }
      document.body.classList.add('load-failed');
      this.pending = null; this.renderMenu();
      const choice = await failureBox(loadError(err));
      document.body.classList.remove('load-failed');
      if (choice === 'retry') { this.boot(); return this.ready; }
      return false;
    });
    this.ready.then(ok => {
      if (!ok) return;
      if (sessionStorage.getItem('tcge-vcard.view') === 'table' && store.get('match')) this.continueMatch();
      else if (this.pending) { const p = this.pending; this.pending = null; p(); }
    });
  }
  setProgress(f) {
    this.progress = f;
    for (const b of $$('.btn.progress')) b.style.setProperty('--p', String(f));
    const waiting = f < 1;
    document.body.classList.toggle('loading', waiting);
    const pct = `${Math.round(f * 100)} %`;
    $('#start-sub').textContent = waiting && this.pending ? t('menu.loading', pct) : '';
    $('#continue-sub').textContent = waiting && this.pending ? t('menu.loading', pct) : this.continueLine();
    for (const b of $$('.lesson-tile .sub-load')) b.textContent = waiting && this.pending === b.closest('.lesson-tile')._go ? t('menu.loading', pct) : '';
  }
  /** Runs fn now, or as soon as the runtime is there (the button shows the progress meanwhile). */
  whenReady(fn) {
    if (this.info) return fn();
    this.pending = fn; this.setProgress(this.progress);
  }

  // ---- menu ------------------------------------------------------------------------------------------------------
  bindMenu() {
    $('#start').addEventListener('click', () => this.whenReady(() => this.startMatch()));
    $('#continue').addEventListener('click', () => this.whenReady(() => this.continueMatch()));
    $('#open-settings').addEventListener('click', () => this.openSettings());
    $('#open-credits').addEventListener('click', () => showDialog($('#credits')));
    $('#lang-select').addEventListener('change', e => this.switchLocale(e.target.value));
  }

  renderMenu() {
    const info = this.info;
    const tiles = DECKS.map((d, i) => {
      const deck = info?.decks?.find(x => x.elements?.some(e => e.toLowerCase() === d.el)) || info?.decks?.[i];
      const id = deck?.id || d.el;
      const on = (settings.deck || DECKS[0].el) === d.el;
      return h('button.deck', { type: 'button', role: 'radio', 'aria-checked': String(on), class: on ? 'on' : '', 'data-el': d.el, 'data-id': id,
        onclick: () => { settings.deck = d.el; saveSettings(); this.renderMenu(); $(`.deck[data-el="${d.el}"]`)?.focus(); } },
        h('img', { src: d.pic, alt: '', width: '480', height: '300', loading: 'eager' }),
        h('span.deck-el', { class: `el-${d.el}` }, icon(d.el), h('span', null, t(`el.${d.el}`))),
        h('span.deck-name', null, deck?.name || t(`deck.${d.el}.name`)),
        h('span.deck-line', null, t(`deck.${d.el}.line`)));
    });
    fill($('#deck-tiles'), ...tiles);
    $('#deck-tiles').setAttribute('role', 'radiogroup');
    $('#deck-tiles').setAttribute('aria-label', t('menu.deck'));

    const seg = (box, values, current, label, set) => {
      const legend = box.querySelector('legend');
      fill(box, legend, h('div.seg-row', { role: 'radiogroup', 'aria-label': legend.textContent }, values.map(v => h('button.seg-btn', { type: 'button', role: 'radio',
        'aria-checked': String(v === current), class: v === current ? 'on' : '', onclick: () => { set(v); saveSettings(); this.renderMenu(); box.querySelector('.on')?.focus(); } }, label(v)))));
    };
    seg($('#format-seg'), FORMATS, +(settings.format || 3), v => h('span', null, h('b', null, String(v)), ' ', t(v === 1 ? 'menu.point' : 'menu.points')), v => { settings.format = v; });
    seg($('#level-seg'), LEVELS, settings.level || 'normal', v => {
      const i = LEVELS.indexOf(v); return info?.levels?.[i]?.name || t(`level.${v}`);
    }, v => { settings.level = v; });

    const done = store.get('lessons', {});
    const lessons = (info?.lessons?.length ? info.lessons : [0, 1, 2].map(i => ({ id: `lesson-${i + 1}` }))).slice(0, 3);
    fill($('#lesson-tiles'), ...lessons.map((l, i) => {
      const isDone = !!done[l.id];
      const go = () => this.startLesson(l.id);
      const li = h('li.lesson-tile', { class: isDone ? 'done' : '' },
        h('button.lesson', { type: 'button', onclick: () => this.whenReady(go) },
          h('img', { src: `img/lesson-${i + 1}.webp`, alt: '', width: '480', height: '210' }),
          h('span.l-num', null, String(i + 1)),
          h('span.l-title', null, l.title || t(`lesson.${i + 1}.title`)),
          h('span.l-text', null, t(`lesson.${i + 1}.text`)),
          h('span.l-state', { class: isDone ? 'ok' : '' }, isDone ? t('menu.lesson_done') : t('menu.lesson_new')),
          h('span.sub-load', { 'aria-live': 'polite' }), h('span.bar', { 'aria-hidden': 'true' })));
      li._go = go;
      return li;
    }));
    const n = lessons.filter(l => done[l.id]).length;
    $('#learn-h').textContent = `${t('menu.learn')} · ${t('menu.lessons_done', n, lessons.length)}`;
    $$('.lesson').forEach(b => b.classList.add('progress'));

    const saved = store.get('match');
    $('#continue-box').hidden = !saved;
    $('#continue-sub').textContent = this.continueLine();
    this.setProgress(this.progress);
  }
  continueLine() {
    const m = store.get('match');
    return m ? t('menu.continue_line', t(`el.${m.deck || 'water'}`), m.you ?? 0, m.foe ?? 0) : '';
  }

  showMenu() {
    $('#table').hidden = true; $('#menu').hidden = false; document.body.classList.remove('playing');
    this.renderMenu();
    $('#start').focus({ preventScroll: true });
  }

  async switchLocale(l) {
    settings.locale = l; saveSettings();
    await loadTexts(l);
    if (this.info) {
      const res = await this.engine.setLocale(l).catch(() => null);
      if (res?.decks) this.info = res;
      else if (res && this.table.state) this.table.handle(res);
    }
    this.renderMenu();
  }

  // ---- matches and lessons -------------------------------------------------------------------------------------
  async startMatch(again) {
    const info = this.info;
    const d = DECKS.findIndex(x => x.el === (settings.deck || 'water'));
    const deck = info.decks.find(x => x.elements?.some(e => e.toLowerCase() === DECKS[d].el))?.id || info.decks[d]?.id || info.decks[0].id;
    const points = +(settings.format || 3);
    const format = info.formats.find(f => f.points === points)?.id || info.formats[0].id;
    const level = info.levels[LEVELS.indexOf(settings.level || 'normal')]?.id || info.levels[0]?.id;
    this.matchMeta = { deck: DECKS[d].el };
    try {
      const state = await this.engine.start({ mode: 'match', deck, format, level, seed: (Math.random() * 2 ** 31) >>> 0 });
      this.table.enter(state);
    } catch (err) { this.lost(err); }
    if (again) toast(t('over.again_toast'));
  }
  async startLesson(id) {
    try { this.table.enter(await this.engine.start({ mode: 'lesson', lesson: id })); } catch (err) { this.lost(err); }
  }
  async continueMatch() {
    const saved = store.get('match');
    if (!saved) return;
    this.matchMeta = { deck: saved.deck };
    let state = null;
    try { state = await this.engine.restore(saved.text); } catch (err) { return this.lost(err); }
    if (!state) { store.drop('match'); sessionStorage.removeItem('tcge-vcard.view'); this.renderMenu(); return toast(t('menu.save_gone'), 5000); }
    this.table.enter(state);
  }
  lessonIndex(id) { return Math.max(0, this.info?.lessons?.findIndex(l => l.id === id) ?? 0); }
  lessonDone(id) { const done = store.get('lessons', {}); if (!done[id]) { done[id] = true; store.set('lessons', done); } }

  /** After every state: a running match is kept on this device, so a reload or a dropped tab goes on. */
  persist(state) {
    if (state.mode !== 'match') return;
    if (state.over) { store.drop('match'); return; }
    let text; try { text = this.engine.save(); } catch { return; }
    if (text) store.set('match', { text, deck: this.matchMeta?.deck, you: state.you.points, foe: state.foe.points, at: Date.now() });
  }

  /** The worker died or a call failed: say so plainly, then start the runtime again and continue from the save. */
  async lost(err) {
    console.warn('engine call failed', err);
    const choice = await failureBox(t('fail.worker'));
    try { this.engine?.dispose?.(); } catch { /* already gone */ }
    this.info = null; this.boot();
    const ok = await this.ready;
    if (!ok) return;
    if (choice === 'retry' && store.get('match') && this.table.state?.mode !== 'lesson') return this.continueMatch();
    if (!$('#table').hidden) this.table.leave();
  }

  // ---- settings -----------------------------------------------------------------------------------------------
  bindSettings() {
    const dlg = $('#settings');
    dlg.addEventListener('change', e => {
      const { name, value } = e.target;
      if (!(name in settings)) return;
      settings[name] = value; saveSettings();
      if (this.table.state && !$('#table').hidden) { this.table.render(); }
      if (name === 'pictures') this.renderMenu();
    });
  }
  openSettings() {
    for (const input of $$('#settings input[type=radio]')) input.checked = String(settings[input.name]) === input.value;
    showDialog($('#settings'));
  }
}

const app = new App();
window.addEventListener('error', e => console.error('page error', e.message));
app.init();
export { app, applyTexts };
