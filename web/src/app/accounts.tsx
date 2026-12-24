import { HistoryPages } from "./history-pages";
import { tr } from "./language";
import { useState } from "react";
import { useScreenField } from "./resume";
import { ArrowLeft, BookOpen, Wallet } from "lucide-react";

const kinds = () => ({
  customer: tr("عميل", "Customer"),
  company: tr("شركة مشترية", "Business customer"),
  supplier: tr("شركة موردة", "Supplier"),
});
type Kind = keyof ReturnType<typeof kinds>;
type Entry = {
  type: "sale" | "debt" | "payment" | "return" | "purchase";
  reference: string;
  amount: number;
  createdAt: string;
  due: string | null;
};
export type Account = {
  id: number;
  kind: Kind;
  name: string;
  balance: number;
  creditLimit: number | null;
  limitChanges: {
    previous: number | null;
    current: number | null;
    at: string;
  }[];
  entries: Entry[];
};
export type Command =
  | { action: "setLimit"; accountId: number; creditLimit: number }
  | { action: "removeLimit"; accountId: number }
  | { action: "create"; kind: Kind; name: string }
  | {
      action: "payment" | "debt";
      oldestFirst?: boolean;
      accountId: number;
      reference: string;
      amount: number;
      due?: string;
    };
type Props = {
  accounts: Account[];
  busy: boolean;
  submit: (command: Command, done: (accounts: Account[]) => void) => void;
  sell: (id: number) => void;
};
const cash = (n: number) => n.toFixed(2) + tr(" ج.م", " EGP");
const limitText = (n: number | null) =>
  n == null ? tr("بدون حد", "Unlimited") : cash(n);
export function availableCredit(account: Account) {
  return account.creditLimit == null
    ? null
    : Math.max(
        0,
        Math.round(account.creditLimit * 100) -
          Math.round(account.balance * 100),
      ) / 100;
}
const today = () => new Date().toLocaleDateString("sv-SE");
export function openEntries(account: Account) {
  const balances = new Map<string, number>();
  for (const e of account.entries)
    balances.set(
      e.reference,
      (balances.get(e.reference) ?? 0) + Math.round(e.amount * 100),
    );
  return account.entries
    .filter((e) => e.amount > 0)
    .map((e) => ({ ...e, left: (balances.get(e.reference) ?? 0) / 100 }))
    .filter((e) => e.left > 0);
}

export function Accounts({ accounts, busy, submit, sell }: Props) {
  const [id, select] = useScreenField<number>("account", 0);
  const [query, search] = useScreenField<string>("accountSearch", "");
  const filtered = accounts.filter((a) =>
    a.name.toLowerCase().includes(query.trim().toLowerCase()),
  );
  const current = filtered.find((a) => a.id === id) ?? filtered[0];
  const sum = (supplier: boolean) =>
    accounts
      .filter((a) => (a.kind === "supplier") === supplier)
      .reduce((n, a) => n + a.balance, 0);
  return (
    <div className="books">
      <div className="book-totals">
        <div>
          {tr("ليك عند العملاء والشركات", "Receivable from customers")}
          <strong>{cash(sum(false))}</strong>
        </div>
        <div>
          {tr("عليك للشركات المورّدة", "Payable to suppliers")}
          <strong>{cash(sum(true))}</strong>
        </div>
      </div>
      <form
        className="book-form"
        onSubmit={(e) => {
          e.preventDefault();
          const form = e.currentTarget;
          const values = new FormData(form);
          submit(
            {
              action: "create",
              kind: values.get("kind") as Kind,
              name: String(values.get("accountName")),
            },
            (next) => {
              search("");
              select(next[next.length - 1].id);
              form.reset();
            },
          );
        }}
      >
        <select aria-label={tr("نوع الحساب", "Account type")} name="kind">
          {Object.entries(kinds()).map(([key, value]) => (
            <option key={key} value={key}>
              {value}
            </option>
          ))}
        </select>
        <input
          name="accountName"
          aria-label={tr("اسم الحساب", "Account name")}
          placeholder={tr("اسم العميل أو الشركة", "Customer or company name")}
          required
          maxLength={80}
        />
        <button disabled={busy} className="primary">
          {tr("إضافة حساب", "Add account")}
        </button>
      </form>
      {!accounts.length ? (
        <section className="panel empty">
          <BookOpen size={40} />
          <b>{tr("ابدأ دفتر الآجل بأول حساب", "Start your credit ledger")}</b>
          <p>
            {tr(
              "اختار عميل أو شركة مشترية للبيع على الحساب، أو شركة مورّدة لتسجيل المبالغ اللي عليك.",
              "Choose a customer or business for credit sales, or a supplier to record what you owe.",
            )}
          </p>
        </section>
      ) : (
        <div className="ledger">
          <section className="panel">
            <label>
              <input
                placeholder={tr("ابحث بالاسم", "Search by name")}
                aria-label={tr("بحث الحسابات", "Search accounts")}
                value={query}
                disabled={busy}
                onChange={(e) => search(e.target.value)}
              />
            </label>
            <div className="invoice-list">
              {filtered.map((a) => (
                <button
                  key={a.id}
                  disabled={busy}
                  aria-pressed={current === a}
                  onClick={() => select(a.id)}
                >
                  <b>{a.name}</b>
                  <small>
                    {kinds()[a.kind]} • {cash(a.balance)}
                  </small>
                </button>
              ))}
              {!current && tr("مفيش حساب مطابق", "No matching accounts")}
            </div>
          </section>
          {current && (
            <Statement
              key={current.id}
              account={current}
              submit={submit}
              busy={busy}
              sell={sell}
            />
          )}
        </div>
      )}
    </div>
  );
}

function Statement({
  account,
  submit,
  busy,
  sell,
}: Omit<Props, "accounts"> & { account: Account }) {
  const supplier = account.kind === "supplier";
  const available = availableCredit(account);
  const [editing, edit] = useState(false);
  const [notice, tell] = useState("");
  const open = openEntries(account);
  const [ref, choose] = useState("");
  const fifo = open.length > 1 && !open.some((e) => e.reference === ref);
  const active = open.find((e) => e.reference === ref) ?? open[0];
  const names = {
    sale: tr("بيع آجل", "Credit sale"),
    payment: supplier ? tr("سداد", "Pay") : tr("تحصيل", "Collect"),
    debt: tr("مديونية مورد", "Supplier debt"),
    purchase: tr("فاتورة مشتريات", "Purchase invoice"),
    return: tr("خصم مرتجع", "Return credit"),
  };
  return (
    <section className="panel">
      <h2>
        <Wallet />
        {account.name}
      </h2>
      <p>
        {kinds()[account.kind]} •{" "}
        {supplier ? tr("عليك", "Payable") : tr("ليك", "Receivable")}{" "}
        <strong>{cash(account.balance)}</strong>
      </p>
      {supplier ? (
        <>
          <p className="mt-4">
            {tr(
              "لاستلام بضاعة استخدم «المشتريات». سجّل هنا الديون اليدوية فقط، من غير تغيير المخزون.",
              "Use Purchases to receive stock. Manual debts recorded here leave inventory unchanged.",
            )}
          </p>
          <form
            className="book-form"
            onSubmit={(e) => {
              e.preventDefault();
              const form = e.currentTarget;
              const d = new FormData(form);
              submit(
                {
                  action: "debt",
                  accountId: account.id,
                  reference: String(d.get("ref")),
                  amount: Number(d.get("amount")),
                  due: String(d.get("due")) || undefined,
                },
                () => {
                  form.reset();
                  tell(tr("تم تسجيل مديونية المورد", "Supplier debt recorded"));
                },
              );
            }}
          >
            <input
              aria-label={tr("رقم فاتورة المورد", "Supplier invoice number")}
              placeholder={tr("رقم فاتورة المورد", "Supplier invoice number")}
              required
              name="ref"
              maxLength={60}
            />
            <input
              aria-label={tr("المبلغ المستحق", "Amount due")}
              placeholder={tr("المتبقي بالجنيه", "Balance in EGP")}
              type="number"
              name="amount"
              min=".01"
              max="999999999.99"
              step=".01"
              required
            />
            <label>
              {tr("الاستحقاق", "Due date")}
              <input type="date" name="due" />
            </label>
            <button disabled={busy} className="primary">
              {tr("تسجيل مديونية", "Record debt")}
            </button>
          </form>
        </>
      ) : (
        <>
          {account.limitChanges && (
            <div className="credit-cap">
              <div className="flex flex-wrap justify-between gap-2">
                <b>{tr("الحد الائتماني", "Credit limit")}</b>
                <button
                  type="button"
                  className="underline"
                  disabled={busy}
                  onClick={() => edit(!editing)}
                >
                  {editing
                    ? tr("إلغاء", "Cancel")
                    : account.creditLimit == null
                      ? tr("تحديد حد", "Set limit")
                      : tr("تعديل الحد", "Edit limit")}
                </button>
              </div>
              {available == null ? (
                <p>
                  {tr(
                    "بدون حد • تقدر تحدد أقصى مديونية للحساب.",
                    "Unlimited • Set the maximum amount this account can owe.",
                  )}
                </p>
              ) : (
                <>
                  <p>
                    {tr("المتاح للآجل ", "Available credit ")}
                    <strong>{cash(available)}</strong>
                    {tr(" من", " of")} {cash(account.creditLimit!)}
                  </p>
                  <progress
                    aria-label={tr("المستخدم من الحد", "Credit used")}
                    value={
                      account.creditLimit
                        ? Math.min(1, account.balance / account.creditLimit)
                        : 1
                    }
                    max={1}
                  />
                  {available === 0 && (
                    <p className="text-red-800">
                      {tr(
                        "البيع الآجل متوقف على الحساب ده. تقدر تسجّل تحصيل أو تبيع نقدي.",
                        "Credit sales are paused for this account. You can still collect payments or sell for cash.",
                      )}
                    </p>
                  )}
                </>
              )}
              {editing && (
                <form
                  className="book-form"
                  onSubmit={(e) => {
                    e.preventDefault();
                    const creditLimit = Number(
                      new FormData(e.currentTarget).get("limit"),
                    );
                    if (creditLimit === account.creditLimit) {
                      edit(false);
                      return;
                    }
                    submit(
                      {
                        action: "setLimit",
                        accountId: account.id,
                        creditLimit,
                      },
                      () => {
                        edit(false);
                        tell(tr("تم حفظ الحد الائتماني", "Credit limit saved"));
                      },
                    );
                  }}
                >
                  <input
                    type="number"
                    name="limit"
                    aria-label={tr(
                      "الحد الائتماني بالجنيه",
                      "Credit limit in EGP",
                    )}
                    placeholder={tr("الحد بالجنيه", "Limit in EGP")}
                    min="0"
                    max="999999999.99"
                    step=".01"
                    defaultValue={account.creditLimit ?? ""}
                    required
                    disabled={busy}
                  />
                  <button className="primary" disabled={busy}>
                    {tr("حفظ الحد", "Save limit")}
                  </button>
                  {account.creditLimit != null && (
                    <button
                      type="button"
                      className="underline"
                      disabled={busy}
                      onClick={() =>
                        submit(
                          { action: "removeLimit", accountId: account.id },
                          () => {
                            edit(false);
                            tell(
                              tr(
                                "تم إلغاء الحد الائتماني",
                                "Credit limit removed",
                              ),
                            );
                          },
                        )
                      }
                    >
                      {tr("إلغاء الحد", "Remove limit")}
                    </button>
                  )}
                  <small className="basis-full!">
                    {tr(
                      "صفر يوقف الآجل. تخفيض الحد مش بيغيّر المديونية الحالية.",
                      "Zero disables credit sales. Lowering the limit leaves existing debt unchanged.",
                    )}
                  </small>
                </form>
              )}
              {account.limitChanges.length > 0 && (
                <details>
                  <summary>
                    {tr("سجل تغييرات الحد", "Credit limit history")}
                  </summary>
                  {account.limitChanges
                    .slice()
                    .reverse()
                    .map((change, i) => (
                      <p key={i}>
                        {new Date(change.at).toLocaleString(
                          tr("ar-EG", "en-GB"),
                        )}
                        {tr(" • من", " • From")} {limitText(change.previous)}
                        {tr(" إلى", " to")} {limitText(change.current)}
                      </p>
                    ))}
                </details>
              )}
            </div>
          )}
          <button
            className="primary my-4"
            disabled={busy || available === 0}
            onClick={() => sell(account.id)}
          >
            {tr("بيع على الحساب ", "Sell on credit ")}
            <ArrowLeft size={18} />
          </button>
        </>
      )}
      {active && (
        <>
          <h3 className="font-bold mt-4">
            {tr("المبالغ المفتوحة", "Open balances")}
          </h3>
          {open.map((e) => (
            <p key={e.reference} className="my-2">
              <bdi>{e.reference}</bdi> · {cash(e.left)}{" "}
              {e.due && (
                <span className={e.due < today() ? "warn" : "badge"}>
                  {e.due < today()
                    ? tr("متأخر", "Overdue")
                    : tr("استحقاق", "Due")}{" "}
                  {e.due}
                </span>
              )}
            </p>
          ))}
          <form
            className="book-form"
            key={active.reference}
            onSubmit={(e) => {
              e.preventDefault();
              const form = e.currentTarget;
              const amount = Number(new FormData(form).get("amount"));
              submit(
                {
                  action: "payment",
                  accountId: account.id,
                  reference: fifo ? "" : active.reference,
                  oldestFirst: fifo,
                  amount,
                },
                () => {
                  form.reset();
                  tell(
                    tr("تم ", "Recorded • ") +
                      names.payment +
                      " " +
                      cash(amount),
                  );
                },
              );
            }}
          >
            <select
              aria-label={tr("الفاتورة المستحقة", "Outstanding invoice")}
              value={fifo ? "" : active.reference}
              onChange={(e) => choose(e.target.value)}
            >
              {open.length > 1 && (
                <option value="">
                  {tr("توزيع تلقائي من الأقدم", "Oldest first")} •{" "}
                  {cash(account.balance)}
                </option>
              )}
              {open.map((e) => (
                <option key={e.reference} value={e.reference}>
                  {e.reference} • {cash(e.left)}
                </option>
              ))}
            </select>
            <input
              aria-label={tr("مبلغ الدفعة", "Payment amount")}
              name="amount"
              required
              type="number"
              step=".01"
              min=".01"
              max={fifo ? account.balance : active.left}
              placeholder={tr("مبلغ الدفعة", "Payment amount")}
            />
            <button className="primary" disabled={busy}>
              {supplier
                ? tr("سداد للمورد", "Pay supplier")
                : tr("تحصيل دفعة", "Collect payment")}
            </button>
          </form>
        </>
      )}
      {notice && (
        <p role="status" className="badge my-3">
          {notice}
        </p>
      )}
      <h3 className="font-bold mt-5">
        {tr("كشف الحساب", "Account statement")}
      </h3>
      {!account.entries.length && (
        <small>{tr("لسه مفيش حركات.", "No transactions yet.")}</small>
      )}
      <HistoryPages rows={account.entries}>
        {(e, i) => (
          <div
            key={account.entries.length - i}
            className="flex flex-wrap justify-between gap-2 border-t border-gray-200 py-3"
          >
            <div>
              {names[e.type]} · <bdi>{e.reference}</bdi>
              <small className="block">
                {new Date(e.createdAt).toLocaleString(tr("ar-EG", "en-GB"))}
              </small>
            </div>
            <b dir="ltr">
              {e.amount > 0 ? "+" : ""}
              {cash(e.amount)}
            </b>
          </div>
        )}
      </HistoryPages>
    </section>
  );
}
