import { useState } from "react";
import { tr } from "./language";
import type { Item } from "./store-types";
import type { Row } from "./purchases";

export function PurchasePaste({
  items,
  rows,
  append,
  cancel,
}: {
  items: Item[];
  rows: Row[];
  append: (lines: Row[]) => void;
  cancel: () => void;
}) {
  const [error, setError] = useState("");
  function parse(text: string) {
    if (text.length > 15000)
      return setError(
        tr(
          "النص طويل جدًا. انسخ أعمدة الكود والكمية والتكلفة فقط، بحد أقصى ١٠٠ صنف.",
          "Input too long. Copy only code, quantity and cost for up to 100 products.",
        ),
      );
    const lines: Row[] = [];
    const seen = new Set(rows.map((r) => r.sku));
    const codes = new Map<string, Item>();
    for (const item of items) {
      codes.set(item.sku.toUpperCase(), item);
      codes.set(item.barcode, item);
      for (const alias of item.aliases ?? []) codes.set(alias, item);
    }
    for (const [index, line] of text.split(/\r?\n/).entries()) {
      if (!line.trim()) continue;
      const fail = (message: string) =>
        setError(tr("السطر ", "Row ") + (index + 1) + " — " + message);
      if (seen.size >= 100)
        return fail(
          tr("الحد ١٠٠ صنف للفاتورة.", "Limit of 100 items per invoice."),
        );
      const cells = line
        .replace(/[٠-٩]/g, (d) => String(d.charCodeAt(0) - 1632))
        .replaceAll("٫", ".")
        .split(line.includes("\t") ? "\t" : ",")
        .map((c) => c.trim());
      if (cells.length !== 3)
        return fail(
          tr(
            "انسخ ٣ أعمدة بدون العناوين.",
            "Copy three columns without headers.",
          ),
        );
      const [code, quantity, cost] = cells;
      const item = codes.get(code.toUpperCase());
      if (!item)
        return fail(
          tr(
            "الكود غير موجود في الأصناف النشطة.",
            "No active product matches this code.",
          ),
        );
      if (seen.has(item.sku))
        return fail(
          tr(
            "الصنف مكرر. اجمع الكمية في سطر واحد.",
            "Duplicate product. Combine quantities in one row.",
          ),
        );
      if (
        !(item.unit === "KG" ? /^\d+(?:\.\d{1,3})?$/ : /^\d+$/).test(
          quantity,
        ) ||
        +quantity <= 0 ||
        +quantity > 1000000
      )
        return fail(
          tr(
            "القطع بأعداد صحيحة والوزن لحد ٣ منازل عشرية.",
            "Use whole pieces or up to 3 decimal places for kilograms.",
          ),
        );
      if (!/^\d+(\.\d{1,2})?$/.test(cost) || +cost <= 0 || +cost > 1000000)
        return fail(
          tr(
            "راجع تكلفة الوحدة. استخدم منزلتين عشريتين بحد أقصى.",
            "Check unit cost. Use up to two decimal places.",
          ),
        );
      lines.push({ sku: item.sku, quantity, cost });
      seen.add(item.sku);
    }
    if (!lines.length)
      return setError(
        tr("الصق بنود الفاتورة أولاً.", "Paste the invoice rows first."),
      );
    append(lines);
  }
  return (
    <form
      className="invoice-paste"
      onSubmit={(e) => {
        e.preventDefault();
        parse(String(new FormData(e.currentTarget).get("lines") ?? ""));
      }}
    >
      <label htmlFor="paste-lines">
        {tr(
          "انسخ ٣ أعمدة من Excel بدون العناوين بالترتيب ده",
          "Copy three Excel columns in this order without headers",
        )}
      </label>
      <b>
        {tr(
          "كود الصنف أو الباركود • الكمية • تكلفة الوحدة",
          "SKU or barcode • Quantity • Unit cost",
        )}
      </b>
      <textarea
        id="paste-lines"
        name="lines"
        dir="ltr"
        required
        rows={4}
        spellCheck={false}
        placeholder={"QA-0001\t3\t8.25\nQA-0002\t1\t12"}
        onChange={() => setError("")}
      />
      {error && (
        <p className="text-red-700" role="alert">
          {error}
        </p>
      )}
      <div className="flex items-center gap-4">
        <button className="primary">
          {tr("إضافة للمراجعة", "Add for review")}
        </button>
        <button type="button" onClick={cancel}>
          {tr("إلغاء", "Cancel")}
        </button>
      </div>
    </form>
  );
}
