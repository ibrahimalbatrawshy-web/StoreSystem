import { useState } from "react";
import { tr } from "./language";
import type { Snapshot } from "./store-types";
import { useConfirmation } from "./confirmation";
import { Warehouse, Settings2, BookLock, ShieldCheck } from "lucide-react";
import "./operations.css";

type Profile = { name: string; rate: number };
type Rule = { employee: string; blocked: string[] };
export type Operations = {
  profile: Profile;
  rules: Rule[];
  warehouses: string[];
  stock: {
    warehouse: number;
    sku: string;
    receipt: number | null;
    quantity: number;
  }[];
  transfers: {
    from: number;
    to: number;
    sku: string;
    quantity: number;
    at: string;
    by: string | null;
  }[];
  periods: {
    at: string;
    salesToDate: number;
    taxToDate: number;
    netSales: number;
    tax: number;
    balances: { name: string; supplier: boolean; balance: number }[];
  }[];
  taxToDate: number;
};
export type Control =
  | ({ control: "profile" } & Profile)
  | { control: "warehouse"; name: string }
  | {
      control: "transfer";
      sku: string;
      from: number;
      to: number;
      quantity: number;
    }
  | { control: "rules"; name: string; blocked: string[] }
  | { control: "close" };
type Props = {
  data: Snapshot;
  busy: boolean;
  submit: (cmd: Control, done?: () => void) => void;
};
const amount = (n: number) => n.toFixed(2);
const when = (at: string) =>
  new Date(at).toLocaleString("en-GB", { timeZone: "Africa/Cairo" });

export function StaffRules({ data, busy, submit }: Props) {
  const employees = data.team?.filter((e) => !e.owner) ?? [];
  const [target, setTarget] = useState("");
  const person = employees.find((e) => e.name === target) ?? employees[0];
  const [saved, mark] = useState(false);
  if (!person || !data.operations) return null;
  const actions = {
    sale: tr("البيع", "Sale"),
    return: tr("مرتجع البيع", "Sale return"),
    catalog: tr("إدارة الأصناف", "Edit products"),
    purchase: tr("المشتريات", "Purchasing"),
    stock: tr(
      "الجرد والهالك ومرتجع المورد",
      "Count, loss and supplier returns",
    ),
    cash: tr("إدارة الخزنة", "Manage drawer"),
    accounts: tr("إدارة حسابات الآجل", "Manage credit"),
    transfer: tr("نقل المخزون", "Move stock"),
  };
  const disabled =
    data.operations.rules.find((r) => r.employee === person.name)?.blocked ??
    [];
  return (
    <details className="ops">
      <summary>
        <ShieldCheck />
        {tr("صلاحيات كل موظف", "Employee permissions")}
      </summary>
      <form
        key={person.name + person.role + JSON.stringify(disabled)}
        onChange={() => mark(false)}
        onSubmit={(e) => {
          e.preventDefault();
          const f = new FormData(e.currentTarget);
          submit(
            {
              control: "rules",
              name: person.name,
              blocked: Object.keys(actions).filter(
                (a) => (person.role === "manager" || a === "sale") && !f.has(a),
              ),
            },
            () => mark(true),
          );
        }}
      >
        <label>
          {tr("الموظف", "Employee")}
          <select
            value={person.name}
            onChange={(e) => setTarget(e.target.value)}
          >
            {employees.map((p) => (
              <option key={p.name}>{p.name}</option>
            ))}
          </select>
        </label>
        <small>
          {tr(
            "شيل العلامة لمنع العملية. صلاحيات الدور الأساسية هي الحد الأقصى.",
            "Uncheck to restrict. The role sets the maximum permissions.",
          )}
        </small>
        {Object.entries(actions)
          .filter(([key]) => person.role === "manager" || key === "sale")
          .map(([key, label]) => (
            <label className="ops-check" key={key}>
              <input
                type="checkbox"
                name={key}
                defaultChecked={!disabled.includes(key)}
              />
              {label}
            </label>
          ))}
        <button disabled={busy}>
          {tr("حفظ الصلاحيات", "Save permissions")}
        </button>
        {saved && <span role="status">{tr("تم الحفظ", "Saved")}</span>}
      </form>
    </details>
  );
}

export function OperationsPanel({ data, busy, submit }: Props) {
  const [from, source] = useState(0),
    [to, dest] = useState(1),
    [sku, pick] = useState(""),
    [query, search] = useState("");
  const [message, notify] = useState("");
  const { ask, dialog } = useConfirmation();
  const ops = data.operations;
  if (!ops) return null;
  const owner = data.role === "demo" || !!data.team;
  const { warehouses, profile, periods } = ops;
  const balances = new Map<string, number>();
  for (const row of ops.stock)
    if (row.warehouse === from)
      balances.set(row.sku, (balances.get(row.sku) ?? 0) + row.quantity);
  const products = data.items
    .map((i) => ({
      ...i,
      available: from ? (balances.get(i.sku) ?? 0) : i.stock,
    }))
    .filter(
      (i) =>
        !i.archived &&
        i.available > 0 &&
        [i.name, i.sku, i.barcode, ...(i.aliases ?? [])].some((x) =>
          x.toLowerCase().includes(query.trim().toLowerCase()),
        ),
    );
  const item = products.find((i) => i.sku === sku) ?? products[0];
  const previous = periods.at(-1);
  const open = data.shifts.some((s) => !s.closedAt);
  const saved = () => notify(tr("تم حفظ التعديل", "Saved"));
  return (
    <section className="ops-area" onChange={() => notify("")}>
      {dialog}
      <details className="ops">
        <summary>
          <Warehouse />
          {tr("المخازن والتحويلات", "Warehouses and transfers")}
        </summary>
        {owner && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              const form = e.currentTarget;
              submit(
                {
                  control: "warehouse",
                  name: String(new FormData(form).get("name")),
                },
                () => {
                  form.reset();
                  saved();
                },
              );
            }}
          >
            <label>
              {tr("اسم مخزن جديد", "New warehouse")}
              <input required name="name" maxLength={60} />
            </label>
            <button disabled={busy}>{tr("إضافة مخزن", "Add warehouse")}</button>
          </form>
        )}
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (!item) return;
            const quantity = Number(new FormData(e.currentTarget).get("qty"));
            ask({
              kind: "count",
              title: tr("تأكيد التحويل", "Confirm transfer"),
              description:
                item.name +
                " × " +
                quantity +
                " • " +
                warehouses[from] +
                tr(" إلى ", " to ") +
                warehouses[to],
              label: tr("تأكيد النقل", "Confirm move"),
              accept: () =>
                submit(
                  { control: "transfer", sku: item.sku, from, to, quantity },
                  () => {
                    saved();
                    pick("");
                  },
                ),
            });
          }}
        >
          <label>
            {tr("من مخزن", "From warehouse")}
            <select
              value={from}
              onChange={(e) => {
                const n = Number(e.target.value);
                source(n);
                if (n === to) dest(from);
                pick("");
                search("");
              }}
            >
              {warehouses.map((w, i) => (
                <option key={w} value={i}>
                  {w}
                </option>
              ))}
            </select>
          </label>
          <label>
            {tr("إلى مخزن", "To warehouse")}
            <select value={to} onChange={(e) => dest(Number(e.target.value))}>
              {warehouses.map(
                (w, i) =>
                  i !== from && (
                    <option key={w} value={i}>
                      {w}
                    </option>
                  ),
              )}
            </select>
          </label>
          <label>
            {tr("بحث في رصيد المخزن", "Find warehouse stock")}
            <input
              value={query}
              onChange={(e) => {
                search(e.target.value);
                pick("");
              }}
            />
          </label>
          <label>
            {tr("الصنف والرصيد", "Product and stock")}
            <select
              value={item?.sku ?? ""}
              onChange={(e) => pick(e.target.value)}
            >
              {products.map((i) => (
                <option key={i.sku} value={i.sku}>
                  {i.name} • {i.available} {i.unit}
                </option>
              ))}
            </select>
          </label>
          {!item && (
            <small>{tr("مفيش رصيد مطابق.", "No matching stock.")}</small>
          )}
          <label>
            {tr("كمية التحويل", "Transfer quantity")}
            <input
              key={from + ":" + item?.sku + ":" + item?.available}
              type="number"
              name="qty"
              required
              step={item?.unit === "KG" ? ".001" : 1}
              min={item?.unit === "KG" ? ".001" : 1}
              max={item?.available}
            />
          </label>
          <button disabled={busy || !item || from === to || !warehouses[to]}>
            {tr("نقل المخزون", "Move stock")}
          </button>
        </form>
        {from > 0 &&
          item &&
          ops.stock
            .filter((s) => s.warehouse === from && s.sku === item.sku)
            .map((s, i) => {
              const line =
                s.receipt == null
                  ? null
                  : data.purchases[s.receipt]?.lines.find(
                      (l) => l.sku === s.sku,
                    );
              return (
                <div key={i}>
                  {line?.batch || tr("بدون تشغيلة", "No batch")} •{" "}
                  {line?.expiry || tr("بدون تاريخ", "No expiry")} • {s.quantity}{" "}
                  {item.unit}
                </div>
              );
            })}
        {ops.transfers
          .slice(-10)
          .reverse()
          .map((m, i) => (
            <p key={i}>
              {when(m.at)} • {m.sku} × {m.quantity} • {warehouses[m.from]}{" "}
              {tr("إلى", "to")} {warehouses[m.to]} • {m.by}
            </p>
          ))}
      </details>
      {owner && (
        <details className="ops">
          <summary>
            <Settings2 />
            {tr("بيانات النشاط والضريبة", "Business and tax")}
          </summary>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              const f = new FormData(e.currentTarget);
              submit(
                {
                  control: "profile",
                  name: String(f.get("name")),
                  rate: Number(f.get("rate")),
                },
                saved,
              );
            }}
          >
            <label>
              {tr("اسم النشاط على الفاتورة", "Business on receipt")}
              <input name="name" maxLength={80} defaultValue={profile.name} />
            </label>
            <label>
              {tr("نسبة الضريبة المشمولة %", "Included tax %")}
              <input
                name="rate"
                type="number"
                required
                step=".01"
                min="0"
                max="100"
                defaultValue={profile.rate}
              />
            </label>
            <small>
              {tr(
                "السعر شامل الضريبة. التغيير للفواتير الجديدة فقط.",
                "Prices include tax. Only new receipts change.",
              )}
            </small>
            <button disabled={busy}>
              {tr("حفظ بيانات النشاط", "Save business settings")}
            </button>
          </form>
        </details>
      )}
      {owner && (
        <details className="ops">
          <summary>
            <BookLock />
            {tr(
              "إقفال الفترة وأرصدة الآجل",
              "Period close and credit balances",
            )}
          </summary>
          <p>
            {open
              ? tr("اقفل كل الورديات الأول.", "Close all shifts first.")
              : tr(
                  "هنحفظ الأرصدة ونبدأ فترة جديدة بنفس المديونيات.",
                  "Balances will carry into the new period.",
                )}
          </p>
          <p>
            {tr("صافي المبيعات منذ آخر إقفال ", "Sales since last close ")}
            {amount(data.sales - (previous?.salesToDate ?? 0))} •{" "}
            {tr("ضريبة مشمولة ", "Included tax ")}
            {amount(ops.taxToDate - (previous?.taxToDate ?? 0))}
          </p>
          <button
            disabled={busy || open}
            onClick={() =>
              ask({
                kind: "cash",
                title: tr("إقفال الفترة الآن؟", "Close this period now?"),
                description: tr(
                  "كشف الإقفال نهائي. المرتجعات اللاحقة تتحسب في الفترة الجديدة.",
                  "Statements are final. Later refunds affect the next period.",
                ),
                label: tr("تأكيد الإقفال", "Confirm close"),
                accept: () => submit({ control: "close" }, saved),
              })
            }
          >
            {tr("إقفال الفترة", "Close period")}
          </button>
          {periods
            .slice()
            .reverse()
            .map((p) => (
              <details key={p.at}>
                <summary>
                  {when(p.at)} • {tr("صافي البيع", "Net sales")}{" "}
                  {amount(p.netSales)} • {tr("ضريبة", "Tax")} {amount(p.tax)}
                </summary>
                {p.balances.map((b, i) => (
                  <p key={i}>
                    {b.name} •{" "}
                    {b.supplier
                      ? tr("عليك", "Payable")
                      : tr("ليك", "Receivable")}{" "}
                    {amount(b.balance)}
                  </p>
                ))}
              </details>
            ))}
        </details>
      )}
      {message && <p role="status">{message}</p>}
    </section>
  );
}
