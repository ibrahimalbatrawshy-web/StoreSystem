import { useState, type ReactNode } from "react";
import { tr } from "./language";

export function HistoryPages<T>({
  rows,
  children,
}: {
  rows: T[];
  children: (row: T, index: number) => ReactNode;
}) {
  const size = 25;
  const [offset, show] = useState(0);
  const start = offset >= rows.length ? 0 : offset;
  const end = Math.min(rows.length, start + size);
  return (
    <>
      {rows.length > size && (
        <div className="flex items-center justify-between gap-2 my-3 print:hidden">
          <button
            type="button"
            className="badge"
            disabled={!start}
            onClick={() => show(start - size)}
          >
            {tr("الأحدث", "Newer")}
          </button>
          <small dir="ltr">
            {start + 1}–{end} / {rows.length}
          </small>
          <button
            type="button"
            className="badge"
            disabled={end === rows.length}
            onClick={() => show(end)}
          >
            {tr("الأقدم", "Older")}
          </button>
        </div>
      )}
      {Array.from({ length: end - start }, (_, index) =>
        children(rows[rows.length - 1 - start - index], start + index),
      )}
    </>
  );
}
