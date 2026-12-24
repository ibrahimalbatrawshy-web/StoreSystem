import { Cookie, X } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { preference, savePreference, tr } from "./language";
import { persistent } from "./store-mode";

export function CookieSettings({ notice = false }: { notice?: boolean }) {
  const ref = useRef<HTMLDialogElement>(null);
  const [show, setShow] = useState(false);
  const [remember, setRemember] = useState(false);
  const [failed, setFailed] = useState(false);
  useEffect(() => {
    setShow(preference() === null);
    const sync = (e: StorageEvent) => {
      if (e.key === null || e.key === "dokkanji:preferences:1")
        setShow(preference() === null);
    };
    window.addEventListener("storage", sync);
    return () => window.removeEventListener("storage", sync);
  }, []);
  function open() {
    setRemember(preference() === "language");
    ref.current?.showModal();
  }
  function choose(language: boolean) {
    const saved = savePreference(language);
    setFailed(!saved);
    setShow(false);
    ref.current?.close();
  }
  const label = tr("إعدادات الكوكيز", "Cookie settings");
  const essentials = tr("الضروري فقط", "Essential only");
  return (
    <>
      <button
        type="button"
        className="privacy-trigger"
        aria-label={label}
        title={label}
        onClick={open}
      >
        <Cookie size={19} aria-hidden="true" />
      </button>
      {notice && show && (
        <aside
          className="privacy-bar"
          aria-label={tr("ملفات تعريف الارتباط", "Cookies")}
        >
          <p>
            <strong>{tr("خصوصيتك في دكّانجي", "Privacy at Dokkanji")}</strong>{" "}
            {tr(
              "بنستخدم كوكيز ضرورية للجلسة وبنحفظ السلة في التبويب. تحب نفتكر لغتك في الزيارات الجاية؟",
              "We use essential session cookies and keep your cart in this tab. Remember your language on future visits?",
            )}{" "}
            <button type="button" className="privacy-more" onClick={open}>
              {tr("التفاصيل", "Details")}
            </button>
          </p>
          <div>
            <button type="button" onClick={() => choose(false)}>
              {essentials}
            </button>
            <button type="button" onClick={() => choose(true)}>
              {tr("تذكّر اللغة", "Remember language")}
            </button>
          </div>
        </aside>
      )}
      {failed && (
        <small role="status">
          {tr(
            "المتصفح منع حفظ اختيارك. تقدر تكمّل من غير حفظ.",
            "Your browser blocked saving this choice. You can continue without saving.",
          )}
        </small>
      )}
      <dialog
        ref={ref}
        className="privacy-modal"
        aria-labelledby="privacy-heading"
        dir={tr("rtl", "ltr")}
      >
        <div className="privacy-title">
          <h2 id="privacy-heading">{label}</h2>
          <button
            type="button"
            onClick={() => ref.current?.close()}
            aria-label={tr("إغلاق الإعدادات", "Close settings")}
          >
            <X size={20} />
          </button>
        </div>
        <p>
          {tr(
            "الكوكيز ملفات صغيرة بيرسلها المتصفح مع طلبات الموقع. دكّانجي ما بيستخدمش كوكيز إعلانات أو تحليلات خارجية.",
            "Cookies are small values your browser sends with site requests. Dokkanji uses no advertising or third-party analytics cookies.",
          )}
        </p>
        <h3>
          {tr("الجلسة والدخول • ضروري", "Session and sign-in • required")}
        </h3>
        {persistent ? (
          <p>
            <bdi>store-local-staff</bdi> —{" "}
            {tr(
              "معرّف دخول الموظف للمتجر لمدة تصل إلى ٨ ساعات. تسجيل الخروج ينهي الدخول. بيانات المتجر محفوظة على الخادم.",
              "Staff sign-in ID for up to 8 hours. Signing out ends access. Store records remain on the server.",
            )}
          </p>
        ) : (
          <p>
            <bdi>store-demo</bdi> —{" "}
            {tr(
              "بيربط المتصفح بتجربتك لمدة ٣٠ دقيقة من بدايتها. استخدم بيانات وهمية فقط.",
              "Links this browser to your demo for 30 minutes from the start. Use fictional data only.",
            )}{" "}
            <bdi>store-staff</bdi> —{" "}
            {tr(
              "لدخول الموظف لو فعّلت الحسابات، لحد الخروج أو نهاية التجربة.",
              "For staff access if enabled, until logout or demo expiry.",
            )}
          </p>
        )}
        <p>
          {tr(
            "ملفات الدخول دي مش متاحة لكود الصفحة. حظرها ممكن يمنع تسجيل الدخول أو استكمال الجلسة.",
            "Page scripts cannot read these cookies. Blocking them can prevent sign-in or session recovery.",
          )}
        </p>
        <h3>{tr("التخزين داخل التبويب", "Tab storage")}</h3>
        <p>
          {tr(
            "علشان ترجع لنفس الشاشة بعد التحديث، بنخزّن مؤقتًا اللغة والسلة والبحث والفلاتر ومسودات ونوع الدفع ومعرّف العميل المحدد. التخزين ده منفصل عن الكوكيز وبيستمر طول جلسة التبويب. على جهاز مشترك سجّل خروج واقفل التبويبات بعد الشغل.",
            "To restore your screen on refresh, tab storage keeps the language, cart, search, filters, drafts, payment selection and selected buyer ID for the tab session. On shared devices, sign out and close all tabs after work.",
          )}
        </p>
        <label>
          <input
            type="checkbox"
            checked={remember}
            onChange={(e) => setRemember(e.target.checked)}
          />
          {tr(
            "تذكّر اللغة بين الزيارات • اختياري",
            "Remember language across visits • optional",
          )}
        </label>
        <p>
          {tr(
            "بنحفظ اختيار الخصوصية محليًا على المتصفح لحد ما تغيّره أو تمسح بيانات الموقع. اللغة بتتحفظ للزيارات الجاية بموافقتك فقط. اختيار الضروري فقط بيمسح تفضيل اللغة الدائم من غير ما يغيّر لغة التبويب الحالي.",
            "This browser stores your privacy choice until you change it or clear site data. Only opting in saves the language across visits. Essential only removes the saved language without switching this tab.",
          )}
        </p>
        <h3>
          {tr(
            "تغيير الاختيار أو مسح البيانات",
            "Change or clear your settings",
          )}
        </h3>
        <p>
          {tr(
            "افتح رمز الكوكيز لتعديل اختيارك. للمسح الكامل، احفظ شغلك وسجّل خروج، ثم افتح إعدادات المتصفح ← بيانات المواقع واحذف بيانات الموقع ده. ممكن تفقد المسودات والوصول للجلسة. مسح المتصفح ما بيحذفش فواتير المتجر المحفوظة على الخادم.",
            "Reopen the cookie icon to update your choice. To clear site data, finish your work, sign out, then remove this site in your browser’s site data settings. You may lose drafts and session access. Clearing browser data does not delete posted store invoices on the server.",
          )}
        </p>
        <div className="privacy-actions">
          <button type="button" onClick={() => choose(false)}>
            {essentials}
          </button>
          <button type="button" onClick={() => choose(remember)}>
            {tr("حفظ الاختيار", "Save choice")}
          </button>
        </div>
      </dialog>
    </>
  );
}
