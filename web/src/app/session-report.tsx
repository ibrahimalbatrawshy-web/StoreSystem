import { lineCents } from "./amounts";
import { tr } from "./language";
import { useState } from "react";
import {
  ArrowLeft,
  Boxes,
  ChartColumn,
  ReceiptText,
  TrendingUp,
} from "lucide-react";
import type { Item, Snapshot } from "./store-types";
import { openEntries } from "./accounts";
import { useScreenField } from "./resume";

const cairo = new Intl.DateTimeFormat("en-US", {
  timeZone: "Africa/Cairo",
  year: "numeric",
  month: "2-digit",
});
const months = () =>
  tr(
    "يناير فبراير مارس أبريل مايو يونيو يوليو أغسطس سبتمبر أكتوبر نوفمبر ديسمبر",
    "January February March April May June July August September October November December",
  ).split(" ");
function period(timestamp: string) {
  const [month, year] = cairo.format(new Date(timestamp)).split("/");
  return year + "-" + month;
}

function forPeriod(data: Snapshot, key: string): Snapshot {
  if (!key) return data;
  const includes = (time: string) => period(time).startsWith(key);
  const invoices = data.invoices.filter((i) => includes(i.createdAt));
  const summary = data.summary && {
    ...data.summary,
    periods: data.summary.periods.filter((p) => p.period.startsWith(key)),
    lines: data.summary.lines.filter((l) => l.period.startsWith(key)),
  };
  return {
    ...data,
    invoices,
    summary,
    receipts: summary
      ? summary.periods.reduce((n, p) => n + p.receipts, 0)
      : invoices.length,
    purchases: data.purchases.filter((p) => includes(p.createdAt)),
    exits: (data.exits ?? []).filter((e) => includes(e.at)),
    shifts: data.shifts.map((s) => ({
      ...s,
      movements: s.movements.filter((m) => includes(m.at)),
    })),
  };
}

const cents = (v: number) => Math.round(v * 100);
const currency = new Intl.NumberFormat("en-US", {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});
export const egp = (value: number) =>
  currency.format(value / 100) + tr(" ج.م", " EGP");
export const threshold = (i: Item) => (i.unit === "KG" ? 8 : 10);
export const low = (i: Item) => !i.archived && i.stock <= threshold(i);

type SalesRow = {
  sku: string;
  name: string;
  unit: string;
  quantity: number;
  revenue: number;
  cost: number;
  damaged: number;
  missing: boolean;
};

function summarize(data: Snapshot) {
  const bySku = new Map<string, SalesRow>();
  let gross = 0,
    refunds = 0,
    cost = 0,
    damage = 0,
    unknownRevenue = 0,
    unknownDamage = 0;
  for (const l of data.summary?.lines ??
    data.invoices.flatMap((i) => i.lines)) {
    const soldValue =
      l.grossValue == null
        ? lineCents(l.price, l.quantity)
        : cents(l.grossValue);
    const returnedValue =
      l.refundValue == null
        ? lineCents(l.price, l.returned)
        : cents(l.refundValue);
    gross += soldValue;
    refunds += returnedValue;
    const row = bySku.get(l.sku) ?? {
      sku: l.sku,
      name: l.name,
      unit: l.unit,
      quantity: 0,
      revenue: 0,
      cost: 0,
      damaged: 0,
      missing: false,
    };
    const sold = l.quantity - l.returned;
    const revenue = soldValue - returnedValue;
    row.revenue += revenue;
    row.quantity += sold;
    row.damaged += l.damaged;
    if (l.unitCost == null) {
      unknownRevenue += revenue;
      unknownDamage += l.damaged;
      if (sold + l.damaged > 0) row.missing = true;
    } else {
      const unit = cents(l.unitCost);
      row.cost += unit * (sold + l.damaged);
      cost += unit * sold;
      damage += unit * l.damaged;
    }
    bySku.set(l.sku, row);
  }
  const net = gross - refunds;
  const expenses = data.shifts
    .flatMap((s) => s.movements)
    .reduce(
      (sum, m) => (m.kind === "expense" ? sum - cents(m.amount) : sum),
      0,
    );
  const purchased = data.purchases.reduce((sum, p) => sum + cents(p.total), 0);
  const ranked = [...bySku.values()]
    .filter((r) => r.quantity || r.damaged)
    .sort((a, b) => b.revenue - a.revenue);
  const need = data.items
    .filter(low)
    .map((i) => {
      const sold = bySku.get(i.sku)?.quantity ?? 0;
      const qty = Math.ceil(threshold(i) + Math.max(1, sold) - i.stock);
      return { item: i, sold, qty };
    })
    .sort(
      (a, b) =>
        Number(b.item.stock === 0) - Number(a.item.stock === 0) ||
        b.sold - a.sold ||
        a.item.stock - b.item.stock,
    );
  const today = new Date().toLocaleDateString("sv-SE");
  const debts = [false, true].map((supplier) => {
    const entries = data.accounts
      .filter((a) => (a.kind === "supplier") === supplier)
      .flatMap((a) => openEntries(a).map((e) => ({ ...e, name: a.name })));
    const overdue = entries
      .filter((e) => e.due && e.due < today)
      .map((e) => ({
        ...e,
        days: Math.round((Date.parse(today) - Date.parse(e.due!)) / 86400000),
      }))
      .sort((a, b) => a.due!.localeCompare(b.due!));
    const aging = [
      { name: tr("١–٣٠ يوم", "1–30 days"), from: 1, to: 30 },
      { name: tr("٣١–٦٠ يوم", "31–60 days"), from: 31, to: 60 },
      { name: tr("أكتر من ٦٠ يوم", "Over 60 days"), from: 61, to: Infinity },
    ]
      .map((b) => ({
        ...b,
        total: overdue.reduce(
          (n, e) =>
            e.days >= b.from && e.days <= b.to ? n + cents(e.left) : n,
          0,
        ),
      }))
      .filter((b) => b.total > 0);
    return {
      supplier,
      amount: entries.reduce((n, e) => n + cents(e.left), 0),
      overdue,
      aging,
    };
  });
  return {
    gross,
    refunds,
    net,
    cost,
    damage,
    unknownRevenue,
    unknownDamage,
    expenses,
    purchased,
    writeOffs: (data.exits ?? []).reduce(
      (s, e) => (e.exitKind === "supplier" ? s : s + cents(e.value)),
      0,
    ),
    supplierReturns: (data.exits ?? []).reduce(
      (s, e) => (e.exitKind === "supplier" ? s + cents(e.value) : s),
      0,
    ),
    ranked,
    need,
    debts,
  };
}

export function SessionReport({
  data,
  openLow,
}: {
  data: Snapshot;
  openLow: () => void;
}) {
  const [year, setYear] = useScreenField("liveYear", "");
  const [month, setMonth] = useScreenField("liveMonth", "");
  const years = [
    ...new Set(
      [
        period(new Date().toISOString()),
        ...(data.summary?.periods.map((p) => p.period) ?? []),
        ...data.invoices.map((i) => period(i.createdAt)),
        ...data.purchases.map((p) => period(p.createdAt)),
        ...(data.exits ?? []).map((e) => period(e.at)),
        ...data.shifts.flatMap((s) => s.movements.map((m) => period(m.at))),
      ].map((p) => p.slice(0, 4)),
    ),
  ]
    .sort()
    .reverse();
  const activeYear = years.includes(year) ? year : "";
  const selected = forPeriod(
    data,
    activeYear && month ? activeYear + "-" + month : activeYear,
  );
  const s = summarize(selected);
  const cardSales = selected.summary
    ? selected.summary.periods.some((p) => p.cardNet != null)
      ? selected.summary.periods.reduce((n, p) => n + cents(p.cardNet ?? 0), 0)
      : selected.summary.lines.reduce(
          (sum, l) =>
            l.card
              ? sum +
                (lineCents(l.price, l.quantity) -
                  lineCents(l.price, l.returned))
              : sum,
          0,
        )
    : selected.invoices.reduce(
        (amount, i) =>
          i.card
            ? amount +
              Math.min(
                cents(i.cardPart || i.total),
                cents(i.total) - cents(i.refunded),
              )
            : amount,
        0,
      );
  const [all, expand] = useState(false);
  const [stock, expandStock] = useState(false);
  const incomplete = s.unknownRevenue > 0 || s.unknownDamage > 0;
  const tax = selected.summary
    ? selected.summary.periods.reduce((n, p) => n + cents(p.tax ?? 0), 0)
    : selected.invoices.reduce((n, i) => n + cents(i.tax ?? 0), 0);
  const knownTax = selected.summary
    ? selected.summary.periods.reduce((n, p) => n + cents(p.knownTax ?? 0), 0)
    : selected.invoices.reduce((n, i) => {
        const known = i.lines.reduce(
          (sum, l) =>
            sum +
            (l.unitCost == null
              ? 0
              : lineCents(l.price, l.quantity) -
                lineCents(l.price, l.returned)),
          0,
        );
        const rate = cents(i.profile?.rate ?? 0);
        return n + Math.round((known * rate) / (10000 + rate));
      }, 0);
  const profit =
    s.net - knownTax - s.unknownRevenue - s.cost - s.damage - s.writeOffs;
  return (
    <div className="reports live-report">
      <section className="panel">
        <div className="flex flex-wrap items-center gap-3">
          <strong className="me-auto">
            {tr("فترة التقرير الفعلي", "Reporting period")}
          </strong>
          <select
            aria-label={tr("سنة التقرير الفعلي", "Report year")}
            value={activeYear}
            onChange={(e) => {
              setYear(e.target.value);
              setMonth("");
            }}
          >
            <option value="">{tr("كل السنوات", "All years")}</option>
            {years.map((y) => (
              <option key={y}>{y}</option>
            ))}
          </select>
          <select
            aria-label={tr("شهر التقرير الفعلي", "Report month")}
            disabled={!activeYear}
            value={activeYear ? month : ""}
            onChange={(e) => setMonth(e.target.value)}
          >
            <option value="">{tr("كل الشهور", "All months")}</option>
            {months().map((m, i) => (
              <option key={m} value={String(i + 1).padStart(2, "0")}>
                {m}
              </option>
            ))}
          </select>
        </div>
        <small className="block mt-2">
          {tr(
            "بتوقيت القاهرة. المرتجع محسوب على تاريخ الفاتورة الأصلية. المخزون وأرصدة الحسابات بتعرض الوضع الحالي.",
            "Cairo time. Returns adjust the original invoice period. Stock and account balances are current.",
          )}
        </small>
      </section>
      <div className="metrics">
        <div>
          <TrendingUp />
          {tr("صافي المبيعات", "Net sales")}
          <strong>{egp(s.net)}</strong>
          <small>
            {selected.receipts}
            {tr(" فواتير بيع", " sales invoices")}
          </small>
        </div>
        <div>
          <ChartColumn />
          {incomplete
            ? tr("ربح البنود المعروفة فقط", "Profit on items with known costs")
            : tr(
                "الربح التقديري بعد المصروفات",
                "Estimated profit after expenses",
              )}
          <strong>
            {incomplete && s.unknownRevenue === s.net && s.damage === 0
              ? tr("غير متاح", "Unavailable")
              : egp(incomplete ? profit : profit - s.expenses)}
          </strong>
          {incomplete && (
            <small>{tr("قبل خصم المصروفات", "Before expenses")}</small>
          )}
        </div>
        <div>
          <ReceiptText />
          {tr("إجمالي المشتريات", "Total purchases")}
          <strong>{egp(s.purchased)}</strong>
          <small>
            {selected.purchases.length}
            {tr(" فواتير موردين", " supplier invoices")}
          </small>
        </div>
        <button onClick={openLow}>
          <Boxes />
          {tr("عند حد الطلب أو أقل", "At or below reorder level")}
          <strong>
            {s.need.length}
            {tr(" صنف ", " products ")}
            <ArrowLeft size={18} />
          </strong>
          <small>{tr("المخزون الحالي", "Current stock")}</small>
        </button>
      </div>
      {incomplete && (
        <p className="warn" role="note">
          {tr(
            "التكلفة ناقصة عند البيع لمبيعات بقيمة ",
            "Cost was missing at checkout for sales worth ",
          )}
          {egp(s.unknownRevenue)}
          {s.unknownDamage > 0 &&
            tr(" ولعدد ", " and ") +
              s.unknownDamage +
              tr(" من المرتجعات التالفة", " damaged returns")}
          {tr(
            ". استبعدنا البنود دي من حساب الربح. سجّل التكلفة الافتتاحية في المخزون أو استلم فاتورة شراء قبل البيع الجاي.",
            ". These items are excluded from profit. Enter opening costs or receive a purchase before the next sale.",
          )}
        </p>
      )}
      <div className="live-pair">
        <section className="panel">
          <h2>{tr("تفاصيل الربح", "Profit breakdown")}</h2>
          {(selected.summary?.lines ?? selected.invoices).some(
            (i) => i.card,
          ) && (
            <div className="live-line">
              <span>{tr("من صافي المبيعات بالبطاقة", "Card sales, net")}</span>
              <b>{egp(cardSales)}</b>
            </div>
          )}
          {(
            [
              [tr("إجمالي البيع", "Gross sales"), s.gross],
              [tr("قيمة المرتجعات", "Returns"), s.refunds],
              [tr("الضريبة المشمولة", "Included sales tax"), tax],
              [tr("تكلفة المباع المعروفة", "Known cost of goods sold"), s.cost],
              [
                tr("تكلفة التالف المعروفة", "Known cost of damaged items"),
                s.damage,
              ],
              [tr("هالك المخزون", "Inventory write-offs"), s.writeOffs],
              [tr("مرتجعات الموردين", "Supplier returns"), s.supplierReturns],
              [tr("مصروفات الورديات", "Shift expenses"), s.expenses],
            ] as const
          ).map(([name, value]) => (
            <div className="live-line" key={name}>
              <span>{name}</span>
              <b>{egp(value)}</b>
            </div>
          ))}
          <small>
            {tr(
              "التقدير بيعتمد على آخر سعر شراء وقت البيع أو التكلفة الافتتاحية. المرتجع السليم بيرجع للمخزون، والتالف بتفضل تكلفته خسارة.",
              "Estimates use the latest purchase cost at sale or the opening cost. Resalable returns go back into stock. Damaged returns remain a loss.",
            )}
          </small>
        </section>
        <section className="panel">
          <h2>{tr("الحسابات والاستحقاقات", "Accounts and due dates")}</h2>
          {s.debts.map(({ supplier, amount, overdue, aging }) => (
            <div key={String(supplier)}>
              <div className="live-line">
                <span>
                  {supplier
                    ? tr("عليك للموردين", "Owed to suppliers")
                    : tr(
                        "ليك عند العملاء والشركات",
                        "Receivable from customers",
                      )}
                </span>
                <b>{egp(amount)}</b>
              </div>
              {!overdue.length ? (
                <small>{tr("مفيش دفعات متأخرة", "No overdue payments")}</small>
              ) : (
                <details>
                  <summary className="warn cursor-pointer">
                    {tr("متأخر ", "Overdue ")}
                    {egp(overdue.reduce((n, e) => n + cents(e.left), 0))} •{" "}
                    {overdue.length}
                    {tr(" مستحقات", " balances")}
                  </summary>
                  {aging.map((b) => (
                    <div className="live-line" key={b.from}>
                      <span>{b.name}</span>
                      <b>{egp(b.total)}</b>
                    </div>
                  ))}
                  {overdue.map((e, i) => (
                    <div className="live-line" key={i}>
                      <span>
                        {e.name} • <bdi>{e.reference}</bdi>
                        <small className="block">
                          {tr("استحقاق ", "Due ")}
                          {e.due}
                          {tr(" • متأخر ", " • Overdue by ")}
                          {e.days}
                          {tr(" يوم", " days")}
                        </small>
                      </span>
                      <b>{egp(cents(e.left))}</b>
                    </div>
                  ))}
                </details>
              )}
            </div>
          ))}
        </section>
      </div>
      <section className="panel">
        <h2>
          {tr("مساهمة الأصناف في صافي المبيعات", "Product share of net sales")}
        </h2>
        {!s.ranked.length && (
          <p>
            {tr(
              "سجّل عملية بيع عشان تشوف ترتيب الأصناف بعد المرتجعات.",
              "Record a sale to rank your products after returns.",
            )}
          </p>
        )}
        {s.ranked.slice(0, all ? undefined : 5).map((r) => {
          const share = s.net ? (100 * r.revenue) / s.net : 0;
          return (
            <div className="live-product" key={r.sku}>
              <div className="live-line">
                <b>{r.name}</b>
                <b>
                  {egp(r.revenue)} · {share.toFixed(2)}%
                </b>
              </div>
              <div className="live-bar">
                <div style={{ width: share + "%" }} />
              </div>
              <small>
                {r.sku}
                {tr(" • صافي الكمية ", " • Net units ")}
                {r.quantity}{" "}
                {r.unit === "KG" ? tr("كجم", "kg") : tr("قطعة", "pc")}
                {r.damaged > 0 &&
                  tr(" • تالف ", " • Damaged ") + r.damaged} •{" "}
                {r.missing
                  ? tr("التكلفة غير مكتملة", "Incomplete costs")
                  : (tax
                      ? tr(
                          "الفارق قبل الضريبة والمصروفات ",
                          "Margin before tax and expenses ",
                        )
                      : tr("الربح قبل المصروفات ", "Profit before expenses ")) +
                    egp(r.revenue - r.cost)}
              </small>
            </div>
          );
        })}
        {s.ranked.length > 5 && (
          <button className="more" onClick={() => expand(!all)}>
            {all
              ? tr("عرض أول ٥", "Show top 5")
              : tr("عرض كل المبيعات", "Show all sales")}
          </button>
        )}
      </section>
      <section className="panel">
        <h2>{tr("اقتراحات التوريد", "Reorder suggestions")}</h2>
        <p>
          {tr(
            "الأولوية للناقص من المخزون ثم الأكثر بيعًا. الكمية المقترحة ترفع الرصيد لحد الطلب زائد صافي الكمية المباعة، بحد أدنى وحدة فوق حد الطلب.",
            "Low stock comes first, then bestsellers. The suggested order restores the reorder level plus net units sold, with at least one extra unit.",
          )}
        </p>
        {!s.need.length && (
          <p>
            {tr(
              "كل الأصناف النشطة فوق حد الطلب.",
              "All active products are above their reorder levels.",
            )}
          </p>
        )}
        {s.need
          .slice(0, stock ? undefined : 5)
          .map(({ item: i, sold, qty }) => {
            const price = i.lastCost ?? i.openingCost;
            return (
              <div key={i.sku} className="live-line">
                <div>
                  <b>{i.name}</b> <small>{i.sku}</small>
                  <small className="block">
                    {i.stock === 0
                      ? tr("نفد", "Out of stock")
                      : tr("المتاح ", "Available ") + i.stock}
                    {tr(" • حد الطلب", " • Reorder level")} {threshold(i)}
                    {tr(" • صافي البيع ", " • Net sold ")}
                    {sold}
                  </small>
                </div>
                <div>
                  <b>
                    {tr("اطلب ", "Order ")}
                    {qty} {i.unit === "KG" ? tr("كجم", "kg") : tr("قطعة", "pc")}
                  </b>
                  <small className="block">
                    {price
                      ? tr("تقريبًا ", "Approx. ") + egp(qty * cents(price))
                      : tr("التكلفة غير مسجلة", "Cost missing")}
                  </small>
                </div>
              </div>
            );
          })}
        {s.need.length > 5 && (
          <button className="more" onClick={() => expandStock(!stock)}>
            {stock
              ? tr("عرض أول ٥", "Show top 5")
              : tr("عرض كل الاقتراحات", "Show all suggestions")}
          </button>
        )}
      </section>
    </div>
  );
}
