import { Brand } from "./brand";
import { CookieSettings } from "./cookie-settings";
import { tr, LanguageButton } from "./language";
import { useState } from "react";
import { persistent } from "./store-mode";
import { ShieldCheck, MonitorSmartphone, LockKeyhole } from "lucide-react";

export type StaffRole = "demo" | "manager" | "cashier";
export type StaffInput =
  | { manager: string; cashier: string; activation?: string }
  | { role: "employee"; name: string; password: string }
  | { role: "manager" | "cashier"; password: string };

export function StaffForm({
  setup,
  busy,
  error,
  submit,
  back,
}: {
  setup: boolean;
  busy: boolean;
  error: string;
  submit: (input: StaffInput) => void;
  back: () => void;
}) {
  const [role, select] = useState<"manager" | "cashier" | "employee">(
    "manager",
  );
  const [validation, warn] = useState("");
  return (
    <main className="staff-wrap wrap">
      <section className="panel staff-card">
        <div className="auth-brand"><Brand /><CookieSettings notice /></div>
        <div className="flex items-center justify-between gap-3">
          <span className="badge flex gap-2 items-center">
            <LockKeyhole size={16} />
            {persistent
              ? tr("متجر محلي • SQL Server", "Local store • SQL Server")
              : tr("جلسة تجريبية", "Demo session")}
          </span>
          <LanguageButton />
        </div>
        <h1>
          {setup
            ? tr("إعداد حسابات الموظفين", "Set up staff accounts")
            : tr("تسجيل الدخول", "Sign in")}
        </h1>
        <p>
          {persistent && setup
            ? tr(
                "أدخل كود التفعيل من ملف first-run.txt، واختار كلمتي مرور مختلفتين للمدير والكاشير، ٨ أحرف على الأقل لكل حساب.",
                "Enter the activation code from first-run.txt and set different manager and cashier passwords of at least 8 characters each.",
              )
            : setup
              ? tr(
                  "اختار كلمتي مرور مختلفتين للتجربة فقط، كل واحدة ٨ أحرف على الأقل. متستخدمش كلمة مرور حقيقية.",
                  "Choose two different demo passwords of at least 8 characters each. Never use a real password.",
                )
              : tr(
                  "اختار حسابك عشان تكمل في نفس جلسة المتجر.",
                  "Choose your account to continue this store session.",
                )}
        </p>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            const form = new FormData(e.currentTarget);
            const field = (key: string) => String(form.get(key) ?? "");
            warn("");
            if (setup) {
              const manager = field("manager"),
                cashier = field("cashier");
              if (manager === cashier)
                return warn(
                  tr(
                    "اختار كلمة مرور مختلفة لكل حساب.",
                    "Choose a different password for each account.",
                  ),
                );
              if (!manager.trim() || !cashier.trim())
                return warn(
                  tr(
                    "كلمة المرور مينفعش تكون مسافات بس.",
                    "Passwords cannot contain only spaces.",
                  ),
                );
              submit({
                manager,
                cashier,
                activation: persistent ? field("activation") : undefined,
              });
            } else if (role === "employee")
              submit({
                role,
                name: field("username").trim(),
                password: field("password"),
              });
            else submit({ role, password: field("password") });
          }}
        >
          <fieldset disabled={busy}>
            {setup ? (
              <>
                {persistent && (
                  <label>
                    {tr("كود التفعيل", "Activation code")}
                    <input
                      name="activation"
                      autoComplete="off"
                      dir="ltr"
                      type="password"
                      required
                      maxLength={64}
                    />
                  </label>
                )}
                <label>
                  <b>
                    <ShieldCheck size={19} />
                    {tr("كلمة مرور المدير", "Manager password")}
                  </b>
                  <small>
                    {tr(
                      "كل الأقسام، بما فيها الأرباح والمرتجعات والخزينة.",
                      "All sections, including profit, returns and cash management.",
                    )}
                  </small>
                  <input
                    name="manager"
                    aria-label={tr("كلمة مرور المدير", "Manager password")}
                    type="password"
                    minLength={8}
                    maxLength={128}
                    required
                    autoComplete="new-password"
                  />
                </label>
                <label>
                  <b>
                    <MonitorSmartphone size={19} />
                    {tr("كلمة مرور الكاشير", "Cashier password")}
                  </b>
                  <small>
                    {tr(
                      "بيع نقدي ومراجعة وطباعة فواتير الكاشير فقط.",
                      "Cash sales and viewing or printing your own invoices only.",
                    )}
                  </small>
                  <input
                    name="cashier"
                    aria-label={tr("كلمة مرور الكاشير", "Cashier password")}
                    type="password"
                    minLength={8}
                    maxLength={128}
                    required
                    autoComplete="new-password"
                  />
                </label>
              </>
            ) : (
              <>
                <div className="flex gap-2">
                  <button
                    type="button"
                    className="stockToggle"
                    aria-pressed={role === "manager"}
                    onClick={() => select("manager")}
                  >
                    <ShieldCheck size={18} />
                    {tr("المدير", "Manager")}
                  </button>
                  <button
                    type="button"
                    className="stockToggle"
                    aria-pressed={role === "cashier"}
                    onClick={() => select("cashier")}
                  >
                    <MonitorSmartphone size={18} />
                    {tr("الكاشير", "Cashier")}
                  </button>
                  <button
                    type="button"
                    className="stockToggle"
                    aria-pressed={role === "employee"}
                    onClick={() => select("employee")}
                  >
                    {tr("موظف", "Employee")}
                  </button>
                </div>
                {role === "employee" ? (
                  <label>
                    {tr("اسم الموظف", "Employee name")}
                    <input
                      name="username"
                      maxLength={36}
                      required
                      autoComplete="username"
                    />
                  </label>
                ) : (
                  <input
                    hidden
                    name="username"
                    readOnly
                    value={role}
                    autoComplete="username"
                  />
                )}
                <label>
                  {tr("كلمة المرور", "Password")}
                  <input
                    name="password"
                    key={role}
                    type="password"
                    required
                    minLength={8}
                    maxLength={128}
                    autoComplete="current-password"
                  />
                </label>
              </>
            )}
            {(validation || error) && (
              <p role="alert" className="warn">
                {validation || error}
              </p>
            )}
            <button className="primary">
              {setup
                ? tr(
                    "تفعيل الحسابات والدخول كمدير",
                    "Activate and sign in as manager",
                  )
                : tr("دخول", "Sign in")}
            </button>
            {!persistent && (
              <button type="button" onClick={back}>
                {setup
                  ? tr("إلغاء", "Cancel")
                  : tr("الرجوع للرئيسية", "Back to home")}
              </button>
            )}
          </fieldset>
        </form>
        <small>
          {persistent
            ? tr(
                "البيانات محفوظة على الخادم المحلي. تسجيل الدخول صالح لمدة ٨ ساعات. ",
                "Data is saved on your local server. Sign-in lasts 8 hours. ",
              )
            : tr(
                "الحسابات والبيانات بتنتهي مع جلسة الديمو، ومدتها ٣٠ دقيقة من بدايتها. ",
                "Accounts and data expire 30 minutes after the demo starts. ",
              )}
          {tr(
            "تسجيل الخروج بيقفل المتجر في كل تبويبات المتصفح.",
            "Signing out locks the store in every browser tab.",
          )}
        </small>
      </section>
    </main>
  );
}
