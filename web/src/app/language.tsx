import { Languages } from "lucide-react";
import { useLayoutEffect } from "react";
import { create } from "zustand";

type Language = "ar" | "en";
const key = "systemstore:language";
const useLanguage = create<{ current: Language }>(() => ({ current: "ar" }));

// Keep the same React tree and cart when changing languages. The server and
// initial browser render both start in Arabic until the saved preference loads.
export function useInterfaceLanguage() {
  const language = useLanguage((s) => s.current);
  useLayoutEffect(() => {
    try {
      if (localStorage.getItem(key) === "en")
        useLanguage.setState({ current: "en" });
    } catch {
      /* Storage can be disabled. */
    }
  }, []);
  useLayoutEffect(() => {
    const root = document.documentElement;
    root.lang = language;
    root.dir = language === "en" ? "ltr" : "rtl";
    document.title =
      language === "en"
        ? "SystemStore | Supermarket management"
        : "SystemStore | إدارة السوبر ماركت";
  }, [language]);
}

export function tr(ar: string, en: string) {
  return useLanguage.getState().current === "en" ? en : ar;
}

export function LanguageButton() {
  const language = useLanguage((s) => s.current);
  const next = language === "ar" ? "en" : "ar";
  return (
    <button
      type="button"
      lang={next}
      className="language-toggle"
      onClick={() => {
        useLanguage.setState({ current: next });
        try {
          localStorage.setItem(key, next);
        } catch {
          /* Keep the in-memory choice. */
        }
      }}
    >
      <Languages size={16} aria-hidden="true" />
      {next === "en" ? "English" : "العربية"}
    </button>
  );
}
