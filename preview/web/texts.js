// The game's own text table, Assets/BlackHorizon/Data/Text/texts.json, for the parts of the interface that are HTML.

let entries = new Map();
export let language = 'en';

export function useTexts(json) { entries = new Map(JSON.parse(json).entries.map(e => [e.key, e])); }

/** Text for a key, with {0}, {1} … filled in. */
export function t(key, ...values) {
  const text = entries.get(key)?.[language] ?? key;
  return text.replace(/\{(\d)\}/g, (all, i) => values[i] ?? all);
}

export const number = (value, digits = 0) => value.toLocaleString(language, { minimumFractionDigits: digits, maximumFractionDigits: digits });

/** Writes every element that names a key in data-t. */
export function speak(code) {
  language = code;
  document.documentElement.lang = code;
  for (const e of document.querySelectorAll('[data-t]')) e.textContent = t(e.dataset.t);
}
