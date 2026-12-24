import { HistoryPages } from "./history-pages";
import { tr } from "./language";
import { useState } from "react";
import { ArrowRight, ClipboardCheck, History, Search, X } from "lucide-react";
import { useScreenField } from "./resume";
import { useConfirmation } from "./confirmation";
import type { Item } from "./store-types";
import "./stock-count.css";

type Row = Pick<Item, "sku" | "name" | "unit"> & {
  before: number;
  counted: number;
};
export type StockCount = {
  number: number;
  at: string;
  reason: string;
  lines: Row[];
};
export type CountCommand = {
  reason: string;
  lines: Pick<Row, "sku" | "counted">[];
};
export type CountProps = {
  counts: StockCount[];
  count: (doc: CountCommand, done: () => void) => void;
};
type Draft = { sku: string; before: number; value: string };
const unit = (code: string) =>
  code === "KG" ? tr("كجم", "kg") : tr("قطعة", "pc");
function difference(before: number, after: number) {
  const delta = Math.round((after - before) * 1000) / 1000;
  return (
    <b className={delta < 0 ? "short" : delta > 0 ? "extra" : ""}>
      {delta === 0
        ? tr("مطابق", "Balanced")
        : (delta < 0 ? tr("عجز ", "Shortage ") : tr("زيادة ", "Surplus ")) +
          Math.abs(delta)}
    </b>
  );
}
export function StockTaking({
  items,
  counts,
  count,
  quantities,
  busy,
  back,
}: CountProps & {
  items: Item[];
  quantities: Record<string, number>;
  busy: boolean;
  back: () => void;
}) {
  const [draft, setDraft] = useScreenField<Draft[]>(
    "countDraft",
    [],
    (v) =>
      Array.isArray(v) &&
      v.every(
        (r) =>
          r &&
          typeof r.sku === "string" &&
          typeof r.value === "string" &&
          Number.isFinite(r.before),
      ),
    true,
  );
  const [reason, setReason] = useScreenField(
    "countReason",
    "",
    undefined,
    true,
  );
  const [query, search] = useState("");
  const [notice, tell] = useState("");
  const { ask, dialog } = useConfirmation();
  const term = query.trim().toLowerCase();
  const matches = items
    .filter(
      (i) =>
        !i.archived &&
        !draft.some((r) => r.sku === i.sku) &&
        [i.sku, i.name, i.barcode, ...(i.aliases ?? [])].some((s) =>
          s.toLowerCase().includes(term),
        ),
    )
    .slice(0, 6);
  const rows = draft.map((r) => {
    const item = items.find((i) => i.sku === r.sku);
    const counted = Number(r.value);
    const error =
      !item || item.archived
        ? tr(
            "الصنف غير متاح. احذفه من الجرد.",
            "Product unavailable. Remove it from the count.",
          )
        : item.stock !== r.before
          ? tr(
              "الرصيد اتغيّر. احذف الصنف وأعد جرده.",
              "Stock changed. Remove this product and count it again.",
            )
          : !r.value
            ? ""
            : !Number.isFinite(counted) ||
                counted < 0 ||
                counted > 1000000 ||
                !(item.unit === "KG" ? /^\d+(\.\d{1,3})?$/ : /^\d+$/).test(
                  r.value,
                )
              ? item.unit === "KG"
                ? tr(
                    "اكتب وزن لحد ٣ منازل عشرية.",
                    "Enter weight with up to three decimal places.",
                  )
                : tr(
                    "اكتب عدد قطع صحيح من صفر لمليون.",
                    "Enter a whole number from 0 to 1,000,000.",
                  )
              : counted < (quantities[r.sku] ?? 0)
                ? tr(
                    "الكمية أقل من سلة البيع. راجع السلة الأول.",
                    "Quantity is below the cart quantity. Check the cart first.",
                  )
                : "";
    return { ...r, item, counted, error, valid: !!r.value && !error };
  });
  const ready =
    rows.length > 0 && rows.every((r) => r.valid) && !!reason.trim();
  const shortages = rows.filter((r) => r.valid && r.counted < r.before).length;
  const extras = rows.filter((r) => r.valid && r.counted > r.before).length;
  function add(item: Item) {
    if (busy || draft.length >= 100 || draft.some((r) => r.sku === item.sku))
      return;
    setDraft([...draft, { sku: item.sku, before: item.stock, value: "" }]);
    search("");
    tell("");
  }
  function review() {
    if (!ready || busy) return;
    ask({
      kind: "count",
      title: tr("اعتماد الجرد؟", "Post stock count?"),
      description: tr(
        `هتتسجّل الكميات الفعلية لـ ${rows.length} صنف. أصناف بعجز ${shortages}، وبزيادة ${extras}. المبيعات والخزينة مش هيتغيروا.`,
        `Record counts for ${rows.length} products? Shortages: ${shortages}. Surpluses: ${extras}. Sales and drawer cash will stay the same.`,
      ),
      label: tr("تأكيد الجرد", "Confirm count"),
      accept: () =>
        count(
          {
            reason: reason.trim(),
            lines: rows.map(({ sku, counted }) => ({ sku, counted })),
          },
          () => {
            setDraft([]);
            setReason("");
            search("");
            tell(
              tr(
                "تم اعتماد الجرد وتحديث المخزون.",
                "Count posted and stock updated.",
              ),
            );
          },
        ),
    });
  }
  return (
    <section className="panel count-sheet">
      {dialog}
      <div className="flex flex-wrap justify-between gap-3">
        <h2>
          <ClipboardCheck />
          {tr("جرد المخزون", "Stock count")}
        </h2>
        <button className="stockToggle" disabled={busy} onClick={back}>
          <ArrowRight size={17} />
          {tr("رجوع للمخزون", "Back to inventory")}
        </button>
      </div>
      <p>
        {tr(
          "اختار لحد ١٠٠ صنف واكتب الكمية اللي لقيتها فعلاً. الأصناف اللي مش في الجرد هتفضل زي ما هي.",
          "Choose up to 100 products and enter actual counts. Products left out of the count keep their current balances.",
        )}
      </p>
      {notice && (
        <p role="status" className="badge">
          {notice}
        </p>
      )}
      <div className="count-lookup">
        <Search size={18} />
        <input
          disabled={busy || draft.length >= 100}
          aria-label={tr("بحث الجرد", "Search for stock count")}
          placeholder={tr(
            "اسم الصنف، الكود أو الباركود",
            "Product, SKU or barcode",
          )}
          value={query}
          onChange={(e) => search(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === "Enter" && matches.length === 1) {
              e.preventDefault();
              add(matches[0]);
            }
          }}
        />
      </div>
      {term && (
        <div className="count-results">
          {matches.map((item) => (
            <button key={item.sku} disabled={busy} onClick={() => add(item)}>
              <strong>{item.name}</strong>{" "}
              <small>
                {item.sku} · {item.stock} {unit(item.unit)}
              </small>
            </button>
          ))}
          {!matches.length && (
            <p>
              {tr(
                "مفيش صنف نشط مطابق خارج قائمة الجرد.",
                "No matching active product outside this count.",
              )}
            </p>
          )}
        </div>
      )}
      {rows.length > 0 && (
        <>
          <div className="count-summary" aria-live="polite">
            <strong>
              {tr("الأصناف ", "Products ")}
              {rows.length}
            </strong>
            <span>
              {tr("بعجز ", "Shortages ")}
              {shortages}
            </span>
            <span>
              {tr("بزيادة ", "Surpluses ")}
              {extras}
            </span>
            <span>
              {tr("مطابق", "Balanced")}{" "}
              {rows.filter((r) => r.valid && r.counted === r.before).length}
            </span>
          </div>
          {rows.map((r, index) => (
            <div className="count-row" key={r.sku}>
              <div>
                <strong>{r.item?.name ?? r.sku}</strong>
                <small>
                  {r.sku}
                  {tr(" · المسجل ", " · Recorded ")}
                  {r.before} {unit(r.item?.unit ?? "")}
                </small>
              </div>
              <label>
                {tr("الفعلي", "Actual")}
                <input
                  aria-label={tr("الكمية الفعلية ", "Actual quantity ") + r.sku}
                  type="number"
                  min="0"
                  max="1000000"
                  step={r.item?.unit === "KG" ? ".001" : "1"}
                  placeholder="—"
                  disabled={busy}
                  value={r.value}
                  onChange={(e) =>
                    setDraft(
                      draft.map((line, i) =>
                        i === index ? { ...line, value: e.target.value } : line,
                      ),
                    )
                  }
                />
              </label>
              <div>{r.valid ? difference(r.before, r.counted) : "—"}</div>
              <button
                className="p-2"
                aria-label={tr("حذف ", "Remove ") + r.sku}
                disabled={busy}
                onClick={() => setDraft(draft.filter((_, i) => i !== index))}
              >
                <X size={18} />
              </button>
              {r.error && (
                <p role="alert" className="short col-span-full">
                  {r.error}
                </p>
              )}
            </div>
          ))}
          <div className="count-post">
            <label>
              {tr("سبب الجرد", "Count reason")}
              <input
                maxLength={160}
                disabled={busy}
                value={reason}
                placeholder={tr(
                  "مثلاً جرد آخر الوردية",
                  "e.g. end-of-shift count",
                )}
                onChange={(e) => setReason(e.target.value)}
              />
            </label>
            <button
              className="primary"
              disabled={busy || !ready}
              onClick={review}
            >
              {tr("مراجعة واعتماد الجرد", "Review and post count")}
            </button>
          </div>
        </>
      )}
      <h3 className="flex gap-2 items-center font-bold mt-6">
        <History size={18} />
        {tr("سجل الجرد (", "Count history (")}
        {counts.length})
      </h3>
      {!counts.length && (
        <p>{tr("لسه مفيش جرد معتمد.", "No counts posted yet.")}</p>
      )}
      <HistoryPages rows={counts}>
        {(doc) => (
          <details key={doc.number}>
            <summary>
              {tr("جرد #", "Count #")}
              {doc.number} · {doc.reason}{" "}
              <small>
                {new Date(doc.at).toLocaleString(tr("ar-EG", "en-GB"))} ·{" "}
                {doc.lines.length} {tr("صنف", "products")}
              </small>
            </summary>
            {doc.lines.map((r) => (
              <div
                key={r.sku}
                className="flex flex-wrap gap-3 justify-between py-2"
              >
                <span>
                  {r.name} · {r.sku}
                </span>
                <span>
                  {tr("من ", "of ")}
                  {r.before}
                  {tr(" إلى ", " to ")}
                  {r.counted} {unit(r.unit)}
                </span>
                {difference(r.before, r.counted)}
              </div>
            ))}
          </details>
        )}
      </HistoryPages>
    </section>
  );
}
