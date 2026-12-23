import { tr } from "./language";
import Image from "next/image";
import "./showcase.css";
import { useEffect, useRef, useState } from "react";
import {
  ArrowLeft,
  ArrowUpLeft,
  Barcode,
  Boxes,
  ChartColumn,
  ReceiptText,
  ScanLine,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  RotateCcw,
  ZoomIn,
  ZoomOut,
  Monitor,
  Maximize2,
  X,
  Globe,
  Mail,
  MessageCircle,
  Wallet,
  Truck,
  PackagePlus,
  PauseCircle,
  Database,
  Languages,
} from "lucide-react";
import portrait from "./ibrahim.webp";

const links = () => [
  ["features", tr("المميزات", "Features")],
  ["walkthrough", tr("طريقة الاستخدام", "How it works")],
  ["developer", tr("المطوّر", "Developer")],
  ["faq", tr("أسئلة شائعة", "FAQ")],
];
const features = () => [
  {
    icon: ScanLine,
    screen: "pos",
    title: tr("البيع والباركود", "Sales and barcodes"),
    web: tr(
      "نقطة البيع • نقدي أو بطاقة أو آجل مع دفعة مقدمة اختيارية.",
      "Point of sale • Cash, card or credit with an optional deposit.",
    ),
    desktop: tr(
      "شاشة الكاشير • نقدي أو بطاقة أو آجل، مع مراجعة حد الائتمان.",
      "Checkout • Cash, card or credit with credit limit checks.",
    ),
    action: tr("افتح الكاشير", "Open checkout"),
    view: 0,
  },
  {
    icon: ReceiptText,
    screen: "invoices",
    title: tr("الفواتير والمرتجعات", "Invoices and returns"),
    web: tr(
      "الفواتير • طباعة ومرتجع كلي أو جزئي، وتسوية المتبقي على الحساب.",
      "Invoices • Print, process partial or full returns and adjust account balances.",
    ),
    desktop: tr(
      "فواتير البيع والمرتجعات • إعادة الطباعة ومرتجعات النقدي والآجل.",
      "Sales invoices • Reprint receipts and return cash or credit purchases.",
    ),
    action: tr("افتح الفواتير", "Open invoices"),
    view: 3,
  },
  {
    icon: Boxes,
    screen: "stock",
    title: tr("متابعة المخزون", "Stock tracking"),
    web: tr(
      "المخزون • راقب النواقص، وسجّل الجرد الفعلي وراجع سجل العجز والزيادة.",
      "Inventory • Track low stock, count products and review shortages and surpluses.",
    ),
    desktop: tr(
      "المخزون والحركات • الرصيد المتاح والمحجوز وتكلفة المخزون وسجل الحركات.",
      "Inventory • Available and reserved stock, valuation and movement history.",
    ),
    action: tr("راجع المخزون", "Check stock"),
    view: 2,
  },
  {
    icon: ChartColumn,
    screen: "reports",
    title: tr("تحليل المبيعات", "Sales analysis"),
    web: tr(
      "لوحة التحكم • تابع الربح ومساهمة الأصناف حسب السنة والشهر، أو جرّب نموذج ٢٠٢٦.",
      "Dashboard • See profit and product share by month or year, or explore the 2026 example.",
    ),
    desktop: tr(
      "تحليل المبيعات والشراء • اقتراحات الشراء وتقارير الأرباح وأعمار الديون.",
      "Sales and purchasing • Reorder suggestions, profit and debt aging reports.",
    ),
    action: tr("قارن الشهور", "Compare months"),
    view: 1,
  },
  {
    icon: Wallet,
    screen: "credit",
    title: tr("الآجل والشكك", "Credit accounts"),
    web: tr(
      "الآجل • تحديد سقف مديونية لكل عميل وشركة، وتحصيل الدفعات ومتابعة الاستحقاق وديون الموردين.",
      "Credit • Set limits, collect payments and track due dates and supplier balances.",
    ),
    desktop: tr(
      "الآجل والشكك • تحصيل من العملاء وسداد للموردين من واقع الفواتير.",
      "Credit accounts • Collect from customers and pay suppliers against invoices.",
    ),
    action: tr("افتح دفتر الحسابات", "Open ledger"),
    view: 4,
  },
  {
    icon: PackagePlus,
    screen: "products",
    title: tr("الأصناف والأسعار", "Products and prices"),
    web: tr(
      "المخزون • أضف صنف بالباركود والرصيد الافتتاحي، وعدّل سعر البيع أو أرشف الصنف.",
      "Inventory • Add barcodes and opening stock, update prices or archive products.",
    ),
    action: tr("إدارة الأصناف", "Product management"),
    view: 2,
    desktop: tr(
      "الأصناف والمنتجات • سجّل الباركود والوحدة وسعر الشراء والبيع.",
      "Products • Record barcodes, units, costs and selling prices.",
    ),
  },
  {
    icon: Truck,
    screen: "supply",
    title: tr("استلام المشتريات", "Receiving stock"),
    web: tr(
      "المشتريات • استلم أكتر من صنف، وسجّل المدفوع والمتبقي في حساب المورد.",
      "Purchases • Receive multiple items and record payments and supplier balances.",
    ),
    action: tr("استلم فاتورة مورد", "Receive goods"),
    view: 5,
    desktop: tr(
      "المشتريات والموردين • استلم فاتورة متعددة الأصناف وسجّل الدفعة النقدية والمتبقي.",
      "Purchases • Enter multiple items and track cash paid and the remaining balance.",
    ),
  },
  {
    icon: PauseCircle,
    screen: "pos",
    title: tr("تعليق الفواتير", "Held invoices"),
    web: tr(
      "نقطة البيع • علّق لحد ٣٠ فاتورة واسترجعها بالأسعار الحالية من غير حجز للمخزون.",
      "Checkout • Hold up to 30 invoices without reserving stock. Resume at current prices.",
    ),
    action: tr("جرّب التعليق", "Try holding a sale"),
    view: 0,
    desktop: tr(
      "شاشة الكاشير • علّق فاتورة وارجع لها بعد خدمة عميل تاني.",
      "Checkout • Hold an invoice while you serve another customer.",
    ),
  },
  {
    icon: Wallet,
    screen: "cash",
    title: tr("الورديات والمصروفات", "Shifts and expenses"),
    web: tr(
      "الخزينة • تابع النقدية وسجّل المصروفات وقارن الرصيد الفعلي بالمتوقع عند الإقفال.",
      "Cash drawer • Record expenses and compare actual cash with the expected balance at closing.",
    ),
    action: tr("جرّب الخزينة", "Try cash management"),
    view: 6,
    desktop: tr(
      "الخزنة والشيفتات • افتح وردية وسجّل المصروفات وراجع فرق الإقفال.",
      "Cash drawer • Open a shift, record expenses and check the closing variance.",
    ),
  },
];
const platformFacts = () => [
  {
    icon: Database,
    title: tr("حفظ البيانات", "Data storage"),
    web: tr(
      "جلسة خاصة لمدة ٣٠ دقيقة. التحديث بيرجعك لنفس الشاشة.",
      "Private 30-minute session. Refresh to return to the same screen.",
    ),
    desktop: tr(
      "حفظ دائم في قاعدة SQL Server الخاصة بالمتجر.",
      "Persistent storage in your store’s SQL Server database.",
    ),
  },
  {
    icon: Languages,
    title: tr("لغة الواجهة", "Interface language"),
    web: tr(
      "العربية والإنجليزية على الموبايل والكمبيوتر.",
      "Arabic and English on mobile and desktop browsers.",
    ),
    desktop: tr(
      "العربية والإنجليزية على Windows.",
      "Arabic and English on Windows.",
    ),
  },
];
const steps = () => [
  {
    name: tr("اختار الصنف", "Choose a product"),
    text: tr(
      "اكتب QA-0001 في البحث. هتلاقي سكر 500 جم بسعر 11.11 جنيه للعبوة. ضيف عبوتين للسلة.",
      "Search for QA-0001 to find 500 g sugar at EGP 11.11 per pack. Add two packs.",
    ),
    stock: 158,
    paid: "0.00",
    refund: "0.00",
    net: "0.00",
  },
  {
    name: tr("سجّل البيع", "Record a sale"),
    text: tr(
      "اضغط «إتمام البيع النقدي». هتتسجل فاتورة بـ 22.22 جنيه، والرصيد هينقص عبوتين.",
      "Select “Complete cash sale”. The invoice totals EGP 22.22 and stock falls by two packs.",
    ),
    stock: 156,
    paid: "22.22",
    refund: "0.00",
    net: "22.22",
  },
  {
    name: tr("رجّع عبوة", "Return one pack"),
    text: tr(
      "افتح الفاتورة واختار عبوة واحدة صالحة للبيع. بعد رد ثمنها، هترجع للمخزون ويتعدّل صافي المبيعات.",
      "Open the invoice and mark one pack as resalable. The refund restores stock and adjusts net sales.",
    ),
    stock: 157,
    paid: "22.22",
    refund: "11.11",
    net: "11.11",
  },
];
const faq = () => [
  [
    tr(
      "هل محتاج أسجّل أو أنزّل برنامج؟",
      "Do I need an account or an installation?",
    ),
    tr(
      "تقدر تجرّب الويب من غير تسجيل. افتح «إعداد الحسابات» لتفعيل المدير والكاشير، وبعدها من «الموظفين» أضف حساب لكل موظف وتابع مبيعاته. الحسابات والبيانات خاصة بالجلسة ومدتها ٣٠ دقيقة.",
      "Try the web demo without signing up. Select “Set up accounts” to enable manager and cashier access, then use Staff to add employees and view sales. Accounts and data last for your private 30-minute session.",
    ),
  ],
  [
    tr(
      "هل التجربة هتغيّر بيانات المتجر؟",
      "Will the demo change my store data?",
    ),
    tr(
      "كل عمليات البيع والمرتجعات هنا تجريبية ومفصولة عن قاعدة بيانات برنامج Windows. زر «ابدأ من جديد» بيمسح معاملات الجلسة ويرجّع المخزون لحالته الأصلية.",
      "Demo sales and returns are separate from the Windows database. “Start over” clears session transactions and restores the original stock.",
    ),
  ],
  [
    tr(
      "ليه مبيعات الجلسة مختلفة عن التقرير السنوي؟",
      "Why do session sales differ from the annual example?",
    ),
    tr(
      "تقرير الجلسة بيتحدّث من فواتيرك ومصروفاتك. نموذج ٢٠٢٦ للتجربة مبني على ٢١٦ فاتورة اختبار ومرتجعاتها، ومنفصل عن حركات الجلسة.",
      "Your session report reflects your invoices and expenses. The 2026 example uses 216 separate test invoices and their returns.",
    ),
  ],
  [
    tr(
      "إيه الفرق بين نسخة الويب ونسخة Windows؟",
      "How do the web demo and Windows app differ?",
    ),
    tr(
      "ديمو الويب بيعرض البيع والمرتجعات والمخزون والمشتريات والآجل والخزينة في جلسة مؤقتة. نسخة Windows بتحفظ بياناتك بشكل دائم وبتدعم تعليق الفواتير والعربي والإنجليزي.",
      "The web demo lets you try sales, returns, inventory, purchasing, credit and cash management in a temporary session. The Windows app saves your data permanently.",
    ),
  ],
];

type Props = {
  busy: boolean;
  start: (view: number, example?: boolean) => void;
};
export function LandingLinks() {
  return (
    <div
      role="navigation"
      aria-label={tr("أقسام الصفحة", "Page sections")}
      className="landing-links"
    >
      {links().map(([id, label]) => (
        <a key={id} href={"#" + id}>
          {label}
        </a>
      ))}
    </div>
  );
}

function Device({
  frame,
  shot,
}: {
  frame: "duo" | "phone" | "mac";
  shot: string;
}) {
  const surface = (
    <>
      <Image src={"/showcase/" + frame + ".webp"} alt="" fill unoptimized />
      <span className="hardware-display">
        <Image key={shot} src={shot} alt="" fill unoptimized />
      </span>
    </>
  );
  return (
    <span className={"hardware hardware-" + frame}>
      {frame !== "phone" && <span className="fixed-panel">{surface}</span>}
      <span className="moving-panel">{surface}</span>
    </span>
  );
}

function FeatureGallery({ busy, start }: Props) {
  const [platform, setPlatform] = useState<"web" | "desktop">("web");
  const [selected, select] = useState(0);
  const dialog = useRef<HTMLDialogElement>(null);
  const stage = useRef<HTMLButtonElement>(null);
  const [visible, setVisible] = useState(false);
  useEffect(() => {
    const observer = new IntersectionObserver(
      ([entry]) => {
        if (entry.isIntersecting) {
          setVisible(true);
          observer.disconnect();
        }
      },
      { threshold: 0.25 },
    );
    if (stage.current) observer.observe(stage.current);
    return () => observer.disconnect();
  }, []);
  const items = features();
  const [replay, setReplay] = useState(0);
  const pointer = useRef<{ id: number; x: number; y: number } | null>(null);
  const swiped = useRef(false);
  const move = (step: number) =>
    select((current) => (current + step + items.length) % items.length);
  const forward = tr("ArrowLeft", "ArrowRight");
  const [folded, setFolded] = useState(false);
  const [actualSize, setActualSize] = useState(false);
  function navigate(event: React.KeyboardEvent) {
    if (event.altKey || event.ctrlKey || event.metaKey) return;
    if (event.key === "ArrowLeft" || event.key === "ArrowRight") {
      event.preventDefault();
      move(event.key === forward ? 1 : -1);
    }
  }
  const replayLabel = tr("إعادة حركة فتح الجهاز", "Replay device opening");
  const item = items[selected];
  const web = platform === "web";
  const screen = web && item.screen === "products" ? "stock" : item.screen;
  const shot = "/showcase/" + (web ? "open" : "mac") + "-" + screen + ".webp";
  const phoneShot = "/showcase/folded-" + screen + ".webp";
  const devices = [
    {
      label: tr("ويب مفتوح", "Unfolded"),
      src: shot,
      width: 1869,
      height: 1314,
    },
    {
      label: tr("ويب مطوي", "Folded"),
      src: phoneShot,
      width: 699,
      height: 1017,
    },
    { label: "Windows", src: shot, width: 1314, height: 827 },
  ];
  const device = devices[web ? (folded ? 1 : 0) : 2];
  const alt = item.title + " · " + (web ? tr("الويب", "Web") : "Windows");
  return (
    <section id="features" className="block-wrap">
      <div className="gallery-heading">
        <h2>{tr("مميزات النظام", "System features")}</h2>
        <div
          className="platform-switch"
          role="group"
          aria-label={tr("اختار النسخة", "Choose platform")}
        >
          <button aria-pressed={web} onClick={() => setPlatform("web")}>
            <Globe size={19} />
            {tr("الويب", "Web")}
          </button>
          <button aria-pressed={!web} onClick={() => setPlatform("desktop")}>
            <Monitor size={19} />
            {tr("الديسكتوب", "Desktop")}
          </button>
        </div>
      </div>
      <div className="gallery-body">
        <select
          className="feature-select"
          aria-label={tr("اختار الميزة", "Choose feature")}
          value={selected}
          onChange={(e) => select(Number(e.target.value))}
        >
          {items.map(({ title }, i) => (
            <option key={i} value={i}>
              {title}
            </option>
          ))}
        </select>
        <div
          className="feature-picker"
          role="group"
          aria-label={tr("اختار الميزة", "Choose feature")}
        >
          {items.map(({ icon: Icon, title }, i) => (
            <button
              key={i}
              aria-pressed={selected === i}
              onClick={() => select(i)}
            >
              <Icon size={19} />
              {title}
            </button>
          ))}
        </div>
        <div className="feature-preview">
          <button
            ref={stage}
            className="device-stage"
            data-visible={visible}
            aria-label={tr("تكبير صورة ", "Enlarge ") + alt}
            onKeyDown={navigate}
            onPointerDown={(event) => {
              swiped.current = false;
              if (!event.isPrimary || event.button !== 0) {
                pointer.current = null;
                return;
              }
              pointer.current = {
                id: event.pointerId,
                x: event.clientX,
                y: event.clientY,
              };
              event.currentTarget.setPointerCapture(event.pointerId);
            }}
            onPointerCancel={() => {
              pointer.current = null;
            }}
            onPointerUp={(event) => {
              const origin = pointer.current;
              pointer.current = null;
              if (origin?.id !== event.pointerId) return;
              const dx = event.clientX - origin.x;
              const dy = event.clientY - origin.y;
              swiped.current = Math.hypot(dx, dy) > 12;
              // A browser can suppress the synthetic click immediately after a swipe.
              if (!swiped.current && event.pointerType === "touch") {
                dialog.current?.showModal();
              }
              if (Math.abs(dx) >= 42 && Math.abs(dx) > Math.abs(dy) * 1.5)
                move(dx > 0 === (forward === "ArrowLeft") ? 1 : -1);
            }}
            onClick={(event) => {
              if (
                !dialog.current?.open &&
                (!swiped.current || event.detail === 0)
              )
                dialog.current?.showModal();
            }}
          >
            <span
              key={platform + replay}
              className={"hardware-set " + platform}
            >
              {web ? (
                <>
                  <Device frame="duo" shot={shot} />
                  <Device frame="phone" shot={phoneShot} />
                </>
              ) : (
                <Device frame="mac" shot={shot} />
              )}
            </span>
            <span className="zoom-icon">
              <Maximize2 size={17} />
            </span>
          </button>
          <div className="preview-controls">
            <button
              aria-label={tr("الميزة السابقة", "Previous feature")}
              onClick={() => move(-1)}
            >
              <ChevronRight size={19} />
            </button>
            <span className="preview-steps" aria-hidden="true">
              {items.map((feature, i) => (
                <span key={feature.title} data-current={selected === i} />
              ))}
            </span>
            <button
              aria-label={tr("الميزة التالية", "Next feature")}
              onClick={() => move(1)}
            >
              <ChevronLeft size={19} />
            </button>
            <button
              className="preview-replay"
              title={replayLabel}
              aria-label={replayLabel}
              onClick={() => setReplay((n) => n + 1)}
            >
              <RotateCcw size={18} />
            </button>
          </div>
          <div className="feature-caption" aria-live="polite">
            <div>
              <h3>{item.title}</h3>
              <p>{item[platform]}</p>
            </div>
            {web ? (
              <button disabled={busy} onClick={() => start(item.view)}>
                {item.action}
                <ArrowLeft size={17} />
              </button>
            ) : (
              <strong dir="ltr">
                <Monitor size={17} />
                Windows
              </strong>
            )}
          </div>
        </div>
      </div>
      <div className="platform-facts">
        {platformFacts().map(({ icon: Icon, title, ...fact }) => (
          <div key={title}>
            <Icon size={21} />
            <div>
              <b>{title}</b>
              <p>{fact[platform]}</p>
            </div>
          </div>
        ))}
      </div>
      <dialog
        ref={dialog}
        className="shot-zoom"
        aria-label={item.title + " · " + device.label}
        onKeyDown={(event) => {
          if (
            !actualSize ||
            event.target !== event.currentTarget.querySelector(".shot-window")
          )
            navigate(event);
        }}
        onClose={() => {
          setActualSize(false);
          setFolded(false);
        }}
        onClick={(e) => {
          if (e.target === e.currentTarget) dialog.current?.close();
        }}
      >
        <div className="shot-toolbar">
          <button
            onClick={() => dialog.current?.close()}
            aria-label={tr("إغلاق", "Close")}
          >
            <X size={21} />
          </button>
          <div
            className="shot-devices"
            role="group"
            aria-label={tr("شكل العرض", "Preview device")}
          >
            {devices.map((option, index) => (
              <button
                key={option.label}
                aria-pressed={option === device}
                onClick={() => {
                  setPlatform(index === 2 ? "desktop" : "web");
                  setFolded(index === 1);
                  setActualSize(false);
                }}
              >
                {option.label}
              </button>
            ))}
          </div>
          <button
            aria-label={
              actualSize
                ? tr("احتواء الصورة", "Fit image")
                : tr("الحجم الأصلي", "Actual size")
            }
            onClick={() => setActualSize(!actualSize)}
          >
            {actualSize ? <ZoomOut size={21} /> : <ZoomIn size={21} />}
          </button>
        </div>
        <div
          className="shot-window"
          key={device.src}
          data-actual={actualSize}
          tabIndex={actualSize ? 0 : -1}
        >
          <Image
            src={device.src}
            alt={item.title + " · " + device.label}
            width={device.width}
            height={device.height}
            unoptimized
          />
        </div>
        <div className="shot-footer">
          <button
            aria-label={tr("الميزة السابقة", "Previous feature")}
            onClick={() => move(-1)}
          >
            <ChevronRight />
          </button>
          <strong aria-live="polite">
            {item.title}{" "}
            <small dir="ltr">
              {selected + 1} / {items.length}
            </small>
          </strong>
          <button
            aria-label={tr("الميزة التالية", "Next feature")}
            onClick={() => move(1)}
          >
            <ChevronLeft />
          </button>
        </div>
      </dialog>
    </section>
  );
}

export function LandingSections({ busy, start }: Props) {
  const [index, select] = useState(0);
  const step = steps()[index];
  return (
    <div className="landing">
      <FeatureGallery busy={busy} start={start} />
      <section className="block-wrap duo credit-pitch">
        <div>
          <p className="eyebrow">{tr("دفتر الآجل والشكك", "Credit ledger")}</p>
          <h2>
            {tr("ليك كام؟ وعليك كام؟", "Who owes you, and what do you owe?")}
          </h2>
          <p>
            {tr(
              "لو عميل أو شركة اشتروا منك على الحساب، سجّل المدفوع وحدّد ميعاد الباقي. كل دفعة مرتبطة بفاتورتها، ولو العميل رجّع صنف، قيمته بتتخصم من المديونية الأول. ولو حدّدت سقف للآجل، هتشوف أقل دفعة مطلوبة قبل البيع.",
              "When a customer buys on credit, enter their payment and the due date for the balance. Each payment goes against an invoice. Returns reduce the debt first. Set a credit limit to see the minimum deposit before checkout.",
            )}
          </p>
          <p className="my-4">
            {tr(
              "وفي حساب منفصل، سجّل فواتير الشركات اللي بتورّد لك، وتابع اللي سددته واللي فات ميعاده.",
              "Keep supplier invoices separate and see what you’ve paid and what’s overdue.",
            )}
          </p>
          <button className="primary" disabled={busy} onClick={() => start(4)}>
            {tr("جرّب دفتر الآجل ", "Try the credit ledger ")}
            <ArrowLeft size={18} />
          </button>
        </div>
        <div className="book-example">
          <b>{tr("مثال من كشف حساب عميل", "Sample customer statement")}</b>
          <div>
            {tr("فاتورة بضاعة ", "Goods invoice ")}
            <b>{tr("٥٠٠ ج.م", "EGP 500")}</b>
          </div>
          <div>
            {tr("دفع وقت الشراء ", "Paid at checkout ")}
            <b>{tr("٢٠٠ ج.م", "EGP 200")}</b>
          </div>
          <div>
            {tr("رجّع بضاعة بقيمة ", "Returned goods ")}
            <b>{tr("٥٠ ج.م", "EGP 50")}</b>
          </div>
          <div>
            {tr("المتبقي على العميل ", "Customer balance ")}
            <b>{tr("٢٥٠ ج.م", "EGP 250")}</b>
          </div>
        </div>
      </section>
      <section id="walkthrough">
        <div className="block-wrap duo">
          <div>
            <p className="eyebrow">
              {tr("مثال تفاعلي", "Interactive example")}
            </p>
            <h2>
              {tr("إيه اللي بيتغيّر بعد البيع؟", "What changes after a sale?")}
            </h2>
            <p>
              {tr(
                "اختار أي خطوة وشوف أثرها على الفاتورة والرصيد. المثال ده مش هيغيّر بيانات جلستك.",
                "Choose a step to see how it affects the invoice and stock. This example leaves your session unchanged.",
              )}
            </p>
            <div className="steps">
              {steps().map((s, i) => (
                <button
                  key={s.name}
                  aria-pressed={i === index}
                  onClick={() => select(i)}
                >
                  <span>{i + 1}</span>
                  {s.name}
                </button>
              ))}
            </div>
            <p className="explain" aria-live="polite">
              {step.text}
            </p>
            <button
              className="primary"
              disabled={busy}
              onClick={() => start(0, true)}
            >
              {tr("جرّب بنفسك ", "Try it yourself ")}
              <ArrowLeft size={18} />
            </button>
          </div>
          <div className="sample">
            <div className="slip">
              <div>
                <strong>SystemStore</strong>
                <ReceiptText />
              </div>
              <div>
                {tr("سكر 500 جم ", "Sugar 500 g ")}
                <bdi>QA-0001</bdi>
              </div>
              <div>
                {tr("قيمة البيع ", "Sale value ")}
                <b>
                  {step.paid}
                  {tr(" ج.م", " EGP")}
                </b>
              </div>
              <div>
                {tr("المبلغ المسترد ", "Refund ")}
                <b>
                  {step.refund}
                  {tr(" ج.م", " EGP")}
                </b>
              </div>
              <div className="net">
                {tr("الصافي ", "Net ")}
                <b>
                  {step.net}
                  {tr(" ج.م", " EGP")}
                </b>
              </div>
              <Barcode size={40} />
            </div>
            <div className="balance">
              <Boxes />
              {tr(" المتاح في المخزون ", " Available stock ")}
              <strong>
                {step.stock}
                {tr(" عبوة", " packs")}
              </strong>
            </div>
          </div>
        </div>
      </section>
      <section className="block-wrap duo" id="developer">
        <div className="portrait">
          <Image
            src={portrait}
            sizes="(max-width: 800px) 90vw, 435px"
            alt="Ibrahim Al-Batrawshy"
            unoptimized
          />
        </div>
        <div>
          <p className="eyebrow">{tr("مين المطوّر؟", "Meet the developer")}</p>
          <h2 dir="ltr">Ibrahim Al-Batrawshy</h2>
          <b dir="ltr">Software Engineer</b>
          <p>
            {tr(
              "وأنا صغير اشتغلت سنتين في سوبر ماركت. من الحاجات اللي فضلت في بالي إن لما عميل يرجّع صنف، لازم نعرف هنرجّع له كام، وهل الصنف ينفع يرجع للرف تاني.",
              "When I was younger, I worked in a supermarket for two years. I still remember the questions we had to answer whenever someone returned an item. How much should we refund? Can it go back on the shelf?",
            )}
          </p>
          <p>
            {tr(
              "لما حبيت أطبّق اللي اتعلمته في البرمجة، رجعت لتفاصيل الشغل ده وبنيت SystemStore. بدأت ببرنامج لـ Windows، وعملت ديمو على الويب عشان أي حد يقدر يجرّب نفس المواقف من المتصفح.",
              "I built SystemStore to apply what I’d learned about programming to those everyday situations. I started with a Windows app, then built a web demo so anyone could try it in a browser.",
            )}
          </p>
          <div className="socials">
            <a
              href="https://ibrahim-albatrawshy-sigma-one.vercel.app/"
              target="_blank"
              rel="noreferrer"
            >
              <Globe size={16} /> {tr("البورتفوليو", "Portfolio")}
            </a>
            <a
              href="https://www.linkedin.com/in/ibrahimal-batrawshy/"
              target="_blank"
              rel="noreferrer"
            >
              LinkedIn <ArrowUpLeft size={16} />
            </a>
            <a href="mailto:ibrahimalbatrawshy@gmail.com">
              <Mail size={16} /> {tr("الإيميل", "Email")}
            </a>
            <a
              href="https://wa.me/201113669782"
              target="_blank"
              rel="noreferrer"
            >
              <MessageCircle size={16} /> {tr("واتساب", "WhatsApp")}
            </a>
          </div>
        </div>
      </section>
      <section id="custom" className="block-wrap duo bespoke">
        <div>
          <p className="eyebrow">
            {tr("نظام على مقاس شغلك", "Built for your business")}
          </p>
          <h2>
            {tr(
              "بتدير نشاطك بطريقة مختلفة؟",
              "Does your business work differently?",
            )}
          </h2>
        </div>
        <div>
          <p>
            {tr(
              "أقدر أبني لك نظام يناسب طريقة شغلك، من خطوات البيع وصلاحيات الموظفين لشكل الفاتورة والتقارير اللي محتاج تراجعها آخر اليوم. ابعت لي نوع نشاطك ومثال لمشكلة بتقابلك، ونحدّد سوا إيه اللي محتاج يتنفّذ.",
              "I can tailor the checkout process, staff permissions, invoice design and end-of-day reports to your business. Tell me what you do and one problem you face, and we’ll work out what to build together.",
            )}
          </p>
          <div className="socials">
            <a
              href="https://www.linkedin.com/in/ibrahimal-batrawshy/"
              target="_blank"
              rel="noreferrer"
            >
              {tr("ناقش فكرتك مع إبراهيم ", "Discuss your idea with Ibrahim ")}
              <ArrowUpLeft size={16} />
            </a>
          </div>
        </div>
      </section>
      <section id="faq" className="block-wrap duo">
        <div>
          <p className="eyebrow">{tr("أسئلة شائعة", "FAQ")}</p>
          <h2>{tr("قبل ما تبدأ", "Before you start")}</h2>
        </div>
        <div>
          {faq().map(([q, a]) => (
            <details key={q}>
              <summary>
                {q}
                <ChevronDown size={20} />
              </summary>
              <p>{a}</p>
            </details>
          ))}
        </div>
      </section>
      <footer>
        <div className="block-wrap">
          <div>
            <strong>SystemStore</strong>
            <p>
              {tr(
                "جرّب البيع وتابع المخزون من غير تسجيل.",
                "Try checkout and track stock without signing up.",
              )}
            </p>
          </div>
          <button disabled={busy} className="primary" onClick={() => start(0)}>
            {tr("ابدأ التجربة ", "Start demo ")}
            <ArrowLeft size={18} />
          </button>
        </div>
      </footer>
    </div>
  );
}
