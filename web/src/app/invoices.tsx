import { Brand } from "./brand";
import { lineCents, normalQty } from "./amounts";
import { tr } from "./language";
import { persistent } from "./store-mode";
import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { useConfirmation } from "./confirmation";
import { useScreenField } from "./resume";
import type { Account } from "./accounts";
import { ReceiptText, Search, Undo2, Printer, Plus, Minus } from "lucide-react";

type Line = {
  sku: string;
  name: string;
  unit: string;
  price: number;
  quantity: number;
  grossValue?: number;
  refundValue?: number;
  returned: number;
  unitCost: number | null;
  damaged: number;
};
export type Invoice = {
  card: boolean;
  cardPart?: number;
  profile?: { name: string; rate: number } | null;
  tax?: number;
  soldBy: string | null;
  number: number;
  createdAt: string;
  total: number;
  refunded: number;
  accountName: string | null;
  accountId: number | null;
  outstanding: number;
  due: string | null;
  lines: Line[];
};
export type Refund = {
  number: number;
  restock: boolean;
  lines: { sku: string; quantity: number }[];
};
type Props = {
  history?: {
    version: string;
    employee: string | null;
    load: (params: {
      before?: number;
      limit: number;
      mode: string;
      search: string;
    }) => Promise<Invoice[]>;
  };
  cashier: boolean;
  invoices: Invoice[];
  accounts: Account[];
  busy: boolean;
  blocked: boolean;
  checkout: (credit: boolean) => void;
  submit: (refund: Refund, done: () => void) => void;
};
const cash = (v: number) => v.toFixed(2) + tr(" ج.م", " EGP");
const date = (v: string) =>
  new Date(v).toLocaleString(tr("ar-EG-u-nu-latn", "en-GB"), {
    month: "short",
    day: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
const code = (n: number) => "#" + String(n).padStart(4, "0");

export function Invoices({
  invoices,
  accounts,
  checkout,
  history,
  ...props
}: Props) {
  const [query, search] = useScreenField<string>("invoiceSearch", "");
  const [mode, filter] = useScreenField<string>("invoiceMode", "all");
  const owner = (i: Invoice) => {
    if (i.cardPart) return tr("نقدي + بطاقة", "Cash + card");
    if (!i.accountId) return i.card ? tr("بطاقة", "Card") : tr("نقدي", "Cash");
    const kind = accounts.find((a) => a.id === i.accountId)?.kind;
    return (
      tr("آجل • ", "Credit • ") +
      (kind === "company" ? tr("شركة", "Company") : tr("عميل", "Customer")) +
      " • " +
      i.accountName +
      " (#" +
      i.accountId +
      ")"
    );
  };
  const [number, choose] = useScreenField<number | null>("invoiceNumber", null);
  const [cursors, setCursors] = useState<number[]>([]);
  const before = cursors.at(-1);
  const page = useQuery({
    queryKey: [
      "invoice-page",
      history?.version,
      history?.employee,
      before,
      mode,
      query,
    ],
    enabled: !!history,
    queryFn: () => history!.load({ before, limit: 51, mode, search: query }),
    retry: false,
    gcTime: 0,
  });
  const matches = history
    ? (page.data ?? []).slice(0, 50)
    : invoices
        .slice()
        .reverse()
        .filter(
          (i) =>
            mode === "all" ||
            (mode === "credit"
              ? !!i.accountId
              : mode === "due"
                ? i.outstanding > 0
                : mode === "card"
                  ? i.card
                  : !i.accountId && (!i.card || !!i.cardPart)),
        )
        .filter((i) =>
          [
            code(i.number),
            i.accountName ?? "",
            i.soldBy ?? "",
            ...i.lines.flatMap((l) => [l.name, l.sku]),
          ].some((s) => s.toLowerCase().includes(query.toLowerCase().trim())),
        );
  const current = matches.find((i) => i.number === number) ?? matches[0];
  return (
    <>
      <div className="invoice-actions print:hidden">
        <button
          className="primary"
          disabled={props.busy}
          onClick={() => checkout(false)}
        >
          <Plus size={18} />
          {tr(" فاتورة نقدي", " Cash invoice")}
        </button>
        {!props.cashier && (
          <button
            className="primary"
            disabled={props.busy}
            onClick={() => checkout(true)}
          >
            <Plus size={18} />
            {tr(" فاتورة آجل", " Credit invoice")}
          </button>
        )}
      </div>
      {!history && !invoices.length ? (
        <section className="panel empty">
          <ReceiptText size={40} />
          <b>
            {persistent
              ? tr("لسه مفيش فواتير", "No invoices yet")
              : tr(
                  "لسه مفيش فواتير في الجلسة دي",
                  "No invoices in this session yet",
                )}
          </b>
          <p>
            {tr(
              "اختار نوع الفاتورة فوق عشان تبدأ أول عملية بيع.",
              "Choose a payment type above to start your first sale.",
            )}
          </p>
        </section>
      ) : (
        <div className="ledger">
          <section className="panel min-w-0">
            <label>
              <Search size={19} />
              <input
                aria-label={tr("بحث الفواتير", "Search invoices")}
                placeholder={tr(
                  "رقم الفاتورة أو الاسم أو الصنف",
                  "Invoice number, name or product",
                )}
                value={query}
                disabled={props.busy}
                maxLength={120}
                onChange={(e) => {
                  setCursors([]);
                  search(e.target.value);
                }}
              />
            </label>
            {!props.cashier && (
              <select
                className="w-full mt-2"
                aria-label={tr("تصفية الفواتير", "Filter invoices")}
                disabled={props.busy}
                value={mode}
                onChange={(e) => {
                  setCursors([]);
                  filter(e.target.value);
                }}
              >
                <option value="all">{tr("كل الفواتير", "All invoices")}</option>
                <option value="cash">{tr("نقدي", "Cash")}</option>
                <option value="card">{tr("بطاقة", "Card")}</option>
                <option value="credit">{tr("آجل", "Credit")}</option>
                <option value="due">
                  {tr("عليها مبلغ مستحق", "Outstanding")}
                </option>
              </select>
            )}
            {history && (
              <div className="flex gap-3 my-3 items-center justify-between print:hidden">
                <button
                  className="badge"
                  disabled={!cursors.length || props.busy}
                  onClick={() => setCursors((c) => c.slice(0, -1))}
                >
                  {tr("الأحدث", "Newer")}
                </button>
                <span>{cursors.length + 1}</span>
                <button
                  className="badge"
                  disabled={(page.data?.length ?? 0) <= 50 || props.busy}
                  onClick={() => setCursors((c) => [...c, matches[49].number])}
                >
                  {tr("الأقدم", "Older")}
                </button>
              </div>
            )}
            <div className="invoice-list" key={before}>
              {matches.map((i) => (
                <button
                  key={i.number}
                  disabled={props.busy}
                  aria-pressed={i === current}
                  onClick={() => choose(i.number)}
                >
                  <b>
                    {tr("فاتورة ", "Invoice ")}
                    <bdi>{code(i.number)}</bdi>
                  </b>
                  <small>{date(i.createdAt)}</small>
                  <strong>{cash(i.total - i.refunded)}</strong>
                  <small className="wrap-anywhere">{owner(i)}</small>
                  {i.accountId && (
                    <small>
                      {i.outstanding
                        ? tr("متبقي ", "Remaining ") + cash(i.outstanding)
                        : tr("لا يوجد مبلغ مستحق", "Paid in full")}
                    </small>
                  )}
                  <small>
                    {i.refunded === 0
                      ? null
                      : i.refunded === i.total
                        ? tr("مرتجع كامل", "Fully returned")
                        : tr("مرتجع جزئي", "Partially returned")}
                  </small>
                </button>
              ))}
              {history && page.isPending ? (
                <p>{tr("جاري التحميل…", "Loading…")}</p>
              ) : history && page.isError ? (
                <p role="alert">
                  {tr(
                    "حدّث بيانات المتجر لعرض الفواتير.",
                    "Refresh store data to view invoices.",
                  )}
                </p>
              ) : (
                !matches.length && (
                  <p>{tr("لا توجد فاتورة مطابقة.", "No matching invoice.")}</p>
                )
              )}
            </div>
          </section>
          {current && (
            <Details
              key={current.createdAt + current.number}
              invoice={current}
              owner={owner(current)}
              {...props}
            />
          )}
        </div>
      )}
    </>
  );
}

function Details({
  cashier,
  invoice,
  owner,
  busy,
  blocked,
  submit,
}: Pick<Props, "busy" | "blocked" | "submit" | "cashier"> & {
  invoice: Invoice;
  owner: string;
}) {
  const [qty, set] = useState<Record<string, number>>({});
  const [restock, change] = useState(true);
  const { ask, dialog } = useConfirmation();
  const [notice, tell] = useState("");
  const lines = invoice.lines
    .filter((l) => qty[l.sku] > 0)
    .map((l) => ({ sku: l.sku, quantity: qty[l.sku] }));
  const amount =
    invoice.lines.reduce(
      (n, l) =>
        n +
        lineCents(l.price, l.returned + (qty[l.sku] ?? 0)) -
        lineCents(l.price, l.returned),
      0,
    ) / 100;
  const offset = Math.min(invoice.outstanding, amount);
  const cashBack = invoice.cardPart
    ? Math.max(
        0,
        Math.min(
          Math.round(amount * 100),
          Math.round(
            (invoice.total - invoice.cardPart - invoice.refunded) * 100,
          ),
        ),
      ) / 100
    : 0;
  const explanation = invoice.cardPart
    ? tr("رد نقدي ", "Cash refund ") +
      cash(cashBack) +
      tr(" • للبطاقة ", " • to card ") +
      cash(amount - cashBack)
    : offset > 0
      ? tr("خصم ", "Deduct ") +
        cash(offset) +
        tr(" من الآجل", " from the balance") +
        (amount > offset
          ? tr(" ورد ", " and refund ") +
            cash(amount - offset) +
            tr(" نقدًا", " in cash")
          : "")
      : tr("رد ", "Refund ") +
        cash(amount) +
        (invoice.card ? tr(" للبطاقة", " to card") : "");
  function confirmRefund() {
    const message =
      (invoice.card && amount > cashBack
        ? tr(
            "بعد تأكيد الرد على جهاز الدفع الخارجي، هل تريد تسجيل ",
            "After confirming the refund on the external terminal, record ",
          )
        : "") +
      explanation +
      (restock
        ? tr(" وإعادة الكمية للمخزون؟", " and restock the items?")
        : tr(" دون إعادة الكمية للمخزون؟", " without restocking?"));
    ask({
      kind: "refund",
      title:
        tr("تأكيد مرتجع الفاتورة ", "Confirm return for invoice ") +
        code(invoice.number),
      description: message,
      label: tr("تأكيد المرتجع", "Confirm return"),
      accept: () =>
        submit({ number: invoice.number, lines, restock }, () => {
          set({});
          tell(
            tr("تم ", "Recorded • ") +
              explanation +
              (restock
                ? tr(" وإعادة الكمية للمخزون", " and return items to stock")
                : tr(" دون تغيير المخزون", " without changing stock")),
          );
        }),
    });
  }
  return (
    <section className="panel ticket">
      {dialog}
      <div className="flex flex-wrap justify-between items-center">
        <h2>
          <ReceiptText />
          {tr(" فاتورة ", " Invoice ")}
          <bdi>{code(invoice.number)}</bdi>
        </h2>
        <button
          className="flex items-center gap-2"
          onClick={() => window.print()}
        >
          <Printer size={18} />
          {tr(" طباعة", " Print")}
        </button>
      </div>
      <Brand />
      <small>
        {persistent
          ? tr("إيصال بيع", "Sales receipt")
          : tr("فاتورة تجريبية", "Demo invoice")}{" "}
        • {date(invoice.createdAt)}
      </small>
      {invoice.soldBy && (
        <p>
          {tr("البائع • ", "Seller • ")}
          <bdi>{invoice.soldBy}</bdi>
        </p>
      )}
      <p className="mt-3 font-bold wrap-anywhere">{owner}</p>
      {invoice.lines.map((l) => {
        const max = normalQty(l.quantity - l.returned);
        const n = qty[l.sku] ?? 0;
        function adjust(value: number) {
          tell("");
          set({ ...qty, [l.sku]: value });
        }
        return (
          <div className="sold" key={l.sku}>
            <div>
              <b>{l.name}</b>
              <small className="block">
                {l.sku} · {l.quantity}{" "}
                {l.unit === "KG" ? tr("كجم", "kg") : tr("قطعة", "pc")} ×{" "}
                {cash(l.price)}
              </small>
              {l.returned > 0 && (
                <small>
                  {tr("تم إرجاع ", "Returned ")}
                  {l.returned}
                  {tr(" من ", " of ")}
                  {l.quantity}
                </small>
              )}
            </div>
            <strong>{cash(lineCents(l.price, l.quantity) / 100)}</strong>
            {!cashier && max > 0 && (
              <div className="adjust">
                <small>{tr("كمية الإرجاع", "Return quantity")}</small>
                <button
                  disabled={busy || !n}
                  aria-label={
                    tr("تقليل إرجاع ", "Decrease return quantity ") + l.name
                  }
                  onClick={() => adjust(normalQty(Math.max(0, n - 1)))}
                >
                  <Minus size={16} />
                </button>
                {l.unit === "KG" ? (
                  <input
                    type="number"
                    aria-label={tr("وزن المرتجع ", "Return weight ") + l.name}
                    style={{ width: 78 }}
                    step=".001"
                    min="0"
                    max={max}
                    disabled={busy}
                    value={n}
                    onChange={(e) => {
                      if (e.target.validity.valid)
                        adjust(Number(e.target.value));
                    }}
                  />
                ) : (
                  n
                )}
                <button
                  disabled={busy || n >= max}
                  aria-label={
                    tr("زيادة إرجاع ", "Increase return quantity ") + l.name
                  }
                  onClick={() => adjust(normalQty(Math.min(max, n + 1)))}
                >
                  <Plus size={16} />
                </button>
                <button
                  disabled={busy || n === max}
                  onClick={() => adjust(max)}
                >
                  {tr("الكل", "All")}
                </button>
              </div>
            )}
          </div>
        );
      })}
      <div className="flex justify-between">
        {invoice.profile?.name && <strong>{invoice.profile.name}</strong>}
        {tr("إجمالي البيع ", "Gross sales ")}
        <b>{cash(invoice.total)}</b>
        {!!invoice.cardPart && (
          <small>
            {tr("نقدي ", "Cash ")}
            {cash(invoice.total - invoice.cardPart)} • {tr("بطاقة ", "Card ")}
            {cash(invoice.cardPart)}
          </small>
        )}
      </div>
      <div className="flex justify-between">
        {tr("قيمة المرتجعات ", "Returns ")}
        <b>{cash(invoice.refunded)}</b>
      </div>
      {!!invoice.profile?.rate && (
        <div className="flex justify-between">
          <span>
            {tr("ضريبة ضمن الصافي", "Tax included in net")}{" "}
            {invoice.profile.rate}%
          </span>
          <b>{cash(invoice.tax ?? 0)}</b>
        </div>
      )}
      <div className="total mt-3">
        {tr("الصافي ", "Net ")}
        <b>{cash(invoice.total - invoice.refunded)}</b>
      </div>
      {invoice.accountName && (
        <div className="mb-4">
          <p>
            {tr("المدفوع بعد التسويات •", "Paid after adjustments •")}{" "}
            {cash(invoice.total - invoice.refunded - invoice.outstanding)}
          </p>
          <b>
            {tr("المتبقي على الحساب • ", "Outstanding balance • ")}
            {cash(invoice.outstanding)}
          </b>
          {invoice.outstanding > 0 && invoice.due && (
            <p>
              {tr("تاريخ الاستحقاق • ", "Due date • ")}
              {invoice.due}
            </p>
          )}
        </div>
      )}
      {notice && (
        <p role="status" className="badge mb-3">
          {notice}
        </p>
      )}
      {lines.length > 0 && (
        <div className="refund">
          <select
            aria-label={tr("حالة المرتجع", "Return condition")}
            disabled={busy}
            value={restock ? "good" : "bad"}
            onChange={(e) => change(e.target.value === "good")}
          >
            <option value="good">
              {tr("صالح للبيع • إعادة للمخزون", "Resalable • Restock")}
            </option>
            <option value="bad">
              {tr("تالف • بدون إعادة للمخزون", "Damaged • Do not restock")}
            </option>
          </select>
          <button
            className="primary"
            disabled={busy || blocked}
            onClick={confirmRefund}
          >
            <Undo2 size={19} /> {explanation}
          </button>
        </div>
      )}
    </section>
  );
}
