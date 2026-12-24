import { persistent } from "./store-mode";
import { tr } from "./language";
export class CashError extends Error {}
export class StaffLocked extends Error {}
export class SetupRequired extends Error {}
export async function post(path: string, data?: unknown) {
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
