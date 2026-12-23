import { tr } from "./language";
import { persistent } from "./store-mode";
import { useState } from "react";
import { UserPlus, ShieldCheck, MonitorSmartphone } from "lucide-react";
import { useConfirmation } from "./confirmation";
import type { Invoice } from "./invoices";
import "./team.css";

type Role = "cashier" | "manager";
export type Employee = {
  name: string;
  role: Role;
  active: boolean;
  owner: boolean;
  builtIn: boolean;
};
export type EmployeeCommand =
  | { action: "create"; name: string; role: Role; password: string }
  | { action: "enable" | "disable"; name: string }
  | { action: "role"; name: string; role: Role }
  | { action: "password"; name: string; password: string };
const label = () => ({
  cashier: tr("كاشير", "Cashier"),
  manager: tr("مدير", "Manager"),
});
const rights = () => ({
  cashier: tr(
    "بيع نقدي وعرض وطباعة فواتيره فقط.",
    "Cash sales and access to their own invoices only.",
  ),
  manager: persistent
    ? tr(
        "كل أقسام المتجر بما فيها الأرباح والمرتجعات. إدارة الموظفين للمدير الأساسي فقط.",
        "All sections including profit and returns. Only the owner can manage staff.",
      )
    : tr(
        "كل أقسام المتجر، بما فيها الأرباح والمرتجعات وإعادة ضبط الديمو. إدارة الموظفين للمدير الأساسي فقط.",
        "All sections including profit, returns and demo reset. Only the owner can manage staff.",
      ),
});

export function Team({
  sellers,
  employees,
  invoices,
  busy,
  submit,
}: {
  employees: Employee[];
  sellers?: { seller: string; count: number; sales: number }[];
  invoices: Invoice[];
  busy: boolean;
  submit: (command: EmployeeCommand) => Promise<void>;
}) {
  const [role, select] = useState<Role>("cashier");
  const [editing, edit] = useState("");
  const [error, warn] = useState("");
  const [notice, tell] = useState("");
  const { ask, dialog } = useConfirmation();
  const stats = new Map<string, { sales: number; count: number }>();
  if (sellers) for (const s of sellers) stats.set(s.seller, s);
  else
    for (const i of invoices) {
      if (!i.soldBy) continue;
      const s = stats.get(i.soldBy) ?? { sales: 0, count: 0 };
      s.sales += Math.round(i.total * 100) - Math.round(i.refunded * 100);
      s.count++;
      stats.set(i.soldBy, s);
    }
  async function send(command: EmployeeCommand, form?: HTMLFormElement) {
    warn("");
    tell("");
    try {
      await submit(command);
      form?.reset();
      edit("");
      if (command.action === "create") select("cashier");
      tell(
        (command.action === "create"
          ? tr("تمت إضافة ", "Added ")
          : tr("تم تحديث حساب ", "Updated account ")) + command.name,
      );
    } catch (e) {
      warn(
        e instanceof Error
          ? e.message
          : tr("تعذّر حفظ التعديل.", "Could not save changes."),
      );
    }
  }
  function confirm(
    command: EmployeeCommand,
    description: string,
    form?: HTMLFormElement,
  ) {
    ask({
      kind: "staff",
      title:
        tr("تأكيد التعديل لحساب ", "Confirm changes for ") + command.name + "؟",
      description,
      label: tr("تأكيد التعديل", "Confirm changes"),
      accept: () => void send(command, form),
    });
  }
  return (
    <div className="team">
      {dialog}
      <section className="panel">
        <h2>
          <UserPlus size={21} />
          {tr("إضافة موظف", "Add employee")}
        </h2>
        <p>
          {tr(
            "الموظف يدخل من زر «موظف» بنفس الاسم وكلمة المرور.",
            "Choose Employee at sign-in and use this name and password.",
          )}{" "}
          {persistent
            ? tr(
                "إيقاف الحساب بيحتفظ بسجل الموظف.",
                "Disabling an account keeps its history.",
              )
            : tr(
                "استخدم بيانات تجريبية فقط، الحسابات بتنتهي بانتهاء جلسة الديمو.",
                "Use sample credentials only. Accounts expire with the demo session.",
              )}
        </p>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            const form = e.currentTarget;
            const fields = new FormData(form);
            const name = String(fields.get("name")).trim();
            const password = String(fields.get("password"));
            if (name.length < 2 || !password.trim())
              return warn(
                tr("راجع الاسم وكلمة المرور.", "Check name and password."),
              );
            const cmd: EmployeeCommand = {
              action: "create",
              name,
              role,
              password,
            };
            if (role === "manager") confirm(cmd, rights().manager, form);
            else void send(cmd, form);
          }}
        >
          <label>
            {tr("اسم الموظف", "Employee name")}
            <input
              name="name"
              minLength={2}
              maxLength={36}
              autoComplete="off"
              required
              disabled={busy}
              placeholder={tr("مثلاً أحمد حسن", "e.g. Ahmed Hassan")}
            />
          </label>
          <label>
            {tr("صلاحية الموظف", "Employee role")}
            <select
              value={role}
              disabled={busy}
              onChange={(e) => select(e.target.value as Role)}
            >
              <option value="cashier">{tr("كاشير", "Cashier")}</option>
              <option value="manager">{tr("مدير", "Manager")}</option>
            </select>
          </label>
          <label>
            {tr("كلمة مرور مؤقتة", "Temporary password")}
            <input
              name="password"
              type="password"
              minLength={8}
              maxLength={128}
              required
              disabled={busy}
              autoComplete="new-password"
              placeholder={tr("٨ أحرف على الأقل", "At least 8 characters")}
            />
          </label>
          <button className="primary" disabled={busy || employees.length >= 32}>
            {tr("إضافة الحساب", "Add account")}
          </button>
        </form>
        <small>
          {employees.length >= 32
            ? tr(
                "وصلت للحد الأقصى، ٣٢ حساب.",
                "Limit reached. Maximum 32 accounts.",
              )
            : rights()[role]}
        </small>
      </section>
      {error && (
        <p role="alert" className="warn">
          {error}
        </p>
      )}
      {notice && (
        <p role="status" className="badge">
          {notice}
        </p>
      )}
      <section className="panel">
        <h2>
          {tr("فريق المتجر (", "Store team (")}
          {employees.length})
        </h2>
        <p>
          {tr(
            "صافي المبيعات بعد المرتجعات. إيقاف الحساب بيمنع تسجيل الدخول وبيحتفظ بفواتيره.",
            "Net sales after returns. Disabling an account blocks sign-in and keeps its invoices.",
          )}
        </p>
        {employees.map((e) => {
          const { name } = e;
          const Icon = e.role === "manager" ? ShieldCheck : MonitorSmartphone;
          const next = e.role === "cashier" ? "manager" : "cashier";
          const s = stats.get(name);
          return (
            <article key={name} aria-label={name}>
              <div className="team-identity">
                <Icon size={20} />
                <b>{name}</b>
                <small>
                  {e.owner ? tr("مدير أساسي", "Owner") : label()[e.role]} ·{" "}
                  {e.active ? tr("نشط", "Active") : tr("موقوف", "Disabled")}
                </small>
              </div>
              <div>
                <small>
                  {tr("الفواتير ", "Invoices ")}
                  {s?.count ?? 0}
                </small>
                <strong className="block">
                  {((s?.sales ?? 0) / 100).toFixed(2)}
                  {tr(" ج.م", " EGP")}
                </strong>
              </div>
              {!e.owner && (
                <div className="team-actions">
                  {!e.builtIn && (
                    <button
                      disabled={busy}
                      onClick={() =>
                        confirm(
                          { action: "role", name, role: next },
                          tr("الصلاحية الجديدة ", "New role ") +
                            label()[next] +
                            " • " +
                            rights()[next],
                        )
                      }
                    >
                      {tr("تحويل إلى ", "Switch to ")}
                      {label()[next]}
                    </button>
                  )}
                  <button
                    disabled={busy}
                    onClick={() => edit(editing === name ? "" : name)}
                  >
                    {editing === name
                      ? tr("إلغاء", "Cancel")
                      : tr("تغيير كلمة المرور", "Change password")}
                  </button>
                  <button
                    disabled={busy}
                    onClick={() =>
                      confirm(
                        { action: e.active ? "disable" : "enable", name },
                        e.active
                          ? tr(
                              "الموظف مش هيقدر يدخل لحد ما تفعّل حسابه تاني.",
                              "This employee cannot sign in until you reactivate the account.",
                            )
                          : tr(
                              "الموظف هيقدر يدخل بصلاحياته الحالية.",
                              "This employee can sign in with the current role.",
                            ),
                      )
                    }
                  >
                    {e.active
                      ? tr("إيقاف الحساب", "Disable account")
                      : tr("تفعيل الحساب", "Enable account")}
                  </button>
                </div>
              )}
              {!e.owner && editing === name && (
                <form
                  key={name}
                  onSubmit={(event) => {
                    event.preventDefault();
                    const form = event.currentTarget;
                    void send(
                      {
                        action: "password",
                        name,
                        password: String(new FormData(form).get("password")),
                      },
                      form,
                    );
                  }}
                >
                  <label>
                    {tr("كلمة المرور الجديدة", "New password")}
                    <input
                      type="password"
                      required
                      minLength={8}
                      maxLength={128}
                      name="password"
                      autoComplete="new-password"
                      disabled={busy}
                    />
                  </label>
                  <button className="primary" disabled={busy}>
                    {tr("حفظ كلمة المرور", "Save password")}
                  </button>
                </form>
              )}
            </article>
          );
        })}
      </section>
    </div>
  );
}
