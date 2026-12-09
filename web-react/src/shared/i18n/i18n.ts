import { setFormatLocale } from "../utils/format";
import { hi } from "./translations/hi";
import { kn } from "./translations/kn";

// UI language (header dropdown). The English text itself is the key:
//   t("Bills & Payments")            -> "बिल और भुगतान" in Hindi
//   t("Showing {from}–{to} of {total}", { from: 1, to: 10, total: 42 })
// A text missing from a dictionary is shown in English, so nothing ever breaks.
// Add new text to translations/hi.ts and translations/kn.ts (npm run i18n:check lists what is missing).

export type Language = "en" | "hi" | "kn";

export const LANGUAGES: { value: Language; label: string; locale: string }[] = [
  { value: "en", label: "EN", locale: "en-IN" },
  { value: "hi", label: "हिन्दी", locale: "hi-IN" },
  { value: "kn", label: "ಕನ್ನಡ", locale: "kn-IN" },
];

const dictionaries: Record<Language, Record<string, string>> = { en: {}, hi, kn };
const STORAGE_KEY = "mdms.language";

export const isLanguage = (value: unknown): value is Language =>
  value === "en" || value === "hi" || value === "kn";

function readSaved(): Language | null {
  try {
    const saved = localStorage.getItem(STORAGE_KEY);
    return isLanguage(saved) ? saved : null;
  } catch {
    return null;
  }
}

let current: Language = readSaved() ?? "en";
const listeners = new Set<() => void>();

// Dates, months and numbers follow the language too (e.g. "12 दिस॰ 2026").
function applyToPage(language: Language) {
  const locale = LANGUAGES.find((l) => l.value === language)!.locale;
  if (typeof document !== "undefined") document.documentElement.lang = language;
  setFormatLocale(locale);
}
applyToPage(current);

export const getLanguage = (): Language => current;

export function subscribeLanguage(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

// remember = false: used for the Enterprise default, so it does not override a user's own choice.
export function setLanguage(language: Language, remember = true): void {
  if (remember) {
    try {
      localStorage.setItem(STORAGE_KEY, language);
    } catch {
      // Not critical: the choice is then kept until the page reloads.
    }
  }
  if (language === current) return;
  current = language;
  applyToPage(language);
  listeners.forEach((listener) => listener());
}

// The Enterprise "Default language" setting applies until the user picks a language in the header.
export function applyDefaultLanguage(language: string | undefined): void {
  if (!readSaved() && isLanguage(language)) setLanguage(language, false);
}

export type TranslateVars = Record<string, string | number>;

export function translate(text: string, vars?: TranslateVars): string {
  const template = dictionaries[current][text] ?? text;
  if (!vars) return template;
  return template.replace(/\{(\w+)\}/g, (match, name: string) =>
    name in vars ? String(vars[name]) : match,
  );
}

// For shared components that take either text or JSX: only plain text is translated.
export function translateNode<T>(value: T): T | string {
  return typeof value === "string" ? translate(value) : value;
}
