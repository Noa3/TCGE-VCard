// The drawn card face. Cards are the calmest, most readable thing on the table: a plain frame in the element's
// light, the Power Level in a round disc, the element as a shape and a word, never as a colour alone.
import { h, icon, t, settings } from './util.js';

const ELEMENTS = ['water', 'fire', 'grass', 'electric', 'platinum', 'chaos', 'divine', 'neutral'];
export const elementKey = card => {
  const e = String(card?.element || '').toLowerCase();
  return ELEMENTS.includes(e) ? e : card?.kind === 'support' ? 'support' : card?.kind === 'mascot' ? 'mascot' : card?.kind === 'world' ? 'world' : 'neutral';
};
const PICTURE_HOSTS = ['https://cdn.gamersupps.gg/', 'https://gamersupps.s3.us-east-2.amazonaws.com/'];
export const pictureAllowed = card => settings.pictures === 'on' && typeof card?.art === 'string' && PICTURE_HOSTS.some(p => card.art.startsWith(p));

/** The element as a word in the page's language (the catalogue's name when it is not one of the eight). */
export const elementWord = card => { const k = elementKey(card); const w = t(`el.${k}`); return w === `el.${k}` ? (card.element || '') : w; };

/** The words a screen reader says for a card. */
export function cardLabel(card) {
  if (!card) return t('card.empty');
  if (card.kind === 'hidden') return t('card.hidden');
  const bits = [card.name, card.type];
  if (card.kind === 'vt' && card.pl != null) bits.push(t('card.pl_long', card.pl));
  if (card.locked) bits.push(t('card.locked'));
  for (const tok of card.tokens || []) bits.push(`${tok.name} ${tok.amount}`);
  if (card.attached?.length) bits.push(t('card.attached', card.attached.length));
  if (card.under?.length) bits.push(t('card.under', card.under.length));
  return bits.filter(Boolean).join(', ');
}

/**
 * A card element. opts.size: 'xs' | 's' | 'm' | 'l' (how much of the face is written out),
 * opts.full: the publisher's whole picture instead of the drawn frame (reading panel).
 */
export function cardEl(card, opts = {}) {
  const size = opts.size || 'm';
  if (!card || card.kind === 'hidden') {
    return h('div.card.back', { 'data-card-id': card?.id ?? '', role: 'img', 'aria-label': t('card.hidden'), class: `s-${size}` },
      h('span.back-star', null, icon('star', 'i back-i')));
  }
  const el = elementKey(card);
  const pl = card.kind === 'vt' ? card.pl ?? null : null, printed = card.printedPl ?? pl;
  const plClass = pl != null && printed != null && pl !== printed ? (pl > printed ? 'up' : 'down') : '';
  const node = h('div.card', { class: `k-${card.kind} el-${el} s-${size}${card.locked ? ' locked' : ''}${opts.full ? ' full' : ''}`, 'data-card-id': card.id ?? '' },
    h('div.c-art', null, h('span.c-spark', null, icon(card.kind === 'vt' ? 'star' : el))),
    h('div.c-top', null,
      pl != null ? h('span.c-pl', { class: plClass, title: t('card.pl_long', pl) }, String(pl)) : null,
      h('span.c-name', null, card.name)),
    h('div.c-el', null, icon(el), h('span', null, card.kind === 'vt' ? elementWord(card) : t(`kind.${card.kind}`))),
    size === 'l' || size === 'm' ? h('div.c-type', null, card.type) : null,
    size === 'l' && card.text ? h('div.c-text', null, card.text) : null,
    badges(card));
  if (pictureAllowed(card)) {
    const img = h('img.c-pic', { src: card.art, alt: '', loading: 'lazy', decoding: 'async', referrerpolicy: 'no-referrer', draggable: 'false' });
    img.addEventListener('load', () => node.classList.add('pic'));
    img.addEventListener('error', () => img.remove());
    node.querySelector('.c-art').append(img);
  }
  return node;
}

function badges(card) {
  const list = [];
  if (card.locked) list.push(h('span.badge.lock', null, icon('lock'), h('span', null, t('card.locked'))));
  for (const tok of card.tokens || [])
    list.push(h('span.badge.tok', { class: tok.good === true ? 'good' : tok.good === false ? 'bad' : '' }, h('b', null, `${tok.good === false ? '−' : '+'}${tok.amount}`), h('span', null, tok.name)));
  if (card.attached?.length) list.push(h('span.badge.att', null, icon('support'), h('b', null, String(card.attached.length))));
  if (card.under?.length) list.push(h('span.badge.under', null, h('b', null, `▾${card.under.length}`)));
  return list.length ? h('div.c-badges', null, list) : null;
}

/** Status of a spot (Burn, Fracture...) as chips with a shape, shown beside the card. */
export function statusEl(status) {
  if (!status?.length) return null;
  return h('div.status', null, status.map(s => h('span.chip', { class: `st-${s.id}` }, icon(s.id === 'burn' ? 'flame-ring' : 'crack'), h('span', null, s.amount > 1 ? `${s.name} ${s.amount}` : s.name))));
}
