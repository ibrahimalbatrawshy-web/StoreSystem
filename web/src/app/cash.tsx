import { HistoryPages } from "./history-pages";
import { tr } from "./language";
import { useState } from "react";
import {
  ArrowDownLeft,
  ArrowUpRight,
  Wallet,
  ClipboardCheck,
  History,
} from "lucide-react";
import { useConfirmation } from "./confirmation";

const labels = () => ({
  sale: tr("بيع نقدي", "Cash sale"),
  advance: tr("مقدم بيع آجل", "Credit sale deposit"),
  refund: tr("مرتجع نقدي", "Cash refund"),
  collection: tr("تحصيل من عميل", "Customer payment"),
  purchase: tr("دفع عند الاستلام", "Payment on receipt"),
  supplierRefund: tr("استرداد من مورد", "Supplier refund"),
  supplier: tr("سداد لمورد", "Supplier payment"),
  expense: tr("مصروف", "Expense"),
  deposit: tr("إيداع", "Deposit"),
});
type Movement = {
  kind: keyof ReturnType<typeof labels>;
  amount: number;
  reference: string;
  at: string;
};
export type Shift = {
  drawer?: string;
  number: number;
  opening: number;
  openedAt: string;
  closedAt: string | null;
  counted: number | null;
  difference: number | null;
  expected: number;
  inflow: number;
  outflow: number;
  movements: Movement[];
};
export type CashCommand = {
  drawer?: string;
  cashAction: "open" | "close" | "expense" | "deposit";
  amount: number;
  note?: string;
};
type Props = {
  drawers?: string[];
  shifts: Shift[];
  demoOpening: number;
  busy: boolean;
  submit: (command: CashCommand, done: () => void) => void;
};
const cash = (n: number) => n.toFixed(2) + tr(" ج.م", " EGP");
const time = (at: string) =>
  new Date(at).toLocaleString(tr("ar-EG", "en-GB"), {
    dateStyle: "short",
    timeStyle: "short",
  });
const difference = (n: number) =>
  n === 0
    ? tr("مطابق", "Balanced")
    : (n > 0 ? tr("زيادة ", "Surplus ") : tr("عجز ", "Shortage ")) +
      cash(Math.abs(n));

function Movements({ shift }: { shift: Shift }) {
  return (
    <div className="cash-log">
      <HistoryPages rows={shift.movements}>
        {(m, i) => {
          const Icon = m.amount > 0 ? ArrowDownLeft : ArrowUpRight;
          return (
            <div key={shift.movements.length - i} className="cash-entry">
              <span className={m.amount > 0 ? "badge" : "warn"}>
                <Icon size={18} aria-hidden />
              </span>
              <div>
                <b>{labels()[m.kind]}</b> · <bdi>{m.reference}</bdi>
                <small className="block">{time(m.at)}</small>
              </div>
              <b dir="ltr">
                {m.amount > 0 ? "+" : ""}
                {cash(m.amount)}
              </b>
            </div>
          );
        }}
      </HistoryPages>
      <div className="cash-entry">
        <Wallet size={19} />
        <div>
          {tr("رصيد البداية", "Opening balance")}
          <small className="block">{time(shift.openedAt)}</small>
        </div>
        <b>{cash(shift.opening)}</b>
      </div>
    </div>
  );
}

export function CashDesk(props: Props) {
  const [drawer, select] = useState("");
  const drawers = Array.from(
    new Set([
      ...(props.drawers ?? []),
      ...props.shifts.map((s) => s.drawer ?? "").filter(Boolean),
    ]),
  );
  const selected = drawers.includes(drawer) ? drawer : "";
  return (
    <>
      {drawers.length > 0 && (
        <label className="panel flex items-center gap-3 mb-3">
          {tr("درج الخزينة", "Cash drawer")}
          <select
            disabled={props.busy}
            value={selected}
            onChange={(e) => select(e.target.value)}
          >
            <option value="">{tr("الدرج الرئيسي", "Main drawer")}</option>
            {drawers.map((name) => (
              <option key={name} value={name}>
                {name}
              </option>
            ))}
          </select>
        </label>
      )}
      <Drawer
        key={selected}
        {...props}
        shifts={props.shifts.filter((s) => (s.drawer ?? "") === selected)}
        submit={(command, done) =>
          props.submit({ ...command, drawer: selected }, done)
        }
      />
    </>
  );
}

function Drawer({ shifts, demoOpening, busy, submit }: Props) {
  const last = shifts.at(-1);
  const active = last && !last.closedAt ? last : null;
  const history = shifts.filter((s) => s.closedAt);
  const { ask, dialog } = useConfirmation();
  const [mode, setMode] = useState<"expense" | "deposit">("expense");
  const [amount, setAmount] = useState("");
  const [counted, setCounted] = useState("");
  const [notice, tell] = useState("");
  const excess = mode === "expense" && Number(amount) > (active?.expected ?? 0);
  const gap =
    active && counted !== ""
      ? (Math.round(Number(counted) * 100) -
          Math.round(active.expected * 100)) /
        100
      : null;
  return (
    <div className="books cash-desk">
      {dialog}
      {notice && (
        <p role="status" className="badge">
          {notice}
        </p>
      )}
      {!active ? (
        <section className="panel">
          <h2>
            <Wallet />
            {tr("فتح وردية جديدة", "Open a new shift")}
          </h2>
          <p>
            {last
              ? tr(
                  "الوردية السابقة اتقفلت. اكتب النقد الموجود في الدرج لبدء وردية جديدة.",
                  "The previous shift is closed. Enter the cash in the drawer to begin.",
                )
              : demoOpening === 0
                ? tr(
                    "اكتب المبلغ الفعلي في الدرج. لازم تفتح الوردية قبل تسجيل أي حركة نقدية.",
                    "Enter the actual cash in the drawer. Open a shift before recording cash transactions.",
                  )
                : tr(
                    "اختار رصيد البداية، أو ابدأ مباشرة من الكاشير. أول حركة نقدية هتفتح وردية تلقائيًا برصيد تجريبي ",
                    "Set an opening balance or go straight to checkout. The first cash transaction opens a demo shift with ",
                  ) +
                  cash(demoOpening) +
                  "."}
          </p>
          <form
            className="book-form"
            onSubmit={(e) => {
              e.preventDefault();
              const amount = Number(
                new FormData(e.currentTarget).get("opening"),
              );
              submit({ cashAction: "open", amount }, () =>
                tell(
                  tr("تم فتح الوردية برصيد ", "Shift opened with ") +
                    cash(amount),
                ),
              );
            }}
          >
            <label>
              {tr("رصيد البداية", "Opening balance")}
              <input
                required
                disabled={busy}
                type="number"
                step=".01"
                min="0"
                max="999999999.99"
                name="opening"
                placeholder="0.00"
              />
            </label>
            <button className="primary" disabled={busy}>
              {tr("فتح الوردية", "Open shift")}
            </button>
          </form>
        </section>
      ) : (
        <>
          <div className="cash-overview">
            <div>
              <span>
                {tr("وردية رقم ", "Shift no. ")}
                {active.number}
                {tr(" • الرصيد المتوقع", " • Expected cash")}
              </span>
              <strong>{cash(active.expected)}</strong>
              <small>
                {tr("رصيد البداية ", "Opening balance ")}
                {cash(active.opening)}
              </small>
            </div>
            <div>
              <span>{tr("وارد نقدي", "Cash in")}</span>
              <strong>{cash(active.inflow)}</strong>
              <small>
                {tr("بيع وتحصيل وإيداعات", "Sales, collections and deposits")}
              </small>
            </div>
            <div>
              <span>{tr("صادر نقدي", "Cash out")}</span>
              <strong>{cash(active.outflow)}</strong>
              <small>
                {tr(
                  "مشتريات وسداد ومرتجعات ومصروفات",
                  "Purchases, payments, refunds and expenses",
                )}
              </small>
            </div>
          </div>
          <div className="cash-actions">
            <section className="panel">
              <h2>
                <Wallet />
                {tr("حركة نقدية", "Cash transaction")}
              </h2>
              <form
                className="book-payment"
                onSubmit={(e) => {
                  e.preventDefault();
                  const form = e.currentTarget;
                  const note = String(new FormData(form).get("note")).trim();
                  if (excess || !note) return;
                  const label =
                    mode === "expense"
                      ? tr("المصروف", "expense")
                      : tr("الإيداع", "deposit");
                  ask({
                    kind: "cash",
                    title: tr("تسجيل ", "Record ") + label + "؟",
                    description: note + " • " + cash(Number(amount)),
                    label: tr("تأكيد ", "Confirm ") + label,
                    accept: () =>
                      submit(
                        { cashAction: mode, amount: Number(amount), note },
                        () => {
                          tell(
                            tr("تم تسجيل ", "Recorded ") +
                              label +
                              tr(" بقيمة ", " for ") +
                              cash(Number(amount)),
                          );
                          setAmount("");
                          (
                            form.elements.namedItem("note") as HTMLInputElement
                          ).value = "";
                        },
                      ),
                  });
                }}
              >
                <select
                  aria-label={tr("نوع الحركة", "Transaction type")}
                  value={mode}
                  disabled={busy}
                  onChange={(e) => {
                    setMode(
                      e.target.value === "expense" ? "expense" : "deposit",
                    );
                    tell("");
                  }}
                >
                  <option value="expense">{tr("مصروف", "Expense")}</option>
                  <option value="deposit">
                    {tr("إيداع نقدي", "Cash deposit")}
                  </option>
                </select>
                <label>
                  {tr("الوصف", "Description")}
                  <input
                    name="note"
                    required
                    pattern=".*\S.*"
                    disabled={busy}
                    maxLength={120}
                    placeholder={
                      mode === "expense"
                        ? tr("مثلاً توصيل بضاعة", "e.g. delivery charge")
                        : tr("مثلاً تغذية الخزينة", "e.g. cash float")
                    }
                  />
                </label>
                <label>
                  {tr("المبلغ", "Amount")}
                  <input
                    value={amount}
                    disabled={busy}
                    onChange={(e) => setAmount(e.target.value)}
                    type="number"
                    min=".01"
                    max="999999999.99"
                    step=".01"
                    required
                    placeholder="0.00"
                  />
                </label>
                {excess && (
                  <p role="alert" className="text-red-700">
                    {tr(
                      "المصروف أكبر من الرصيد المتاح.",
                      "Expense exceeds available cash.",
                    )}
                  </p>
                )}
                <button disabled={busy || excess} className="primary">
                  {mode === "expense"
                    ? tr("تسجيل مصروف", "Record expense")
                    : tr("تسجيل إيداع", "Record deposit")}
                </button>
              </form>
            </section>
            <section className="panel">
              <h2>
                <ClipboardCheck />
                {tr("إقفال الوردية", "Close shift")}
              </h2>
              <p>
                {tr(
                  "عدّ النقد الموجود في الدرج وسجّل المبلغ الفعلي قبل الإقفال.",
                  "Count the cash in the drawer and enter the actual amount before closing.",
                )}
              </p>
              <form
                className="book-payment"
                onSubmit={(e) => {
                  e.preventDefault();
                  if (gap === null) return;
                  ask({
                    kind: "cash",
                    title:
                      tr("إقفال الوردية رقم ", "Close shift no. ") +
                      active.number +
                      "؟",
                    description:
                      tr("المتوقع ", "Expected ") +
                      cash(active.expected) +
                      tr(" والفعلي ", " Actual ") +
                      cash(Number(counted)) +
                      " • " +
                      difference(gap) +
                      tr(
                        ". بعد الإقفال مش هتقدر تعدّل الوردية.",
                        ". Closed shifts cannot be edited.",
                      ),
                    label: tr("تأكيد الإقفال", "Confirm closing"),
                    accept: () =>
                      submit(
                        { cashAction: "close", amount: Number(counted) },
                        () => {
                          tell(
                            tr("تم إقفال الوردية • ", "Shift closed • ") +
                              difference(gap),
                          );
                          setCounted("");
                          setAmount("");
                          setMode("expense");
                        },
                      ),
                  });
                }}
              >
                <label>
                  {tr("الرصيد الفعلي", "Actual cash")}
                  <input
                    required
                    disabled={busy}
                    type="number"
                    step=".01"
                    max="9999999999999.99"
                    min="0"
                    value={counted}
                    onChange={(e) => setCounted(e.target.value)}
                    placeholder="0.00"
                  />
                </label>
                <output className={gap ? "warn" : "badge"}>
                  {gap === null
                    ? tr(
                        "الفرق هيظهر بعد إدخال الرصيد",
                        "Enter actual cash to see the difference",
                      )
                    : difference(gap)}
                </output>
                <button disabled={busy || gap === null} className="stockToggle">
                  {tr("إقفال الوردية", "Close shift")}
                </button>
              </form>
            </section>
          </div>
          <section className="panel">
            <h2>
              <History />
              {tr("حركات الوردية", "Shift transactions")}
            </h2>
            <Movements shift={active} />
          </section>
        </>
      )}
      {history.length > 0 && (
        <section className="panel">
          <h2>{tr("الورديات المقفولة", "Closed shifts")}</h2>
          <HistoryPages rows={history}>
            {(s) => (
              <details className="purchase-history" key={s.number}>
                <summary>
                  {tr("وردية رقم ", "Shift no. ")}
                  {s.number} • {time(s.closedAt!)} • {difference(s.difference!)}
                </summary>
                <p>
                  {tr("المتوقع ", "Expected ")}
                  {cash(s.expected)}
                  {tr(" • الفعلي ", " • Actual ")}
                  {cash(s.counted!)}
                </p>
                <Movements shift={s} />
              </details>
            )}
          </HistoryPages>
        </section>
      )}
    </div>
  );
}
