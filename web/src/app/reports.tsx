import { tr } from "./language";
import { useScreenField } from "./resume";
import { persistent } from "./store-mode";
import { useState } from "react";
import { ClipboardCheck, Plus } from "lucide-react";
import { StockTaking, type CountProps } from "./stock-count";
import { ProductEditor, type ProductActions } from "./products";
import { useConfirmation } from "./confirmation";
import {
  ArrowLeft,
  ChartColumn,
  Search,
  TrendingUp,
  ReceiptText,
  Boxes,
} from "lucide-react";
import type { Item, Snapshot } from "./store-types";
import { SessionReport, egp, threshold, low } from "./session-report";
import history from "./history.json";

const months = () =>
  tr(
    "يناير فبراير مارس أبريل مايو يونيو يوليو أغسطس سبتمبر أكتوبر نوفمبر ديسمبر",
    "January February March April May June July August September October November December",
  ).split(" ");
const net = history.map((m) => Object.values(m.net).reduce((a, b) => a + b, 0));

export function Preview() {
  const peak = Math.max(...net);
  const best = net.indexOf(peak);
  const [selected, select] = useState(best);
  const labels = months();
  const total = net.reduce((sum, value) => sum + value, 0);
  const share = total ? ((100 * net[selected]) / total).toFixed(1) : "0";
  return (
    <section
      className="overview"
      aria-label={tr("نموذج مبيعات ٢٠٢٦", "2026 sales example")}
    >
      <div className="sales-heading">
        <ChartColumn size={21} />
        {tr("صافي المبيعات السنوية", "Annual net sales")}
        <span>{tr("مثال ٢٠٢٦", "2026 sample")}</span>
      </div>
      <strong>{egp(total)}</strong>
      <div
        className="spark"
        dir="ltr"
        role="group"
        aria-label={tr("اختار شهر", "Choose a month")}
      >
        {net.map((v, i) => (
          <button
            key={i}
            type="button"
            aria-label={labels[i] + " · " + egp(v)}
            aria-pressed={selected === i}
            onClick={() => select(i)}
            title={labels[i] + " · " + egp(v)}
          >
            <span style={{ height: (peak ? (v / peak) * 100 : 0) + "%" }} />
          </button>
        ))}
      </div>
      <div dir="ltr" className="flex justify-between text-sm">
        <span>{labels[0]}</span>
        <span>{labels[5]}</span>
        <span>{labels[11]}</span>
      </div>
      <div className="highlight" aria-live="polite" aria-atomic="true">
        <div>
          <b>{labels[selected]}</b>
          {selected === best && <span>{tr("الأعلى مبيعًا", "Peak month")}</span>}
        </div>
        <b>{egp(net[selected])}</b>
        <div className="sales-share">
          <bdi>{share}%</bdi> {tr("من مبيعات السنة", "of annual sales")}
        </div>
      </div>
      <div className="sales-hint">
        {tr(
          "اضغط على أي عمود عشان تشوف مبيعات الشهر.",
          "Select a bar to see that month’s sales.",
        )}
      </div>
    </section>
  );
}

export function Dashboard({
  data,
  openLow,
}: {
  data: Snapshot;
  openLow: () => void;
}) {
  const hasActivity =
    data.receipts ||
    data.purchases.length ||
    data.shifts.length ||
    data.accounts.length;
  const [mode, change] = useScreenField<string>(
    "reportMode",
    hasActivity ? "session" : "sample",
  );
  if (persistent)
    return (
      <div className="reports">
        <SessionReport data={data} openLow={openLow} />
      </div>
    );
  return (
    <div className="reports">
      <div className="flex items-center gap-2 flex-wrap">
        <button
          className="stockToggle"
          aria-pressed={mode === "session"}
          onClick={() => change("session")}
        >
          {tr("تقرير الجلسة", "Session report")}
        </button>
        <button
          className="stockToggle"
          aria-pressed={mode === "sample"}
          onClick={() => change("sample")}
        >
          {tr("نموذج ٢٠٢٦", "2026 example")}
        </button>
      </div>
      {mode === "session" ? (
        <SessionReport data={data} openLow={openLow} />
      ) : (
        <SampleReport items={data.items} openLow={openLow} />
      )}
    </div>
  );
}

function SampleReport({
  items,
  openLow,
}: {
  items: Item[];
  openLow: () => void;
}) {
  const [month, choose] = useScreenField<number>("month", -1);
  const selected = history.filter((_, i) => month === -1 || month === i);
  const revenue = new Map<string, number>();
  for (const m of selected)
    for (const [sku, cents] of Object.entries(m.net))
      revenue.set(sku, (revenue.get(sku) ?? 0) + cents);
  const total = [...revenue.values()].reduce((a, b) => a + b, 0);
  const best = items
    .map((i) => ({ ...i, cents: revenue.get(i.sku) ?? 0 }))
    .sort((a, b) => b.cents - a.cents)
    .slice(0, 5);
  const count = selected.reduce((n, m) => n + m.count, 0);
  const peak = Math.max(...net);
  return (
    <div className="reports">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <b>{tr("تقرير المبيعات • 2026", "Sales report • 2026")}</b>
          <small className="block">
            {tr(
              "بيانات تجريبية بعد خصم المرتجعات، لا تشمل مبيعات الجلسة.",
              "Sample data after returns, excluding session sales.",
            )}
          </small>
        </div>
        <select
          aria-label={tr("فترة التقرير", "Report period")}
          value={month}
          onChange={(e) => choose(Number(e.target.value))}
        >
          <option value={-1}>{tr("السنة كاملة", "Full year")}</option>
          {months().map((name, i) => (
            <option key={name} value={i}>
              {name}
            </option>
          ))}
        </select>
      </div>
      <div className="metrics">
        <div>
          <TrendingUp />
          {tr(" صافي المبيعات", " Net sales")}
          <strong>{egp(total)}</strong>
        </div>
        <div>
          <ReceiptText />
          {tr(" عدد الفواتير", " Invoices")}
          <strong>{count}</strong>
        </div>
        <div>
          <ChartColumn />
          {tr(
            " متوسط الفاتورة بعد المرتجعات",
            " Average invoice after returns",
          )}
          <strong>{egp(total / count)}</strong>
        </div>
        <button onClick={openLow}>
          <Boxes />
          {tr(" عند حد الطلب أو أقل", " At or below reorder level")}
          <strong>
            {items.filter(low).length}
            {tr(" صنف ", " products ")}
            <ArrowLeft size={18} />
          </strong>
          <small>{tr("مخزون الجلسة الحالية", "Current session stock")}</small>
        </button>
      </div>
      <section className="panel">
        <div className="flex flex-wrap justify-between items-center">
          <h2>{tr("صافي المبيعات الشهري", "Monthly net sales")}</h2>
          <small>
            {tr("أعلى شهر • ", "Peak month • ")}
            {months()[net.indexOf(peak)]} · {egp(peak)}
          </small>
        </div>
        <div className="chart" dir="ltr">
          {months().map((name, i) => (
            <button
              key={name}
              title={name + " • " + egp(net[i])}
              aria-label={name + " " + egp(net[i])}
              aria-pressed={month === i}
              onClick={() => choose(i === month ? -1 : i)}
            >
              <small>{(net[i] / 100000).toFixed(1)}</small>
              <span style={{ height: (net[i] / peak) * 68 + "%" }} />
              <b>{name}</b>
            </button>
          ))}
        </div>
        <small>
          {tr(
            "القيم بالألف جنيه. اختار عمود الشهر لعرض تفاصيله، واضغط عليه تاني لعرض السنة.",
            "Values in thousands of EGP. Select a month to see details, or select it again for the full year.",
          )}
        </small>
      </section>
      <section className="panel">
        <h2>
          {tr(
            "أعلى ٥ أصناف حسب صافي المبيعات • ",
            "Top 5 products by net sales • ",
          )}
          {months()[month] ?? tr("السنة كاملة", "Full year")}
        </h2>
        {best.map((i) => (
          <div key={i.sku} className="rank">
            <div>
              {i.name}
              <small className="block">{i.sku}</small>
            </div>
            <div className="rounded-full bg-teal-50">
              <div
                className="h-2 rounded-full bg-teal-600"
                style={{ width: (i.cents / best[0].cents) * 100 + "%" }}
              />
            </div>
            <b>{egp(i.cents)}</b>
            <span title={tr("النسبة من صافي المبيعات", "Net sales share")}>
              {((100 * i.cents) / total).toFixed(2)}%
            </span>
          </div>
        ))}
        <small>
          {tr(
            "النسبة من إجمالي صافي المبيعات في الفترة المختارة.",
            "Share of total net sales for the selected period.",
          )}
        </small>
      </section>
    </div>
  );
}

export function Inventory({
  items,
  counts,
  count,
  lowOnly,
  setLow,
  quantities,
  busy,
  submit,
}: ProductActions &
  CountProps & {
    quantities: Record<string, number>;
    items: Item[];
    lowOnly: boolean;
    setLow: (v: boolean) => void;
  }) {
  const [text, search] = useScreenField<string>("inventoryQuery", "");
  const [limit, show] = useScreenField<number>("inventoryLimit", 30);
  const [editor, edit] = useState<Item | null | undefined>(undefined);
  const [message, tell] = useState("");
  const [mode, switchMode] = useScreenField<string>("stockMode", "active");
  const [counting, setCounting] = useScreenField("counting", false);
  const archived = !lowOnly && mode === "archived";
  const { ask, dialog } = useConfirmation();
  function save(command: Parameters<ProductActions["submit"]>[0]) {
    submit(command, (next) => {
      edit(undefined);
      if (command.operation === "archive")
        tell(
          tr(
            "تمت أرشفة الصنف. تقدر ترجّعه من الأصناف المؤرشفة.",
            "Product archived. Restore it from archived products.",
          ),
        );
      else {
        switchMode("active");
        setLow(false);
        search(
          command.operation === "create"
            ? next.find((i) => i.barcode === command.barcode)!.sku
            : command.sku,
        );
        tell(
          command.operation === "restore"
            ? tr("رجع الصنف للكاشير.", "Product restored to checkout.")
            : tr(
                "تم حفظ الصنف وتحديث الكاشير.",
                "Product saved and checkout updated.",
              ),
        );
      }
    });
  }
  if (counting && counts)
    return (
      <StockTaking
        items={items}
        counts={counts}
        count={count}
        busy={busy}
        quantities={quantities}
        back={() => setCounting(false)}
      />
    );
  if (editor !== undefined)
    return (
      <section className="panel">
        <ProductEditor
          item={editor}
          items={items}
          busy={busy}
          save={save}
          cancel={() => edit(undefined)}
        />
      </section>
    );
  const results = items
    .filter(
      (i) =>
        i.archived === archived &&
        (!lowOnly || low(i)) &&
        [i.name, i.sku, i.barcode, ...(i.aliases ?? []), i.category].some((v) =>
          v.toLowerCase().includes(text.trim().toLowerCase()),
        ),
    )
    .sort((a, b) => a.stock - b.stock);
  return (
    <section className="panel">
      {dialog}
      <div className="flex flex-wrap items-center justify-between gap-3 mb-4">
        <div className="flex flex-wrap gap-2">
          <button
            className="stockToggle"
            aria-pressed={!archived}
            onClick={() => {
              switchMode("active");
              tell("");
            }}
          >
            {tr("الأصناف النشطة", "Active products")}
          </button>
          <button
            className="stockToggle"
            aria-pressed={archived}
            onClick={() => {
              switchMode("archived");
              setLow(false);
              tell("");
            }}
          >
            {tr("الأصناف المؤرشفة", "Archived products")}
          </button>
          {counts && (
            <button
              className="stockToggle"
              disabled={busy}
              onClick={() => {
                tell("");
                setCounting(true);
              }}
            >
              <ClipboardCheck size={18} />
              {tr("جرد المخزون", "Stock count")}
            </button>
          )}
        </div>
        <button
          className="primary"
          disabled={busy || items.length >= (persistent ? 100000 : 1000)}
          onClick={() => {
            tell("");
            edit(null);
          }}
        >
          <Plus size={18} />
          {tr("إضافة صنف", "Add product")}
        </button>
      </div>
      {message && (
        <p role="status" className="mb-3 text-green-800">
          {message}
        </p>
      )}
      <div className="filters">
        <label>
          <Search />
          <input
            aria-label={tr("بحث في المخزون", "Search inventory")}
            placeholder={tr(
              "اسم الصنف أو الفئة أو الباركود أو الكود",
              "Product, category, barcode or SKU",
            )}
            value={text}
            onChange={(e) => {
              search(e.target.value);
              show(30);
            }}
          />
        </label>
        {!archived && (
          <button
            className="stockToggle"
            aria-pressed={lowOnly}
            onClick={() => {
              setLow(!lowOnly);
              show(30);
            }}
          >
            {tr("عند حد الطلب أو أقل", "At or below reorder level")}
          </button>
        )}
      </div>
      <p className="count">
        {results.length}
        {tr(" صنف", " products")}
      </p>
      <div className="overflow-x-auto">
        <table className="stock-list w-full whitespace-nowrap text-start">
          <thead>
            <tr>
              {[
                tr("الصنف", "Product"),
                tr("إدارة", "Manage"),
                tr("الفئة", "Category"),
                tr("سعر البيع", "Selling price"),
                tr("تكلفة الوحدة", "Unit cost"),
                tr("الرصيد", "Balance"),
                tr("حد الطلب", "Reorder level"),
                tr("الحالة", "Status"),
              ].map((s) => (
                <th key={s}>{s}</th>
              ))}
            </tr>
          </thead>
          <tbody>
            {results.slice(0, limit).map((i) => (
              <tr key={i.sku}>
                <td>
                  {i.name}
                  <small className="block">{i.sku}</small>
                  <small className="block">{i.barcode}</small>
                </td>
                <td>
                  {archived ? (
                    <button
                      className="stockToggle"
                      disabled={busy}
                      onClick={() => save({ operation: "restore", sku: i.sku })}
                    >
                      {tr("استعادة", "Restore")}
                    </button>
                  ) : quantities[i.sku] > 0 ? (
                    <small>
                      {tr(
                        "شيل الصنف من السلة للتعديل",
                        "Remove from cart to edit",
                      )}
                    </small>
                  ) : (
                    <div className="flex gap-3 items-center">
                      <button
                        className="font-bold text-green-900"
                        disabled={busy}
                        onClick={() => {
                          tell("");
                          edit(i);
                          window.scrollTo(0, 0);
                        }}
                      >
                        {tr("تعديل", "Edit")}
                      </button>
                      <button
                        className="text-orange-900"
                        disabled={busy}
                        onClick={() =>
                          ask({
                            kind: "archive",
                            title: tr("أرشفة الصنف؟", "Archive product?"),
                            description:
                              tr("هنشيل ", "Remove ") +
                              i.name +
                              tr(
                                " من الكاشير ونحتفظ برصيده وفواتيره. تقدر ترجّعه في أي وقت.",
                                " from checkout and keep its stock and invoices. You can restore it at any time.",
                              ),
                            label: tr("أرشفة الصنف", "Archive product"),
                            accept: () =>
                              save({ operation: "archive", sku: i.sku }),
                          })
                        }
                      >
                        {tr("أرشفة", "Archive")}
                      </button>
                    </div>
                  )}
                </td>
                <td data-label={tr("الفئة", "Category")}>{i.category}</td>
                <td data-label={tr("سعر البيع", "Selling price")}>
                  {i.price.toFixed(2)}
                  {tr(" ج.م", " EGP")}
                </td>
                <td data-label={tr("تكلفة الوحدة", "Unit cost")}>
                  {i.lastCost
                    ? i.lastCost.toFixed(2) + tr(" ج.م", " EGP")
                    : i.openingCost
                      ? i.openingCost.toFixed(2) + tr(" ج.م", " EGP")
                      : "—"}
                  <small className="block">
                    {i.lastCost
                      ? tr("آخر شراء", "Last purchase")
                      : i.openingCost
                        ? tr("افتتاحية", "Opening")
                        : ""}
                  </small>
                </td>
                <td data-label={tr("الرصيد", "Balance")}>
                  {i.stock}{" "}
                  {i.unit === "KG" ? tr("كجم", "kg") : tr("قطعة", "pc")}
                </td>
                <td data-label={tr("حد الطلب", "Reorder level")}>
                  {threshold(i)}
                </td>
                <td>
                  <span className={low(i) ? "warn" : "badge"}>
                    {archived
                      ? tr("مؤرشف", "Archived")
                      : !i.stock
                        ? tr("نفد", "Out of stock")
                        : low(i)
                          ? tr("يحتاج توريد", "Reorder")
                          : tr("متوفر", "In stock")}
                  </span>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {!results.length && (
        <p>{tr("لا توجد أصناف مطابقة.", "No matching products.")}</p>
      )}
      {results.length > limit && (
        <button className="more" onClick={() => show(limit + 30)}>
          {tr("عرض المزيد", "Show more")}
        </button>
      )}
    </section>
  );
}
