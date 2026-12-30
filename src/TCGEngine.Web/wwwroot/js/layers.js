// Layers above a screen (dialogs, sheets, drawers) and the phone's back button: back closes the topmost
// layer; with none open during a match it asks before leaving.
import { $, t } from './util.js';

const stack = [];
let skipPops = 0, guard = null;

export function openLayer(name, close) {
  stack.push({ name, close });
  history.pushState({ layer: stack.length }, '');
}
export function isOpen(name) { return stack.some(l => l.name === name); }
export function topLayer() { return stack[stack.length - 1]?.name || null; }

/** Close a layer from the page itself (button, Escape): drop its history entry too. */
export function closeLayer(name) {
  let i = stack.length - 1;
  while (i >= 0 && stack[i].name !== name) i--;
  if (i < 0) return false;
  const [layer] = stack.splice(i, 1);
  layer.close();
  skipPops++; history.back();
  return true;
}
export function closeTop() { const top = topLayer(); return top ? closeLayer(top) : false; }

addEventListener('popstate', () => {
  if (skipPops) { skipPops--; return; }
  const top = stack.pop();
  if (top) { top.close(); return; }
  if (guard) { history.pushState({ guard: 1 }, ''); guard(); }
});

/** While a match runs, back with nothing open calls fn (which asks before leaving). */
export function setGuard(fn) {
  if (fn && !guard) history.pushState({ guard: 1 }, '');
  guard = fn;
}

/** A <dialog> as a layer: Escape and back close it, focus returns to whoever opened it. */
export function showDialog(dlg, onClose) {
  const opener = document.activeElement;
  return new Promise(resolve => {
    const done = value => {
      dlg.removeEventListener('close', onDlgClose); dlg.removeEventListener('cancel', onCancel);
      if (dlg.open) dlg.close();
      onClose?.(value);
      opener?.focus?.({ preventScroll: true });
      resolve(value);
    };
    const onDlgClose = () => { const v = dlg.returnValue; closeLayerQuiet(); done(v); };
    const onCancel = e => { e.preventDefault(); dlg.returnValue = 'cancel'; dlg.close(); };
    const closeLayerQuiet = () => { const i = stack.findIndex(l => l.dlg === dlg); if (i >= 0) { stack.splice(i, 1); skipPops++; history.back(); } };
    dlg.returnValue = '';
    dlg.addEventListener('close', onDlgClose); dlg.addEventListener('cancel', onCancel);
    stack.push({ name: dlg.id, dlg, close: () => { dlg.returnValue = 'cancel'; dlg.removeEventListener('close', onDlgClose); dlg.close(); done('cancel'); } });
    history.pushState({ layer: stack.length }, '');
    dlg.showModal();
  });
}

export async function confirmBox(title, text, yes, no) {
  $('#confirm-h').textContent = title; $('#confirm-text').textContent = text;
  $('#confirm-yes').textContent = yes; $('#confirm-no').textContent = no;
  return (await showDialog($('#confirm'))) === 'yes';
}

export async function failureBox(text) {
  $('#failure-text').textContent = text;
  return showDialog($('#failure'));
}

let toastTimer = 0;
export function toast(text, ms = 3200) {
  const el = $('#toast');
  el.textContent = text; el.hidden = false; el.classList.remove('out');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { el.classList.add('out'); setTimeout(() => { el.hidden = true; }, 300); }, ms);
}

export function announce(text) {
  const live = $('#live');
  live.textContent = '';
  setTimeout(() => { live.textContent = text; }, 30);
}

export const loadError = err => err?.code === 'unsupported' ? t('fail.unsupported') : t('fail.load', err?.message || String(err || ''));
