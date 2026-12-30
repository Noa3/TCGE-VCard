// The worker holds the .NET runtime, so the page never stands still while the bot thinks.
// Messages in: { id, op, args }; out: { id, ok, result } | { id, ok: false, error } and { progress } while loading.
import { dotnet } from './_framework/dotnet.js';

let exports = null;

async function boot(locale, seed) {
  let loaded = 0;
  const runtime = await dotnet
    .withConfig({ disableIntegrityCheck: true })
    .withResourceLoader((type, name, uri, integrity, behavior) => {
      // Count what is fetched; the total is known once the boot configuration is read.
      loaded++;
      postMessage({ progress: Math.min(0.95, loaded / 45) });
      return uri;
    })
    .create();
  exports = (await runtime.getAssemblyExports('TCGEngine.Web.dll')).TCGEngine.Web.WebExports;
  postMessage({ progress: 1 });
  return exports.Boot(locale);
}
let runtime_total = 0;

const MUTATING = new Set(['start', 'act', 'answer', 'step', 'lesson', 'concede', 'restore']);
const handlers = {
  boot: ([locale]) => boot(locale),
  setLocale: ([locale]) => exports.SetLocale(locale),
  start: ([request]) => exports.Start(request),
  act: ([index]) => exports.Act(index),
  answer: ([askId, options]) => exports.Answer(askId, options),
  step: () => exports.Step(),
  lesson: ([what]) => exports.Lesson(what),
  concede: () => exports.Concede(),
  save: () => exports.Save(),
  restore: ([text]) => exports.Restore(text),
  card: ([def]) => exports.Card(def),
};

self.onmessage = async ({ data }) => {
  const { id, op, args } = data;
  try {
    const result = await handlers[op](args || []);
    // A game that changed is saved at once, so the page can keep it with a plain, plain engine.save() call.
    const save = MUTATING.has(op) && !String(result).startsWith('{"error"') ? exports.Save() : undefined;
    postMessage({ id, ok: true, result, save });
  } catch (e) {
    postMessage({ id, ok: false, error: String((e && e.message) || e) });
  }
};
