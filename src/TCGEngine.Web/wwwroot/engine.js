// The page's one door to the game core. See the contract in the project's web notes: every call returns a State, a refused
// call returns the unchanged state with `refused`, and nothing moves by itself: the page calls step() when its show is over.
const SIMD = new Uint8Array([0, 97, 115, 109, 1, 0, 0, 0, 1, 5, 1, 96, 0, 1, 123, 3, 2, 1, 0, 10, 10, 1, 8, 0, 65, 0, 253, 15, 253, 98, 11]);
const EXCEPTIONS = new Uint8Array([0, 97, 115, 109, 1, 0, 0, 0, 1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 8, 1, 6, 0, 6, 64, 25, 11, 11]);

function unsupported(message) { return { code: 'unsupported', message }; }

export class Engine {
  constructor({ onProgress } = {}) {
    this.onProgress = onProgress || (() => {});
    this.worker = null;
    this.seq = 0;
    this.pending = new Map();
    this.info = null;
    this.lastSave = null;
  }

  _call(op, ...args) {
    return new Promise((resolve, reject) => {
      const id = ++this.seq;
      this.pending.set(id, { resolve, reject });
      this.worker.postMessage({ id, op, args });
    });
  }

  async _json(op, ...args) {
    const text = await this._call(op, ...args);
    if (text === 'null') return null;
    const value = JSON.parse(text);
    if (value && typeof value === 'object' && value.error !== undefined && value.code !== undefined && value.n === undefined) throw { code: value.code, message: value.error };
    return value;
  }

  async boot({ locale = 'en' } = {}) {
    if (typeof WebAssembly !== 'object' || typeof Worker !== 'function') throw unsupported('WebAssembly or workers are missing');
    if (!WebAssembly.validate(SIMD)) throw unsupported('WebAssembly SIMD is missing');
    if (!WebAssembly.validate(EXCEPTIONS)) throw unsupported('WebAssembly exceptions are missing');
    this.worker = new Worker(new URL('./worker.js', import.meta.url), { type: 'module' });
    this.worker.onmessage = ({ data }) => {
      if (data.progress !== undefined) { this.onProgress(data.progress); return; }
      const call = this.pending.get(data.id);
      if (!call) return;
      this.pending.delete(data.id);
      if (data.save) this.lastSave = data.save;
      data.ok ? call.resolve(data.result) : call.reject({ code: 'load', message: data.error });
    };
    this.worker.onerror = (e) => {
      for (const call of this.pending.values()) call.reject({ code: 'load', message: String(e.message || e) });
      this.pending.clear();
    };
    try {
      this.info = await this._json('boot', locale);
    } catch (e) {
      throw e && e.code ? e : { code: 'load', message: String((e && e.message) || e) };
    }
    return this.info;
  }

  /** A seed from the browser's secure random source (a safe integer). */
  static seed() {
    const a = new Uint32Array(2);
    crypto.getRandomValues(a);
    return (a[0] >>> 0) * 2097152 + (a[1] >>> 11);
  }

  async start(options) {
    const request = { ...options };
    if (request.mode !== 'lesson' && (request.seed === undefined || request.seed === null)) request.seed = Engine.seed();
    return this._json('start', JSON.stringify(request));
  }
  act(index) { return this._json('act', index); }
  answer(askId, options) { return this._json('answer', String(askId), JSON.stringify(options)); }
  step() { return this._json('step'); }
  lesson(what) { return this._json('lesson', what); }
  concede() { return this._json('concede'); }
  async setLocale(locale) { return this._json('setLocale', locale); }
  /** The text to keep in localStorage: the worker saves after every move that changed the game. Null before a game starts. */
  save() { return this.lastSave; }
  async restore(text) { return this._json('restore', text); }
  card(definitionId) { return this._json('card', definitionId); }
}
