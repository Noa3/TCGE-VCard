// Small helpers shared by every screen: element building, texts, settings on this device.

export const $ = (sel, root = document) => root.querySelector(sel);
export const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];

/** h('button.btn.primary', {type: 'button', onclick}, 'text', child) */
export function h(tag, props, ...kids) {
  const [head, ...classes] = tag.split('.');
  const [name, id] = head.split('#');
  const el = document.createElement(name || 'div');
  if (id) el.id = id;
  if (classes.length) el.className = classes.join(' ');
  if (props) for (const [k, v] of Object.entries(props)) {
    if (v == null || v === false) continue;
    if (k.startsWith('on')) el.addEventListener(k.slice(2), v);
    else if (k === 'dataset') Object.assign(el.dataset, v);
    else if (k === 'class') el.className += (el.className ? ' ' : '') + v;
    else if (k === 'text') el.textContent = v;
    else el.setAttribute(k, v === true ? '' : v);
  }
  for (const kid of kids.flat()) if (kid != null && kid !== false) el.append(kid instanceof Node ? kid : document.createTextNode(String(kid)));
  return el;
}

/** replaceChildren without the text "null" for a missing part. */
export function fill(el, ...kids) {
  el.replaceChildren(...kids.flat().filter(k => k != null && k !== false));
  return el;
}

const SVG = 'http://www.w3.org/2000/svg';
/** An icon of img/elements.svg, drawn in the text colour. */
export function icon(id, cls = 'i') {
  const svg = document.createElementNS(SVG, 'svg');
  svg.setAttribute('class', cls); svg.setAttribute('aria-hidden', 'true'); svg.setAttribute('focusable', 'false');
  const use = document.createElementNS(SVG, 'use'); use.setAttribute('href', `img/elements.svg#${id}`);
  svg.append(use); return svg;
}

export const sleep = ms => new Promise(r => setTimeout(r, ms));

// ---- texts ----------------------------------------------------------------------------------------------------
export const LOCALES = ['en', 'de', 'es', 'ja', 'zh_CN'];
const HTML_LANG = { en: 'en', de: 'de', es: 'es', ja: 'ja', zh_CN: 'zh-Hans' };
let texts = {}, fallback = {}, current = 'en';

export function pickLocale(saved) {
  if (saved && LOCALES.includes(saved)) return saved;
  for (const l of navigator.languages || [navigator.language || 'en']) {
    const low = String(l).toLowerCase();
    if (low.startsWith('zh')) return 'zh_CN';
    const two = low.slice(0, 2);
    if (LOCALES.includes(two)) return two;
  }
  return 'en';
}

export async function loadTexts(locale) {
  const get = async l => (await fetch(`texts/${l}.json`)).json();
  if (!Object.keys(fallback).length) fallback = await get('en');
  texts = locale === 'en' ? fallback : await get(locale).catch(() => fallback);
  current = locale;
  document.documentElement.lang = HTML_LANG[locale] || 'en';
  applyTexts(document);
}
export const locale = () => current;

/** t('key', a, b) fills {0}, {1}. A missing key falls back to English, then to the key itself. */
export function t(key, ...args) {
  const s = texts[key] ?? fallback[key] ?? key;
  return args.length ? s.replace(/\{(\d)\}/g, (_, i) => args[+i] ?? '') : s;
}

export function applyTexts(root) {
  for (const el of root.querySelectorAll('[data-t]')) el.textContent = t(el.dataset.t);
  for (const el of root.querySelectorAll('[data-t-aria]')) el.setAttribute('aria-label', t(el.dataset.tAria));
}

// ---- this device's memory ---------------------------------------------------------------------------------------
const KEY = 'tcge-vcard.';
export const store = {
  get(name, dflt = null) { try { const v = localStorage.getItem(KEY + name); return v == null ? dflt : JSON.parse(v); } catch { return dflt; } },
  set(name, value) { try { localStorage.setItem(KEY + name, JSON.stringify(value)); return true; } catch { return false; } },
  drop(name) { try { localStorage.removeItem(KEY + name); } catch { /* private mode */ } },
};

export const DEFAULTS = { pictures: 'off', speed: 'normal', motion: 'auto', text: '100', locale: null, deck: null, format: null, level: null };
export const settings = { ...DEFAULTS, ...store.get('settings', {}) };
export function saveSettings() { store.set('settings', settings); applySettings(); }

export function applySettings() {
  const root = document.documentElement;
  root.dataset.text = settings.text;
  root.classList.toggle('calm-motion', reducedMotion());
}
export function reducedMotion() {
  return settings.motion === 'reduce' || matchMedia('(prefers-reduced-motion: reduce)').matches;
}
/** Seconds a show of the bot's move stays, by the speed setting. */
export function showTime() { return { calm: 2600, normal: 1800, fast: 950 }[settings.speed] || 1800; }
