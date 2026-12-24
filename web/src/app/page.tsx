"use client";
import { tr, LanguageButton, useInterfaceLanguage } from "./language";

import { persistent } from "./store-mode";

import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { useConfirmation } from "./confirmation";
import { StaffForm, type StaffInput, type StaffRole } from "./staff";
import { LogOut, ShieldCheck, History, Users } from "lucide-react";
import {
  OperationsPanel,
  StaffRules,
  type Control,
  type Operations,
} from "./operations";
import { Team, type Employee, type EmployeeCommand } from "./team";
import { AuditLog } from "./audit-log";
import type { ProductCommand } from "./products";
import type { StockExit, ExitCommand } from "./stock-exits";
import type { CountCommand, StockCount } from "./stock-count";
import { clearScreenFields, readDraft, saveDraft } from "./resume";
import { BookOpen, Truck, Wallet } from "lucide-react";
import { CashDesk, type Shift, type CashCommand } from "./cash";
import { Purchases, type Purchase, type PurchaseCommand } from "./purchases";
import {
  Accounts,
  availableCredit,
  type Account,
  type Command,
} from "./accounts";
import { LandingLinks, LandingSections } from "./landing";
import { Invoices, type Invoice, type Refund } from "./invoices";
import { Dashboard, Inventory, Preview } from "./reports";
import { LayoutDashboard, Boxes, MonitorSmartphone } from "lucide-react";
import {
  QueryClient,
  QueryClientProvider,
  useMutation,
  useQuery,
} from "@tanstack/react-query";
import { create } from "zustand";
import {
  Barcode,
  ShoppingBasket,
  Plus,
  Minus,
  RotateCcw,
  ReceiptText,
  Banknote,
  Package,
  Wheat,
  Milk,
  Coffee,
  Cookie,
  Sandwich,
  Apple,
  Croissant,
  SprayCan,
  Snowflake,
  Droplet,
  CupSoda,
  Soup,
  Leaf,
  ArrowLeft,
  CreditCard,
  PauseCircle,
  PlayCircle,
  Trash2 as Discard,
} from "lucide-react";

export type Item = {
  sku: string;
  name: string;
  category: string;
  unit: string;
  barcode: string;
  aliases?: string[] | null;
  plan?: {
    wholesale: number | null;
    minimum: number;
    discount: number;
    until: string | null;
  } | null;
  price: number;
  stock: number;
  archived: boolean;
  lastCost: number | null;
  openingCost: number | null;
};
type Basket = {
  id: string;
  createdAt: string;
  lines: { sku: string; quantity: number }[];
  accountId: number | null;
  card: boolean;
  paid: number;
  due: string | null;
};
type BasketCommand =
  | {
      basketAction: "hold";
      lines: Basket["lines"];
      accountId: number | null;
      card: boolean;
      paid: number;
      due: string | null;
    }
  | { basketAction: "resume" | "discard"; id: string };
export type Snapshot = {
  operations?: Operations | null;
  summary?: {
    periods: {
      period: string;
      receipts: number;
      cardNet?: number;
      tax?: number;
      knownTax?: number;
    }[];
    lines: (Invoice["lines"][number] & { period: string; card: boolean })[];
    sellers?: { seller: string; count: number; sales: number }[];
  };
  baskets: Basket[];
  role: StaffRole;
  auditEnabled: boolean;
  employeeName: string | null;
  team: Employee[] | null;
  drawers?: string[];
  items: Item[];
  sales: number;
  receipts: number;
  invoices: Invoice[];
  purchases: Purchase[];
  exits: StockExit[];
  shifts: Shift[];
  demoOpening: number;
  accounts: Account[];
  stockCounts: StockCount[];
  version: string;
};
type Cart = {
  quantities: Record<string, number>;
  change: (sku: string, qty: number) => void;
  clear: () => void;
};
const useCart = create<Cart>((set) => ({
  quantities: {},
  change: (sku, qty) =>
    set((s) => ({ quantities: { ...s.quantities, [sku]: qty } })),
  clear: () => set({ quantities: {} }),
}));
const icons = [
  Package,
  Wheat,
  Soup,
  Milk,
  Droplet,
  CupSoda,
  Coffee,
  Cookie,
  Sandwich,
  Leaf,
  Croissant,
  Snowflake,
  SprayCan,
  Apple,
  Package,
];
const money = (value: number) => value.toFixed(2) + tr(" ج.م", " EGP");
const views = () => [
  { name: tr("نقطة البيع", "Point of sale"), icon: MonitorSmartphone },
  { name: tr("لوحة التحكم", "Dashboard"), icon: LayoutDashboard },
  { name: tr("المخزون", "Inventory"), icon: Boxes },
  { name: tr("الفواتير", "Invoices"), icon: ReceiptText },
  { name: tr("الآجل", "Credit"), icon: BookOpen },
  { name: tr("المشتريات", "Purchases"), icon: Truck },
  { name: tr("الخزينة", "Cash drawer"), icon: Wallet },
  { name: tr("سجل العمليات", "Activity log"), icon: History },
  { name: tr("الموظفين", "Staff"), icon: Users },
];
class CashError extends Error {}
class StaffLocked extends Error {}
class SetupRequired extends Error {}
function allowed(role: StaffRole, index: number) {
  return role !== "cashier" || index === 0 || index === 3;
}
async function post(path: string, data?: unknown) {
  const res = await fetch(
    (persistent ? "/api/v1/store/" : "/api/v1/demo/") + path,
    {
      method: "POST",
      headers: { "X-Store-Demo": "1", "Content-Type": "application/json" },
      body: JSON.stringify(data),
    },
  );
  if (res.status === 401) {
    const auth = await res
      .clone()
      .json()
      .catch(() => null);
    if (auth?.setup) throw new SetupRequired();
    if (auth?.locked) throw new StaffLocked();
  }
  if (persistent && path === "staff/setup" && res.status === 403)
    throw new Error(
      tr(
        "كود التفعيل غير صحيح. راجع ملف first-run.txt على جهاز الخادم.",
        "Invalid activation code. Check first-run.txt on the server.",
      ),
    );
  if (persistent && res.status === 503)
    throw new Error(
      tr(
        "تعذّر تأكيد العملية. راجع الاتصال بقاعدة البيانات وحدّث الصفحة قبل إعادة المحاولة.",
        "Could not confirm this action. Check the database connection and refresh before retrying.",
      ),
    );
  if (res.status === 403) throw new StaffLocked();
  if (res.status === 401 && path === "staff/logout") throw new StaffLocked();
  if (path === "staff/employees" && !res.ok)
    throw new Error(
      res.status === 409
        ? tr(
            "الاسم ده مستخدم. اختار اسم مختلف.",
            "Name already in use. Choose another.",
          )
        : res.status === 400
          ? tr(
              "راجع اسم الموظف وكلمة المرور والصلاحية.",
              "Check the employee name, password and role.",
            )
          : tr(
              "تعذر تحديث الموظفين. راجع الجلسة.",
              "Could not update staff. Check your session.",
            ),
    );
  if (path.startsWith("staff/") && !res.ok) {
    throw new Error(
      res.status === 429
        ? tr(
            "محاولات كتير. استنى ٣٠ ثانية وجرّب تاني.",
            "Too many attempts. Try again in 30 seconds.",
          )
        : res.status === 401 && path === "staff/login"
          ? tr("راجع الحساب وكلمة المرور.", "Check your account and password.")
          : res.status === 400
            ? tr(
                "راجع كلمتي المرور، لازم يكونوا مختلفين.",
                "Check both passwords. They must be different.",
              )
            : tr(
                "الجلسة اتغيرت أو انتهت. ارجع للرئيسية وابدأ تاني.",
                "Session changed or expired. Return home and start again.",
              ),
    );
  }
  if (res.status === 422) {
    const { code } = await res.json();
    if (code === "restricted")
      throw new Error(
        tr(
          "العملية دي غير متاحة لحسابك. راجع صاحب المحل.",
          "Your account cannot perform this action.",
        ),
      );
    if (code === "expired_stock")
      throw new Error(
        tr(
          "الكمية الصالحة للبيع مش كفاية. راجع دفعات الصلاحية في المشتريات.",
          "Insufficient unexpired stock. Check batches in Purchases.",
        ),
      );
    if (code === "credit_limit")
      throw new Error(
        tr(
          "الفاتورة هتتجاوز الحد الائتماني. راجع رصيد الحساب والدفعة المقدمة.",
          "This sale would exceed the credit limit. Check the account balance and deposit.",
        ),
      );
    throw new CashError(
      code === "closed"
        ? tr(
            "الوردية مقفولة. افتح وردية جديدة قبل تسجيل حركة نقدية.",
            "Shift closed. Open a shift before recording cash transactions.",
          )
        : tr(
            "رصيد الخزينة مش كفاية. راجع المبلغ أو سجّل إيداع في الخزينة.",
            "Insufficient cash. Check the amount or make a deposit.",
          ),
    );
  }
  if (res.status === 400 && path === "baskets")
    throw new Error(
      tr(
        "راجع الكميات والأصناف المتاحة. الحد الأقصى ٣٠ فاتورة معلقة.",
        "Check quantities and availability. You can hold up to 30 invoices.",
      ),
    );
  if (res.status === 400 && path === "operations")
    throw new Error(
      tr(
        "راجع الاسم والكمية والرصيد والورديات المفتوحة.",
        "Check the name, quantity, available stock and open shifts.",
      ),
    );
  if (res.status === 400 && path === "stock-counts")
    throw new Error(
      tr(
        "راجع الكميات وسبب الجرد والأصناف النشطة.",
        "Check quantities, count reason and active products.",
      ),
    );
  if (!res.ok)
    throw new Error(
      res.status === 400
        ? path === "cash"
          ? tr(
              "راجع حالة الوردية والمبلغ ووصف الحركة.",
              "Check the shift, amount and description.",
            )
          : path === "stock-exits"
            ? tr(
                "راجع رصيد الدفعة والكمية والتكلفة وحالة الوردية.",
                "Check batch stock, quantity, cost and shift.",
              )
            : path === "purchases"
              ? tr(
                  "راجع الأصناف والتكلفة والمدفوع. رقم الفاتورة لازم يكون فريد عند المورد.",
                  "Check products, cost and payment. Each supplier invoice number must be unique for that supplier.",
                )
              : path === "products"
                ? tr(
                    "راجع بيانات الصنف والباركود وحد الأصناف.",
                    "Check product details, barcode and catalog limit.",
                  )
                : tr(
                    "راجع اسم الحساب ورقم الفاتورة والمبلغ. الاسم ورقم الفاتورة لازم يكونوا غير مكررين في نفس الحساب.",
                    "Check the account name, invoice number and amount. Avoid duplicate names and invoice numbers.",
                  )
        : [409, 401].includes(res.status)
          ? tr(
              "الجلسة انتهت أو البيانات اتغيّرت. حدّث البيانات قبل المتابعة.",
              "Session expired or data changed. Refresh to continue.",
            )
          : tr(
              "تعذّر الاتصال. تأكد من تشغيل الخادم وحدّث البيانات.",
              "Connection failed. Check the server and refresh.",
            ),
    );
  return res;
}

export default function Page() {
  const [client] = useState(() => new QueryClient());
  return (
    <QueryClientProvider client={client}>
      <Register />
    </QueryClientProvider>
  );
}

function Register() {
  useInterfaceLanguage();
  const { ask, dialog } = useConfirmation();
  const [view, navigate] = useState(0);
  const [lowOnly, setLow] = useState(false);
  const [data, setData] = useState<Snapshot>();
  const cashier = data?.role === "cashier";
  const needsHistory =
    persistent && !!data && data.receipts > data.invoices.length;
  const needsSummary = needsHistory && !cashier && (view === 1 || view === 8);
  const summary = useQuery<NonNullable<Snapshot["summary"]>>({
    queryKey: ["sales-summary", data?.version, data?.employeeName],
    queryFn: async () =>
      (await post("sales/summary", { version: data?.version })).json(),
    enabled: needsSummary,
    retry: false,
    gcTime: 0,
  });
  const [staff, setStaff] = useState<"setup" | "login" | null>(null);
  const [staffError, setStaffError] = useState("");
  const [authBusy, setAuthBusy] = useState(false);
  const staffChannel = useRef<BroadcastChannel | null>(null);
  const [query, search] = useState("");
  const [category, select] = useState("");
  const [limit, show] = useState(24);
  const [notice, notify] = useState("");
  // 0 is an immediate sale, null is credit awaiting account selection.
  const [split, setSplit] = useState<string | null>(null);
  const [card, setCard] = useState(false);
  const [buyer, setBuyer] = useState<number | null>(0);
  const [paid, setPaid] = useState("");
  const [due, setDue] = useState("");
  function chooseBuyer(id: number | null) {
    if (
      action.isError &&
      typeof action.variables === "object" &&
      "action" in action.variables &&
      action.variables.action === "create"
    )
      action.reset();
    setBuyer(id);
    setCard(false);
    setSplit(null);
    setPaid("");
    setDue("");
    notify("");
  }
  const { quantities, change, clear } = useCart();
  const [restoring, setRestoring] = useState(false);
  const [resumeError, setResumeError] = useState(false);
  const [revisionChanged, setRevisionChanged] = useState(false);
  const [resetKey, setResetKey] = useState(0);
  useLayoutEffect(() => {
    const draft = readDraft();
    if (!persistent && (!draft || !views()[draft.view])) {
      clearScreenFields();
      setRestoring(false);
      return;
    }
    setRestoring(true);
    let active = true;
    post("start")
      .then((r) => r.json())
      .then((next: Snapshot) => {
        if (!active) return;
        if (!draft || !views()[draft.view]) {
          clearScreenFields();
          setData(next);
          setRestoring(false);
          return;
        }
        navigate(
          allowed(next.role, draft.view) &&
            (draft.view !== 7 || next.auditEnabled) &&
            (draft.view !== 8 || next.team)
            ? draft.view
            : 0,
        );
        if (
          next.version === draft.version &&
          (next.employeeName ?? null) === (draft.employeeName ?? null)
        ) {
          const valid: Record<string, number> = {};
          for (const item of next.items) {
            const n = draft.quantities[item.sku];
            if (Number.isInteger(n) && n > 0 && n <= item.stock)
              valid[item.sku] = n;
          }
          useCart.setState({ quantities: valid });
          setBuyer(next.role === "cashier" ? 0 : draft.buyer);
          setSplit(
            next.role !== "cashier" &&
              draft.card &&
              typeof draft.split === "string"
              ? draft.split
              : null,
          );
          setCard(
            next.role !== "cashier" && draft.buyer === 0 && draft.card === true,
          );
          setPaid(draft.paid);
          setDue(draft.due);
          search(draft.query);
          select(draft.category);
          show(draft.limit);
          setLow(draft.lowOnly);
        } else {
          clearScreenFields();
          clear();
          setRevisionChanged(true);
        }
        setData(next);
        setRestoring(false);
      })
      .catch((err) => {
        if (!active) return;
        if (err instanceof StaffLocked || err instanceof SetupRequired) {
          saveDraft(null);
          clearScreenFields();
          setStaff(err instanceof SetupRequired ? "setup" : "login");
          setRestoring(false);
        } else setResumeError(true);
      });
    return () => {
      active = false;
    };
  }, [clear]);
  useEffect(() => {
    if (typeof BroadcastChannel === "undefined") return;
    const channel = new BroadcastChannel("store-staff");
    staffChannel.current = channel;
    channel.onmessage = () => {
      saveDraft(null);
      clearScreenFields();
      window.location.reload();
    };
    return () => {
      staffChannel.current = null;
      channel.close();
    };
  }, []);
  useEffect(() => {
    if (data)
      saveDraft({
        view,
        employeeName: data.employeeName,
        version: data.version,
        quantities,
        query,
        category,
        limit,
        lowOnly,
        buyer,
        card,
        split,
        paid,
        due,
      });
  }, [
    data,
    view,
    quantities,
    query,
    category,
    limit,
    lowOnly,
    buyer,
    card,
    split,
    paid,
    due,
  ]);
  const items = data?.items.filter((i) => !i.archived) ?? [];
  const categories = [...new Set(items.map((i) => i.category))];
  const today = new Intl.DateTimeFormat("sv-SE", {
    timeZone: "Africa/Cairo",
  }).format(new Date());
  function priceFor(i: Item, n: number) {
    const p = i.plan;
    if (!p) return i.price;
    const retail = Math.round(i.price * 100);
    return (
      Math.min(
        retail,
        p.wholesale && n >= p.minimum ? Math.round(p.wholesale * 100) : retail,
        !p.until || p.until >= today
          ? Math.round((retail * (100 - p.discount)) / 100)
          : retail,
      ) / 100
    );
  }
  const rows = items
    .filter((i) => quantities[i.sku] > 0)
    .map((i) => ({
      ...i,
      original: i.price,
      price: priceFor(i, quantities[i.sku]),
    }));
  const total =
    rows.reduce(
      (n, i) => n + Math.round(i.price * 100) * quantities[i.sku],
      0,
    ) / 100;
  const mixed = card && split !== null;
  const invalidSplit =
    mixed &&
    !(
      Number(split) > 0 &&
      Number(split) < total &&
      /^\d+(?:\.\d{1,2})?$/.test(split)
    );
  const credit = buyer !== 0;
  const buyers = data?.accounts.filter((a) => a.kind !== "supplier") ?? [];
  const selectedBuyer = buyers.find((a) => a.id === buyer);
  const available = selectedBuyer ? availableCredit(selectedBuyer) : null;
  const minimumPaid =
    available == null
      ? 0
      : Math.max(0, Math.round(total * 100) - Math.round(available * 100)) /
        100;
  const invalidDeposit =
    Number(paid) < 0 ||
    Number(paid) >= total ||
    !/^\d*(\.\d{0,2})?$/.test(paid);
  const exceedsLimit = !invalidDeposit && Number(paid) < minimumPaid;
  const filtered = items.filter(
    (i) =>
      (!category || category === i.category) &&
      [i.name, i.sku, i.barcode, ...(i.aliases ?? [])].some((s) =>
        s.toLowerCase().includes(query.trim().toLowerCase()),
      ),
  );
  const action = useMutation({
    mutationFn: async (
      kind:
        | "start"
        | "reset"
        | "sales"
        | Control
        | BasketCommand
        | Refund
        | Command
        | ProductCommand
        | CountCommand
        | CashCommand
        | ExitCommand
        | PurchaseCommand,
    ) => {
      if (kind === "reset") await post("reset");
      if (kind === "sales" && credit && (!selectedBuyer || invalidDeposit))
        throw new Error(
          tr(
            "اختار صاحب الفاتورة وراجع الدفعة المقدمة.",
            "Choose the buyer and check the deposit.",
          ),
        );
      if (kind === "sales" && credit && exceedsLimit)
        throw new Error(
          tr(
            "راجع الحد الائتماني والدفعة المقدمة.",
            "Check the credit limit and deposit.",
          ),
        );
      const res =
        typeof kind === "object"
          ? await post(
              "control" in kind
                ? "operations"
                : "basketAction" in kind
                  ? "baskets"
                  : "exitKind" in kind
                    ? "stock-exits"
                    : "reason" in kind
                      ? "stock-counts"
                      : "cashAction" in kind
                        ? "cash"
                        : "supplierId" in kind
                          ? "purchases"
                          : "operation" in kind
                            ? "products"
                            : "action" in kind
                              ? "accounts"
                              : "returns",
              {
                ...kind,
                version: data?.version,
              },
            )
          : kind === "sales"
            ? await post("sales", {
                changedItemsOnly: persistent,
                card,
                cardPart: mixed ? Number(split) : 0,
                expectedTotal: total,
                ...(buyer
                  ? { accountId: buyer, paid: Number(paid), due: due || null }
                  : {}),
                version: data?.version,
                lines: rows.map((i) => ({
                  sku: i.sku,
                  quantity: quantities[i.sku],
                })),
              })
            : await post("start");
      const result = (await res.json()) as Snapshot;
      if (persistent && kind === "sales" && data) {
        const updated = new Map(result.items.map((item) => [item.sku, item]));
        result.items = data.items.map((item) => updated.get(item.sku) ?? item);
      }
      return result;
    },
    onError: (err) => {
      if (err instanceof StaffLocked) lockScreen();
    },
    onSuccess: (next, kind) => {
      if (!allowed(next.role, view)) navigate(0);
      if (typeof kind === "object") {
        if ("basketAction" in kind && kind.basketAction !== "discard") {
          const held =
            kind.basketAction === "resume"
              ? data?.baskets.find((b) => b.id === kind.id)
              : null;
          chooseBuyer(held?.accountId ?? 0);
          setCard(held?.card ?? false);
          setPaid(held?.paid ? String(held.paid) : "");
          setDue(held?.due ?? "");
          useCart.setState({
            quantities: Object.fromEntries(
              (held?.lines ?? []).map((l) => [l.sku, l.quantity]),
            ),
          });
          search("");
          select("");
        }
        if (
          "operation" in kind &&
          !next.items.some((i) => !i.archived && i.category === category)
        )
          select("");
        setData(next);
        notify("");
        return;
      }
      chooseBuyer(0);
      if (
        kind === "reset" ||
        (kind === "start" && data && next.version !== data.version)
      ) {
        clearScreenFields();
        setResetKey((k) => k + 1);
        setLow(false);
        setRevisionChanged(false);
      }
      notify(
        kind === "sales"
          ? (mixed
              ? tr("تم تسجيل البيع المختلط بقيمة ", "Split sale recorded for ")
              : card
                ? tr(
                    "تم تسجيل البيع بالبطاقة بقيمة ",
                    "Card sale recorded for ",
                  )
                : tr("تم البيع بقيمة ", "Sale completed for ")) +
              money(total) +
              (selectedBuyer
                ? tr(" • آجل باسم ", " • On credit for ") +
                  selectedBuyer.name +
                  tr(" • المتبقي ", " • Balance ") +
                  money(total - Number(paid))
                : "")
          : "",
      );
      if (kind !== "sales") {
        search("");
        select("");
        show(24);
      }
      clear();
      setData(next);
    },
  });
  const busy = action.isPending || authBusy;
  async function manageEmployee(command: EmployeeCommand) {
    setAuthBusy(true);
    try {
      const response = await post("staff/employees", command);
      setData(await response.json());
    } catch (err) {
      if (err instanceof StaffLocked) lockScreen();
      throw err;
    } finally {
      setAuthBusy(false);
    }
  }
  function lockScreen() {
    clear();
    saveDraft(null);
    clearScreenFields();
    setData(undefined);
    setStaffError("");
    setStaff("login");
    chooseBuyer(0);
    search("");
    select("");
    show(24);
    setLow(false);
    setRevisionChanged(false);
    navigate(0);
    window.scrollTo(0, 0);
  }
  async function changeStaff(input?: StaffInput, home = false) {
    setAuthBusy(true);
    setStaffError("");
    try {
      const endpoint = !input
        ? "logout"
        : "manager" in input
          ? "setup"
          : "login";
      const response = await post("staff/" + endpoint, input);
      if (input) {
        const next: Snapshot = await response.json();
        if (endpoint === "login") lockScreen();
        setData(next);
        setStaff(null);
      } else {
        lockScreen();
        if (home && !persistent) setStaff(null);
      }
      action.reset();
      staffChannel.current?.postMessage("changed");
    } catch (err) {
      if (err instanceof StaffLocked) lockScreen();
      else
        setStaffError(
          err instanceof Error
            ? err.message
            : tr("تعذّر الاتصال بالخادم.", "Could not connect to the server."),
        );
    } finally {
      setAuthBusy(false);
    }
  }
  function signOut(home = false) {
    ask({
      kind: "leave",
      title: tr("تسجيل الخروج؟", "Sign out?"),
      description: persistent
        ? tr(
            "هنقفل المتجر في كل التبويبات ونمسح المسودات غير المحفوظة. العمليات المعتمدة محفوظة في قاعدة البيانات.",
            "This closes the store in all tabs and clears unsaved drafts. Confirmed transactions are saved in the database.",
          )
        : tr(
            "هنقفل المتجر في كل التبويبات ونمسح المسودات غير المحفوظة. الفواتير المسجّلة هتفضل موجودة لحد نهاية الجلسة.",
            "This closes the store in all tabs and clears unsaved drafts. Recorded invoices remain until the session ends.",
          ),
      label: tr("تأكيد الخروج", "Confirm sign out"),
      accept: () => changeStaff(undefined, home),
    });
  }
  const lastShift = data?.shifts.filter((s) => !s.drawer).at(-1);
  function showCash() {
    if (action.error instanceof CashError) action.reset();
    navigate(6);
    window.scrollTo(0, 0);
  }
  function launch(view: number, example = false) {
    navigate(view);
    setLow(false);
    window.history.replaceState(
      null,
      "",
      window.location.pathname + window.location.search,
    );
    window.scrollTo(0, 0);
    action.mutate("start", {
      onSuccess: () => {
        if (example) search("QA-0001");
      },
    });
  }
  const error = action.error && (
    <p role="alert" className="text-red-700">
      {action.error.message}{" "}
      {action.error instanceof CashError && cashier ? (
        <span>{tr(" راجع المدير.", " Contact your manager.")}</span>
      ) : action.error instanceof CashError ? (
        <button className="underline" onClick={showCash}>
          {tr("راجع الخزينة", "Check cash drawer")}
        </button>
      ) : (
        <button
          disabled={busy}
          className="underline"
          onClick={() => action.mutate("start")}
        >
          {tr("تحديث البيانات", "Refresh data")}
        </button>
      )}
    </p>
  );
  if (staff)
    return (
      <StaffForm
        setup={staff === "setup"}
        busy={authBusy}
        error={staffError}
        submit={changeStaff}
        back={() => {
          setStaff(null);
          setStaffError("");
          action.reset();
        }}
      />
    );
  if (restoring || (persistent && !data))
    return (
      <main className="wrap min-h-screen grid place-content-center gap-4 text-center">
        {resumeError ? (
          <>
            <p role="alert">
              {tr(
                "تعذّر استرجاع الجلسة. تأكد إن الخادم شغّال.",
                "Could not restore session. Check the server.",
              )}
            </p>
            <button
              className="primary"
              onClick={() => window.location.reload()}
            >
              {tr("حاول تاني", "Try again")}
            </button>
            {!persistent && (
              <button
                onClick={() => {
                  saveDraft(null);
                  clearScreenFields();
                  setRestoring(false);
                }}
              >
                {tr("الرجوع للرئيسية", "Back to home")}
              </button>
            )}
          </>
        ) : (
          <p>{tr("جاري تحميل SystemStore…", "Loading SystemStore…")}</p>
        )}
      </main>
    );
  return (
    <>
      {dialog}
      <header>
        <div className="wrap flex items-center gap-3 staff-header">
          <strong dir="ltr" className="text-xl tracking-tight">
            SystemStore
          </strong>
          <LanguageButton />
          <span className="badge">
            {persistent
              ? tr("متجر محلي • SQL Server", "Local store • SQL Server")
              : tr("نسخة تجريبية", "Demo")}
          </span>
          {persistent ? null : !data ? (
            <>
              <LandingLinks />
              <a className="custom-link" href="#custom">
                {tr("خصّص نظامك", "Custom setup")}
              </a>
            </>
          ) : (
            <button
              className="home-link"
              disabled={busy}
              onClick={() => {
                if (data.role !== "demo") return signOut(true);
                function leave() {
                  clear();
                  saveDraft(null);
                  clearScreenFields();
                  setRevisionChanged(false);
                  setData(undefined);
                  action.reset();
                  window.scrollTo(0, 0);
                }
                if (!rows.length) return leave();
                ask({
                  kind: "leave",
                  title: tr("ترجع للرئيسية؟", "Return home?"),
                  description: tr(
                    "هنفضّي السلة الحالية. الفواتير اللي سجّلتها هتفضل موجودة في الجلسة.",
                    "This clears the current cart. Completed invoices stay in the session.",
                  ),
                  label: tr("تفريغ السلة والرجوع", "Clear cart and return"),
                  accept: leave,
                });
              }}
            >
              {tr("الرئيسية", "Home")}
            </button>
          )}
          {data &&
            (data.role === "demo" ? (
              <button
                className="staff-action"
                disabled={busy}
                onClick={() => {
                  setStaffError("");
                  setStaff("setup");
                }}
              >
                <ShieldCheck size={16} />
                {tr("إعداد الحسابات", "Set up accounts")}
              </button>
            ) : (
              <button
                className="staff-action"
                disabled={busy}
                onClick={() => signOut()}
              >
                <LogOut size={16} />
                {data.employeeName &&
                !["المدير", "الكاشير"].includes(data.employeeName)
                  ? data.employeeName
                  : cashier
                    ? tr("كاشير", "Cashier")
                    : tr("مدير", "Manager")}{" "}
                {tr("· تسجيل الخروج", "· Sign out")}
              </button>
            ))}
          {data && (data.role === "demo" || data.team) && !persistent && (
            <button
              disabled={busy}
              className="reset"
              onClick={() => {
                ask({
                  kind: "reset",
                  title: tr("تبدأ تجربة جديدة؟", "Start a new demo?"),
                  description:
                    tr(
                      "هنرجّع المخزون لحالته الأصلية ونمسح السلة وفواتير الجلسة وحسابات العملاء والموردين والورديات وسجل العمليات. مش هتقدر تتراجع عن الخطوة دي.",
                      "This restores original stock and clears the cart, invoices, accounts, shifts and activity log. You cannot undo this.",
                    ) +
                    (data.role === "manager"
                      ? tr(
                          " حسابات الموظفين هتفضل مفعّلة.",
                          " Staff accounts will stay active.",
                        )
                      : ""),
                  label: tr("مسح الجلسة والبدء", "Clear session and start"),
                  accept: () => action.mutate("reset"),
                });
              }}
            >
              <RotateCcw size={16} />
              {tr(" ابدأ من جديد", " Start over")}
            </button>
          )}
        </div>
      </header>
      {!data ? (
        <main>
          <div className="hero">
            <div className="hero-products" aria-hidden="true">
              <span className="chips" />
              <span className="juice" />
              <span className="noodles" />
              <span className="chocolate" />
              <span className="soda" />
              <span className="cookies" />
              <span className="almarai" />
              <span className="monster" />
              <span className="pampers" />
              <span className="milk" />
              <span className="yogurt" />
            </div>
            <div className="wrap intro">
              <section>
                <p className="eyebrow">
                  {tr("نظام إدارة السوبر ماركت", "Supermarket management")}
                </p>
                <h1>
                  {tr("من أول فاتورة", "From checkout")}
                  <br />
                  {tr("لآخر الشهر.", "to month-end.")}
                </h1>
                <p>
                  {tr(
                    "جرّب البيع من بين ٦٠٠ صنف، تابع المخزون بعد كل فاتورة، واعرف أكتر الأصناف مبيعًا كل شهر.",
                    "Try a sale from 600 products, see stock update with each invoice and find your best sellers each month.",
                  )}
                </p>
                <button
                  className="primary"
                  disabled={busy}
                  onClick={() => launch(0)}
                >
                  {busy
                    ? tr("جاري التحضير…", "Preparing…")
                    : tr("جرّب الديمو", "Try the demo")}{" "}
                  <ArrowLeft />
                </button>
                <button
                  className="preview"
                  disabled={busy}
                  onClick={() => launch(1)}
                >
                  <LayoutDashboard size={20} />
                  {tr(" استكشف لوحة التحكم", " Explore dashboard")}
                </button>
                <small>
                  {tr(
                    "جلسة خاصة لمدة ٣٠ دقيقة من غير تسجيل",
                    "Private 30-minute session. No sign-up required.",
                  )}
                </small>
                {error}
              </section>
              <Preview />
            </div>
          </div>
          <LandingSections busy={busy} start={launch} />
        </main>
      ) : (
        <main className="wrap shell">
          <nav
            aria-label={tr("أقسام المتجر", "Store sections")}
            className={cashier ? "cashier-nav" : undefined}
          >
            {views().map(
              ({ name, icon: Icon }, index) =>
                allowed(data.role, index) &&
                (index !== 7 || data.auditEnabled) &&
                (index !== 8 || data.team) && (
                  <button
                    key={name}
                    disabled={busy}
                    aria-current={index === view ? "page" : undefined}
                    onClick={() => {
                      if (index === 6) return showCash();
                      navigate(index);
                      setLow(false);
                      window.scrollTo(0, 0);
                    }}
                  >
                    <Icon size={20} />
                    {name}
                  </button>
                ),
            )}
          </nav>
          <div className="min-w-0" key={resetKey}>
            {staffError && (
              <p className="warn" role="alert">
                {staffError}
              </p>
            )}
            {revisionChanged && (
              <p className="warn flex flex-wrap gap-3 mt-4">
                {tr(
                  "الجلسة انتهت أو البيانات اتغيّرت. عرضنا أحدث بيانات من غير استرجاع السلة القديمة.",
                  "Session expired or data changed. We loaded the latest data without the old cart.",
                )}
                <button
                  className="underline"
                  onClick={() => setRevisionChanged(false)}
                >
                  {tr("إغلاق", "Close")}
                </button>
              </p>
            )}
            <div className="summary">
              <h1>{views()[view].name}</h1>
              <small>
                {cashier
                  ? tr("مبيعات الكاشير النقدية", "Cashier sales")
                  : persistent
                    ? tr("إجمالي المتجر", "Store totals")
                    : tr("الجلسة الحالية", "Current session")}
              </small>
              <span>
                <ReceiptText /> {data.receipts}
                {tr(" فواتير", " invoices")}
              </span>
              <span>
                <Banknote />
                {tr(" صافي ", " Net ")}
                {money(data.sales)}
              </span>
              {!cashier && view !== 6 && (
                <button disabled={busy} className="badge" onClick={showCash}>
                  {lastShift
                    ? lastShift.closedAt
                      ? tr(
                          "الوردية مقفولة • افتح وردية",
                          "Shift closed • Open shift",
                        )
                      : tr("الخزينة • ", "Cash drawer • ") +
                        money(lastShift.expected)
                    : persistent
                      ? tr(
                          "افتح وردية قبل البيع النقدي",
                          "Open a shift before selling for cash",
                        )
                      : tr(
                          "رصيد البداية التلقائي • ",
                          "Automatic opening balance • ",
                        ) + money(data.demoOpening)}
                </button>
              )}
            </div>
            {view !== 0 && error}
            {needsSummary && !summary.data ? (
              <p role="status">
                {summary.isError
                  ? tr(
                      "تعذّر تحميل التقرير. حدّث بيانات المتجر.",
                      "Unable to load report. Refresh store data.",
                    )
                  : tr("جاري تحميل التقرير…", "Loading report…")}
              </p>
            ) : view === 8 && data.team ? (
              <>
                <StaffRules
                  data={data}
                  busy={busy}
                  submit={(cmd, done) =>
                    action.mutate(cmd, { onSuccess: () => done?.() })
                  }
                />
                <Team
                  sellers={
                    needsSummary ? (summary.data?.sellers ?? []) : undefined
                  }
                  employees={data.team}
                  invoices={data.invoices}
                  busy={busy}
                  submit={manageEmployee}
                />
              </>
            ) : view === 7 && data.auditEnabled && !cashier ? (
              <AuditLog
                load={async () => {
                  try {
                    return await (await post("audit")).json();
                  } catch (err) {
                    if (err instanceof StaffLocked) lockScreen();
                    throw err;
                  }
                }}
              />
            ) : view === 6 ? (
              <>
                <OperationsPanel
                  data={data}
                  busy={busy}
                  submit={(cmd, done) =>
                    action.mutate(cmd, { onSuccess: () => done?.() })
                  }
                />
                <CashDesk
                  drawers={data.drawers}
                  shifts={data.shifts}
                  demoOpening={data.demoOpening}
                  busy={busy}
                  submit={(command, done) =>
                    action.mutate(command, { onSuccess: () => done() })
                  }
                />
              </>
            ) : view === 5 ? (
              <Purchases
                items={data.items}
                createProduct={(command, done) =>
                  action.mutate(command, {
                    onSuccess: (next) => done(next.items),
                  })
                }
                suppliers={data.accounts.filter((a) => a.kind === "supplier")}
                purchases={data.purchases}
                exits={data.exits ?? []}
                postExit={(command, done) =>
                  action.mutate(command, { onSuccess: () => done() })
                }
                busy={busy}
                create={(name, done) =>
                  action.mutate(
                    { action: "create", kind: "supplier", name },
                    {
                      onSuccess: (next) =>
                        done(next.accounts[next.accounts.length - 1].id),
                    },
                  )
                }
                receive={(command, done) =>
                  action.mutate(command, { onSuccess: () => done() })
                }
              />
            ) : view === 4 ? (
              <Accounts
                accounts={data.accounts}
                busy={busy}
                submit={(command, done) =>
                  action.mutate(command, {
                    onSuccess: (next) => done(next.accounts),
                  })
                }
                sell={(id) => {
                  chooseBuyer(id);
                  navigate(0);
                  window.scrollTo(0, 0);
                }}
              />
            ) : view === 1 ? (
              <Dashboard
                data={needsSummary ? { ...data, summary: summary.data } : data}
                openLow={() => {
                  setLow(true);
                  navigate(2);
                }}
              />
            ) : view === 2 ? (
              <Inventory
                items={data.items}
                counts={data.stockCounts}
                count={(command, done) =>
                  action.mutate(command, { onSuccess: () => done() })
                }
                lowOnly={lowOnly}
                setLow={setLow}
                quantities={quantities}
                busy={busy}
                submit={(command, done) =>
                  action.mutate(command, {
                    onSuccess: (next) => done(next.items),
                  })
                }
              />
            ) : view === 3 ? (
              <Invoices
                history={
                  needsHistory
                    ? {
                        version: data.version,
                        employee: data.employeeName,
                        load: async (params) =>
                          (
                            await post("invoices/page", {
                              ...params,
                              version: data.version,
                            })
                          ).json(),
                      }
                    : undefined
                }
                cashier={cashier}
                invoices={data.invoices}
                accounts={data.accounts}
                busy={busy}
                blocked={!!action.error}
                checkout={(onCredit) => {
                  chooseBuyer(onCredit ? null : 0);
                  navigate(0);
                  window.scrollTo(0, 0);
                }}
                submit={(refund, done) =>
                  action.mutate(refund, { onSuccess: done })
                }
              />
            ) : (
              <>
                {credit && (
                  <a className="credit-banner" href="#cart">
                    {tr("فاتورة آجل •", "Credit sale •")}{" "}
                    {selectedBuyer?.name ??
                      tr(
                        "حدّد العميل أو الشركة في السلة",
                        "Select a customer or company in the cart",
                      )}{" "}
                    <ArrowLeft size={17} />
                  </a>
                )}
                <div className="workspace">
                  <section>
                    <div className="filters">
                      <label>
                        <Barcode />
                        <input
                          aria-label={tr("بحث", "Search")}
                          placeholder={tr(
                            "ابحث بالاسم أو الكود أو الباركود",
                            "Search by name, SKU or barcode",
                          )}
                          value={query}
                          onChange={(e) => {
                            search(e.target.value);
                            show(24);
                          }}
                        />
                      </label>
                      <select
                        aria-label={tr("الفئة", "Category")}
                        value={category}
                        onChange={(e) => {
                          select(e.target.value);
                          show(24);
                        }}
                      >
                        <option value="">
                          {tr("كل الفئات", "All categories")}
                        </option>
                        {categories.map((c) => (
                          <option key={c}>{c}</option>
                        ))}
                      </select>
                    </div>
                    <p className="count">
                      {filtered.length}
                      {tr(" صنف", " products")}
                    </p>
                    <div className="products">
                      {filtered.slice(0, limit).map((i) => {
                        const idx = categories.indexOf(i.category);
                        const Icon = icons[idx] ?? Package;
                        const n = quantities[i.sku] ?? 0;
                        return (
                          <button
                            key={i.sku}
                            className={"item " + (n ? "chosen" : "")}
                            disabled={busy || n + 1 > i.stock}
                            onClick={() => {
                              notify("");
                              change(i.sku, n + 1);
                            }}
                          >
                            <span className={"art tone" + (idx % 4)}>
                              <Icon size={29} />
                            </span>
                            <small>{i.sku}</small>
                            <strong>{i.name}</strong>
                            <small>
                              {tr("متاح ", "Available ")}
                              {i.stock}{" "}
                              {i.unit === "KG"
                                ? tr("كجم", "kg")
                                : tr("قطعة", "pc")}
                            </small>
                            <b>
                              {money(priceFor(i, 1))} <Plus size={19} />
                            </b>
                          </button>
                        );
                      })}
                    </div>
                    {!filtered.length && (
                      <p>
                        {tr(
                          "مفيش أصناف مطابقة. جرّب اسم أو كود تاني.",
                          "No matches. Try another name or SKU.",
                        )}
                      </p>
                    )}
                    {filtered.length > limit && (
                      <button className="more" onClick={() => show(limit + 24)}>
                        {tr("عرض المزيد", "Show more")}
                      </button>
                    )}
                  </section>
                  <aside id="cart">
                    <h2>
                      <ShoppingBasket />
                      {tr(" سلة البيع", " Cart")}
                    </h2>
                    {!cashier && (
                      <div className="held-sales">
                        {rows.length > 0 && (
                          <button
                            className="hold-sale"
                            disabled={
                              busy ||
                              !!action.error ||
                              mixed ||
                              data.baskets.length >= 30 ||
                              (credit && (!selectedBuyer || invalidDeposit))
                            }
                            onClick={() =>
                              action.mutate({
                                basketAction: "hold",
                                accountId: buyer || null,
                                card,
                                paid: credit ? Number(paid) : 0,
                                due: credit ? due || null : null,
                                lines: rows.map((i) => ({
                                  sku: i.sku,
                                  quantity: quantities[i.sku],
                                })),
                              })
                            }
                          >
                            <PauseCircle size={18} />
                            {tr(" تعليق الفاتورة", " Hold invoice")}
                          </button>
                        )}
                        {data.baskets.length > 0 && (
                          <details>
                            <summary>
                              {tr("الفواتير المعلقة (", "Held invoices (")}
                              {data.baskets.length})
                            </summary>
                            <small>
                              {tr(
                                "الأسعار والكميات حسب المخزون الحالي.",
                                "Prices and quantities reflect current stock.",
                              )}{" "}
                              {rows.length
                                ? tr(
                                    "علّق السلة الحالية أو أفرغها قبل الاسترجاع.",
                                    "Hold or clear the current cart before resuming.",
                                  )
                                : tr(
                                    "التعليق لا يحجز المخزون.",
                                    "Holding does not reserve stock.",
                                  )}
                            </small>
                            {data.baskets.map((b) => {
                              const products = b.lines.map((l) =>
                                items.find((i) => i.sku === l.sku),
                              );
                              const unavailable = b.lines.some(
                                (l, n) =>
                                  (products[n]?.stock ?? 0) < l.quantity,
                              );
                              const label = b.accountId
                                ? data.accounts.find(
                                    (a) => a.id === b.accountId,
                                  )?.name
                                : b.card
                                  ? tr("بطاقة", "Card")
                                  : tr("نقدي", "Cash");
                              return (
                                <div className="held-row" key={b.id}>
                                  <strong>
                                    {label} •{" "}
                                    {new Date(b.createdAt).toLocaleTimeString(
                                      tr("ar-EG", "en-GB"),
                                      { hour: "2-digit", minute: "2-digit" },
                                    )}
                                  </strong>
                                  <small>
                                    {b.lines
                                      .map(
                                        (l, n) =>
                                          (products[n]?.name ?? l.sku) +
                                          " × " +
                                          l.quantity,
                                      )
                                      .join("، ")}
                                  </small>
                                  {unavailable && (
                                    <small className="text-red-700">
                                      {tr(
                                        "صنف غير متاح أو رصيده غير كافٍ",
                                        "Unavailable product or insufficient stock",
                                      )}
                                    </small>
                                  )}
                                  <div>
                                    <button
                                      disabled={
                                        busy || !!rows.length || unavailable
                                      }
                                      onClick={() =>
                                        action.mutate({
                                          basketAction: "resume",
                                          id: b.id,
                                        })
                                      }
                                    >
                                      <PlayCircle size={16} />
                                      {tr(" استرجاع", " Resume")}
                                    </button>
                                    <button
                                      disabled={busy}
                                      onClick={() =>
                                        ask({
                                          kind: "archive",
                                          title: tr(
                                            "إلغاء الفاتورة المعلقة؟",
                                            "Discard held invoice?",
                                          ),
                                          description: tr(
                                            "هتمسح المسودة من غير أي حركة في المخزون أو الخزنة.",
                                            "This removes the draft without changing stock or cash.",
                                          ),
                                          label: tr(
                                            "حذف المسودة",
                                            "Discard draft",
                                          ),
                                          accept: () =>
                                            action.mutate({
                                              basketAction: "discard",
                                              id: b.id,
                                            }),
                                        })
                                      }
                                    >
                                      <Discard size={16} />
                                      {tr(" حذف", " Remove")}
                                    </button>
                                  </div>
                                </div>
                              );
                            })}
                          </details>
                        )}
                      </div>
                    )}
                    {notice && (
                      <p role="status" className="badge my-4">
                        {notice}
                        <button
                          className="block underline mt-1"
                          onClick={() => navigate(3)}
                        >
                          {tr("عرض الفاتورة", "View invoice")}
                        </button>
                      </p>
                    )}
                    {error}
                    {!rows.length && (
                      <div className="empty">
                        <ShoppingBasket size={46} />
                        {tr(
                          "اختار صنف عشان تبدأ الفاتورة",
                          "Choose a product to start a sale",
                        )}
                      </div>
                    )}
                    {rows.map((i) => {
                      const n = quantities[i.sku];
                      return (
                        <div className="line" key={i.sku}>
                          <strong>{i.name}</strong>
                          <div className="flex items-center gap-3">
                            <button
                              aria-label={tr("تقليل", "Decrease")}
                              disabled={busy}
                              onClick={() => change(i.sku, n - 1)}
                            >
                              <Minus size={15} />
                            </button>
                            {n}
                            <button
                              aria-label={tr("زيادة", "Increase")}
                              disabled={busy || n + 1 > i.stock}
                              onClick={() => change(i.sku, n + 1)}
                            >
                              <Plus size={15} />
                            </button>
                            <b className="ms-auto">
                              {i.original > i.price && (
                                <del className="block text-xs opacity-60">
                                  {money(n * i.original)}
                                </del>
                              )}
                              {money(n * i.price)}
                            </b>
                          </div>
                        </div>
                      );
                    })}
                    <div className="total">
                      {tr("الإجمالي ", "Total ")}
                      <b>{money(total)}</b>
                    </div>
                    {!cashier && (
                      <div className="book-payment">
                        <strong>{tr("نوع الفاتورة", "Payment type")}</strong>
                        <div
                          role="group"
                          aria-label={tr("نوع الفاتورة", "Payment type")}
                          className="pay-mode"
                        >
                          <button
                            disabled={busy}
                            aria-pressed={!credit && !card}
                            onClick={() => chooseBuyer(0)}
                          >
                            <Banknote size={18} />
                            {tr(" نقدي", " Cash")}
                          </button>
                          <button
                            disabled={busy}
                            aria-pressed={card}
                            onClick={() => {
                              chooseBuyer(0);
                              setCard(true);
                            }}
                          >
                            <CreditCard size={18} />
                            {tr(" بطاقة", " Card")}
                          </button>
                          <button
                            disabled={busy}
                            aria-pressed={credit}
                            onClick={() => !credit && chooseBuyer(null)}
                          >
                            <BookOpen size={18} />
                            {tr(" آجل", " Credit")}
                          </button>
                        </div>
                        {card && (
                          <div className="split-sale">
                            <label>
                              <input
                                type="checkbox"
                                checked={mixed}
                                disabled={busy}
                                onChange={(e) =>
                                  setSplit(e.target.checked ? "" : null)
                                }
                              />
                              {tr(
                                " تقسيم بين نقدي وبطاقة",
                                " Split cash and card",
                              )}
                            </label>
                            {mixed && (
                              <>
                                <label>
                                  {tr("مبلغ البطاقة", "Card amount")}
                                  <input
                                    disabled={busy}
                                    type="number"
                                    step=".01"
                                    min=".01"
                                    value={split ?? ""}
                                    onChange={(e) => setSplit(e.target.value)}
                                  />
                                </label>
                                <strong>
                                  {invalidSplit
                                    ? tr(
                                        "أدخل مبلغًا أقل من الإجمالي وأكبر من صفر",
                                        "Enter a positive amount below the total",
                                      )
                                    : tr("نقدي ", "Cash ") +
                                      money(total - Number(split))}
                                </strong>
                              </>
                            )}
                          </div>
                        )}
                        {credit && (
                          <>
                            <strong>
                              {tr(
                                "الفاتورة على حساب مين؟",
                                "Who is buying on credit?",
                              )}
                            </strong>
                            {buyers.length > 0 && (
                              <select
                                aria-label={tr("صاحب الفاتورة", "Buyer")}
                                disabled={busy}
                                value={buyer ?? ""}
                                onChange={(e) =>
                                  chooseBuyer(Number(e.target.value) || null)
                                }
                              >
                                <option value="">
                                  {tr(
                                    "اختار العميل أو الشركة",
                                    "Choose a customer or company",
                                  )}
                                </option>
                                {buyers.map((a) => (
                                  <option key={a.id} value={a.id}>
                                    {a.kind === "company"
                                      ? tr("شركة", "Company")
                                      : tr("عميل", "Customer")}{" "}
                                    • {a.name} (#{a.id})
                                  </option>
                                ))}
                              </select>
                            )}
                            {!selectedBuyer && (
                              <form
                                className="quick-buyer"
                                onSubmit={(e) => {
                                  e.preventDefault();
                                  const fields = new FormData(e.currentTarget);
                                  action.mutate(
                                    {
                                      action: "create",
                                      kind:
                                        fields.get("type") === "company"
                                          ? "company"
                                          : "customer",
                                      name: String(fields.get("name")).trim(),
                                    },
                                    {
                                      onSuccess: (next) =>
                                        chooseBuyer(
                                          next.accounts[
                                            next.accounts.length - 1
                                          ].id,
                                        ),
                                    },
                                  );
                                }}
                              >
                                <small>
                                  {buyers.length
                                    ? tr(
                                        "أو أضف حساب جديد",
                                        "Or add an account",
                                      )
                                    : tr(
                                        "أضف حساب عشان تسجّل عليه الفاتورة",
                                        "Create an account for this invoice",
                                      )}
                                </small>
                                <select
                                  disabled={busy}
                                  name="type"
                                  aria-label={tr(
                                    "نوع الحساب الجديد",
                                    "New account type",
                                  )}
                                >
                                  <option value="customer">
                                    {tr("عميل", "Customer")}
                                  </option>
                                  <option value="company">
                                    {tr("شركة مشترية", "Business customer")}
                                  </option>
                                </select>
                                <input
                                  name="name"
                                  aria-label={tr(
                                    "اسم العميل أو الشركة",
                                    "Customer or company name",
                                  )}
                                  placeholder={tr(
                                    "اسم العميل أو الشركة",
                                    "Customer or company name",
                                  )}
                                  disabled={busy}
                                  required
                                  maxLength={80}
                                  pattern=".*\S.*"
                                />
                                <button disabled={busy}>
                                  {tr(
                                    "إضافة واختيار الحساب",
                                    "Create and select account",
                                  )}
                                </button>
                              </form>
                            )}
                          </>
                        )}
                        {selectedBuyer && (
                          <>
                            <small>
                              {tr(
                                "الرصيد السابق على ",
                                "Previous balance for ",
                              )}
                              {selectedBuyer.name} •{" "}
                              {money(selectedBuyer.balance)}
                            </small>
                            {available != null && (
                              <div className="text-sm" aria-live="polite">
                                {tr("المتاح للآجل ", "Available credit ")}
                                <b>{money(available)}</b>
                                {exceedsLimit &&
                                  (available === 0 ? (
                                    <p className="text-red-800">
                                      {tr(
                                        "الحد مستنفد. اختار نقدي أو حصّل دفعة من الحساب.",
                                        "Credit limit reached. Choose cash or collect a payment.",
                                      )}
                                    </p>
                                  ) : (
                                    <>
                                      <p className="text-red-800">
                                        {tr(
                                          "أقل دفعة مطلوبة ",
                                          "Minimum deposit ",
                                        )}
                                        {money(minimumPaid)}
                                      </p>
                                      <button
                                        className="underline"
                                        disabled={busy}
                                        onClick={() =>
                                          setPaid(minimumPaid.toFixed(2))
                                        }
                                      >
                                        {tr("استخدام أقل دفعة", "Use minimum")}
                                      </button>
                                    </>
                                  ))}
                              </div>
                            )}
                            <label>
                              {tr("مدفوع الآن", "Paid now")}
                              <input
                                aria-label={tr("مدفوع الآن", "Paid now")}
                                disabled={busy}
                                type="number"
                                placeholder="0.00"
                                step=".01"
                                min="0"
                                value={paid}
                                onChange={(e) => setPaid(e.target.value)}
                              />
                            </label>
                            <label>
                              {tr("الاستحقاق", "Due date")}
                              <input
                                type="date"
                                disabled={busy}
                                value={due}
                                onChange={(e) => setDue(e.target.value)}
                              />
                            </label>
                            {total > 0 && (
                              <p>
                                {invalidDeposit
                                  ? tr(
                                      "اكتب دفعة أقل من الإجمالي، بحد أقصى رقمين بعد العلامة.",
                                      "Enter less than the total, with up to two decimals.",
                                    )
                                  : tr("المتبقي على ", "Balance for ") +
                                    selectedBuyer.name +
                                    " • " +
                                    money(total - Number(paid))}
                              </p>
                            )}
                          </>
                        )}
                        <button
                          className="text-sm underline"
                          disabled={busy}
                          onClick={() => {
                            navigate(4);
                            window.scrollTo(0, 0);
                          }}
                        >
                          {tr(
                            "دفتر الآجل وإضافة حساب",
                            "Open credit ledger or add account",
                          )}
                        </button>
                      </div>
                    )}
                    <button
                      className="primary w-full"
                      disabled={
                        !rows.length ||
                        busy ||
                        !!action.error ||
                        invalidSplit ||
                        (credit &&
                          (!selectedBuyer || invalidDeposit || exceedsLimit))
                      }
                      onClick={() =>
                        card
                          ? ask({
                              kind: "card",
                              title: tr(
                                "تم الدفع على جهاز البطاقة؟",
                                "Payment approved on the terminal?",
                              ),
                              description:
                                tr(
                                  "تأكد من نجاح دفع ",
                                  "Confirm the payment of ",
                                ) +
                                money(mixed ? Number(split) : total) +
                                (mixed
                                  ? tr(
                                      " على جهاز البطاقة واستلام ",
                                      " on the terminal and collect ",
                                    ) +
                                    money(total - Number(split)) +
                                    tr(" نقدًا", " in cash")
                                  : tr(
                                      " على الجهاز الخارجي. التسجيل هنا لا يسحب من البطاقة ولا يغيّر درج النقدية.",
                                      " on the external terminal. Recording it here does not charge the card or change drawer cash.",
                                    )),
                              label: tr("تأكيد تسجيل الدفع", "Confirm payment"),
                              accept: () => action.mutate("sales"),
                            })
                          : action.mutate("sales")
                      }
                    >
                      {card ? <CreditCard /> : <Banknote />}{" "}
                      {card
                        ? mixed
                          ? tr("تسجيل الدفع المختلط", "Record split payment")
                          : tr("تسجيل البيع بالبطاقة", "Record card sale")
                        : credit
                          ? tr("إتمام البيع الآجل", "Complete credit sale")
                          : tr("إتمام البيع النقدي", "Complete cash sale")}
                    </button>
                  </aside>
                </div>
                {rows.length > 0 && (
                  <a href="#cart" className="mobile">
                    {tr("عرض السلة • ", "View cart • ")}
                    {money(total)}
                  </a>
                )}
              </>
            )}
          </div>
        </main>
      )}
    </>
  );
}
