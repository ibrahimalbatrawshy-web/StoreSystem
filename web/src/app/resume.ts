import { useEffect, useState } from "react";
import { persistent } from "./store-mode";

export type Draft = {
  employeeName?: string | null;
  view: number;
  version: string;
  query: string;
  category: string;
  limit: number;
  lowOnly: boolean;
  buyer: number | null;
  card?: boolean;
  split?: string | null;
  paid: string;
  due: string;
  quantities: Record<string, number>;
};

const key = persistent ? "systemstore:local:1" : "systemstore:workspace:1";
export function readDraft(): Draft | null {
  try {
    const d = JSON.parse(sessionStorage.getItem(key) ?? "null");
    if (
      !d ||
      typeof d.version !== "string" ||
      !Number.isInteger(d.view) ||
      ![d.query, d.category, d.paid, d.due].every(
        (v) => typeof v === "string",
      ) ||
      typeof d.lowOnly !== "boolean" ||
      !Number.isInteger(d.limit) ||
      (d.buyer !== null && !Number.isInteger(d.buyer)) ||
      !d.quantities
    )
      return null;
    return d;
  } catch {
    return null;
  }
}
export function saveDraft(draft: Draft | null) {
  try {
    if (draft) sessionStorage.setItem(key, JSON.stringify(draft));
    else sessionStorage.removeItem(key);
  } catch {
    /* The demo still works when browser storage is disabled. */
  }
}

// Filters reset on navigation. Unposted documents can opt into the full demo session.
export function useScreenField<T>(
  name: string,
  initial: T,
  validate?: (value: unknown) => boolean,
  keepOnNavigate = false,
) {
  const field = key + ":" + name;
  const [value, setValue] = useState<T>(() => {
    try {
      const raw = sessionStorage.getItem(field);
      if (raw === null) return initial;
      const parsed = JSON.parse(raw);
      if (validate) return validate(parsed) ? (parsed as T) : initial;
      return typeof parsed === typeof initial ||
        (initial === null && Number.isInteger(parsed))
        ? (parsed as T)
        : initial;
    } catch {
      return initial;
    }
  });
  useEffect(() => {
    try {
      sessionStorage.setItem(field, JSON.stringify(value));
    } catch {}
    if (keepOnNavigate) return;
    return () => {
      try {
        sessionStorage.removeItem(field);
      } catch {}
    };
  }, [field, value, keepOnNavigate]);
  return [value, setValue] as const;
}

export function clearScreenFields() {
  try {
    for (const name of Object.keys(sessionStorage)) {
      if (name.startsWith(key + ":")) sessionStorage.removeItem(name);
    }
  } catch {}
}
