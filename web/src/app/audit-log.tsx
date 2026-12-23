import { tr } from "./language";
import { persistent } from "./store-mode";
import { useEffect, useEffectEvent, useState } from "react";
import {
  Banknote,
  BookOpen,
  Boxes,
  History,
  RefreshCw,
  Search,
  ShieldCheck,
  ShoppingCart,
  Truck,
  Undo2,
} from "lucide-react";
import "./audit-log.css";

// Keep the stored audit record and operator-entered text intact.
const eventNames: Record<string, string> = {
  "تعليق فاتورة": "Invoice held",
  "استرجاع فاتورة معلقة": "Invoice resumed",
  "إلغاء فاتورة معلقة": "Held invoice discarded",
  "بيع نقدي": "Cash sale",
  "بيع آجل": "Credit sale",
  "بيع بالبطاقة": "Card sale",
  "مرتجع للمخزون": "Return to stock",
  "مرتجع تالف": "Damaged return",
  "إضافة صنف": "Product added",
  "تعديل صنف": "Product updated",
  "أرشفة صنف": "Product archived",
  "استعادة صنف": "Product restored",
  "اعتماد جرد": "Count posted",
  "استلام مشتريات": "Purchase received",
  "إضافة حساب": "Account added",
  "تعديل الحد الائتماني": "Credit limit updated",
  "مديونية مورد": "Supplier debt",
  "سداد للمورد": "Supplier payment",
  "تحصيل دفعة": "Payment collected",
  "فتح وردية": "Shift opened",
  "إقفال وردية": "Shift closed",
  مصروف: "Expense",
  إيداع: "Deposit",
  "إضافة موظف": "Employee added",
  "تفعيل موظف": "Employee enabled",
  "إيقاف موظف": "Employee disabled",
  "تغيير صلاحيات موظف": "Staff role changed",
  "تغيير كلمة مرور موظف": "Staff password changed",
  "تفعيل الصلاحيات": "Staff access enabled",
  "تسجيل دخول": "Signed in",
  "تسجيل خروج": "Signed out",
  "بدء تجربة جديدة": "Demo reset",
};
const eventTitle = (title: string) => tr(title, eventNames[title] ?? title);

const groups = () =>
  ({
    sales: [tr("المبيعات", "Sales"), ShoppingCart],
    returns: [tr("المرتجعات", "Returns"), Undo2],
    accounts: [tr("الآجل", "Credit"), BookOpen],
    stock: [tr("المخزون", "Inventory"), Boxes],
    purchases: [tr("المشتريات", "Purchases"), Truck],
    cash: [tr("الخزينة", "Cash drawer"), Banknote],
    staff: [tr("الدخول والصلاحيات", "Sign-in and permissions"), ShieldCheck],
  }) as const;
const actors = () => ({
  manager: tr("المدير", "Manager"),
  cashier: tr("الكاشير", "Cashier"),
  demo: tr("الديمو", "Demo"),
});
type Entry = {
  id: number;
  at: string;
  actor: keyof ReturnType<typeof actors>;
  employee: string | null;
  category: keyof ReturnType<typeof groups>;
  title: string;
  summary: string;
  details: string[];
};
type Log = { total: number; capacity: number; entries: Entry[] };
const time = () =>
  new Intl.DateTimeFormat(tr("ar-EG", "en-GB"), {
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
  });

export function AuditLog({ load }: { load: () => Promise<Log> }) {
  const [log, setLog] = useState<Log>();
  const [error, setError] = useState(false);
  const [revision, refresh] = useState(0);
  const [loading, setLoading] = useState(true);
  const [query, search] = useState("");
  const [actor, chooseActor] = useState("");
  const [category, chooseCategory] = useState("");
  const read = useEffectEvent(load);
  useEffect(() => {
    let live = true;
    function reload() {
      refresh((v) => v + 1);
    }
    window.addEventListener("focus", reload);
    setLoading(true);
    setError(false);
    read()
      .then((next) => {
        if (live) setLog(next);
      })
      .catch(() => {
        if (live) {
          setLog(undefined);
          setError(true);
        }
      })
      .finally(() => {
        if (live) setLoading(false);
      });
    return () => {
      live = false;
      window.removeEventListener("focus", reload);
    };
  }, [revision]);
  const term = query.trim().toLowerCase();
  const rows =
    log?.entries.filter(
      (row) =>
        (!actor || actor === row.actor) &&
        (!category || category === row.category) &&
        (!term ||
          [
            row.title,
            eventNames[row.title] ?? "",
            row.summary,
            row.employee ?? "",
            ...row.details,
          ].some((text) => text.toLowerCase().includes(term))),
    ) ?? [];
  return (
    <section className="panel audit-log" aria-busy={loading}>
      <div className="audit-head">
        <div>
          <h2>
            <History />
            {persistent
              ? tr("حركة المتجر", "Store activity")
              : tr("حركة الجلسة", "Session activity")}
          </h2>
          <p>
            {log && log.total > log.capacity
              ? tr(
                  `آخر ${log.capacity} عملية من ${log.total}`,
                  `Latest ${log.capacity} of ${log.total} events`,
                )
              : tr(
                  "العمليات الناجحة فقط، من الأحدث للأقدم",
                  "Successful actions only, newest first",
                )}
          </p>
        </div>
        <button
          className="stockToggle"
          disabled={loading}
          onClick={() => refresh((v) => v + 1)}
        >
          <RefreshCw size={16} />
          {tr("تحديث السجل", "Refresh log")}
        </button>
      </div>
      <div className="audit-filters">
        <label>
          <Search size={18} />
          <input
            type="search"
            placeholder={tr(
              "رقم الفاتورة، الصنف أو اسم الموظف",
              "Invoice number, product or employee",
            )}
            aria-label={tr("بحث في سجل العمليات", "Search activity")}
            value={query}
            onChange={(e) => search(e.target.value)}
          />
        </label>
        <select
          aria-label={tr("نوع العملية", "Event type")}
          value={category}
          onChange={(e) => chooseCategory(e.target.value)}
        >
          <option value="">{tr("كل العمليات", "All events")}</option>
          {Object.entries(groups()).map(([key, [label]]) => (
            <option key={key} value={key}>
              {label}
            </option>
          ))}
        </select>
        <select
          aria-label={tr("منفذ العملية", "Performed by")}
          value={actor}
          onChange={(e) => chooseActor(e.target.value)}
        >
          <option value="">{tr("كل الحسابات", "All accounts")}</option>
          {Object.entries(actors()).map(([key, label]) => (
            <option key={key} value={key}>
              {label}
            </option>
          ))}
        </select>
      </div>
      {error ? (
        <p role="alert">
          {tr(
            "تعذّر تحميل السجل. جرّب التحديث أو افتح جلسة جديدة.",
            "Could not load activity. Refresh or start a new session.",
          )}
        </p>
      ) : !log ? (
        <p role="status">{tr("جاري تحميل السجل…", "Loading activity…")}</p>
      ) : !rows.length ? (
        <div className="audit-empty">
          <History size={32} />
          {log.total ? (
            <>
              <b>{tr("مفيش عمليات مطابقة", "No matching events")}</b>
              <button
                className="underline"
                onClick={() => {
                  search("");
                  chooseActor("");
                  chooseCategory("");
                }}
              >
                {tr("مسح الفلاتر", "Clear filters")}
              </button>
            </>
          ) : (
            <>
              <b>{tr("لسه مفيش عمليات", "No activity yet")}</b>
              <p>
                {tr(
                  "جرّب بيع صنف أو تسجيل مصروف وارجع هنا لمراجعة التفاصيل.",
                  "Make a sale or record an expense, then return here for details.",
                )}
              </p>
            </>
          )}
        </div>
      ) : (
        <>
          <small role="status">
            {tr("النتائج ", "Results ")}
            {rows.length}
            {tr(" من ", " of ")}
            {log.entries.length}
          </small>
          <ol>
            {rows.map((row) => {
              const [label, Icon] = groups()[row.category];
              return (
                <li key={row.id}>
                  <span className="audit-icon" title={label}>
                    <Icon size={20} />
                  </span>
                  <div>
                    <div className="audit-title">
                      <strong>{eventTitle(row.title)}</strong>
                      <span>
                        {row.employee && row.employee !== actors()[row.actor]
                          ? row.employee + " · "
                          : ""}
                        {actors()[row.actor]}
                      </span>
                    </div>
                    <p dir="auto">{row.summary}</p>
                    {row.details.length > 0 && (
                      <details>
                        <summary>
                          {tr("التفاصيل (", "Details (")}
                          {row.details.length})
                        </summary>
                        {row.details.map((text, i) => (
                          <p dir="auto" key={i}>
                            {text}
                          </p>
                        ))}
                      </details>
                    )}
                  </div>
                  <time dateTime={row.at}>
                    {time().format(new Date(row.at))}
                  </time>
                </li>
              );
            })}
          </ol>
        </>
      )}
      <small>
        {persistent
          ? tr(
              "السجل محفوظ في قاعدة المتجر. المعروض أحدث ٢٥٠ عملية.",
              "Saved in the store database. Showing the latest 250 events.",
            )
          : tr(
              "السجل مؤقت وبيتمسح عند إعادة ضبط الديمو أو انتهاء الجلسة.",
              "Demo activity is cleared when the session resets or expires.",
            )}
      </small>
    </section>
  );
}
