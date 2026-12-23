import { tr } from "./language";
import { useState } from "react";
import { Barcode, PackagePlus, PencilLine } from "lucide-react";
import type { Item } from "./page";

type Fields = Pick<Item, "name" | "category" | "barcode" | "price"> & {
  openingCost?: number;
};
export type ProductCommand =
  | ({ operation: "create"; unit: string; openingStock: number } & Fields)
  | ({ operation: "edit"; sku: string } & Fields)
  | { operation: "archive" | "restore"; sku: string };

export type ProductActions = {
  busy: boolean;
  submit: (command: ProductCommand, done: (items: Item[]) => void) => void;
};

// Local EAN-13 labels. Keep the store's own codes separate from supplier labels.
function generateBarcode(items: Item[], current: string) {
  const used = new Set(items.map((item) => item.barcode));
  used.add(current);
  let seed = crypto.getRandomValues(new Uint32Array(1))[0];
  for (;;) {
    const base = "28" + String(seed++).padStart(10, "0");
    const sum = [...base].reduce(
      (total, digit, i) => total + Number(digit) * (i % 2 ? 3 : 1),
      0,
    );
    const code = base + ((10 - (sum % 10)) % 10);
    if (!used.has(code)) return code;
  }
}

export function ProductEditor({
  item,
  items,
  busy,
  save,
  cancel,
  forPurchase = false,
}: {
  item: Item | null;
  items: Item[];
  busy: boolean;
  save: (command: ProductCommand) => void;
  cancel: () => void;
  forPurchase?: boolean;
}) {
  const [barcode, setBarcode] = useState(item?.barcode ?? "");
  const [unit, setUnit] = useState(item?.unit ?? "PCS");
  const [error, setError] = useState("");
  const Icon = item ? PencilLine : PackagePlus;
  return (
    <form
      className="product-editor"
      onSubmit={(event) => {
        event.preventDefault();
        const data = new FormData(event.currentTarget);
        const field = (key: string) => String(data.get(key) ?? "").trim();
        const fields = {
          name: field("name"),
          category: field("category"),
          barcode: field("barcode"),
          price: Number(field("price")),
          openingCost: field("openingCost")
            ? Number(field("openingCost"))
            : undefined,
        };
        if (!fields.name || !fields.category)
          return setError(
            tr("اكتب اسم الصنف والفئة.", "Enter a product name and category."),
          );
        if (
          items.some((i) => i.sku !== item?.sku && i.barcode === fields.barcode)
        )
          return setError(
            tr(
              "الباركود مستخدم لصنف تاني. راجع الأصناف المؤرشفة كمان.",
              "Barcode already in use. Check archived products too.",
            ),
          );
        save(
          item
            ? { operation: "edit", sku: item.sku, ...fields }
            : {
                operation: "create",
                ...fields,
                unit,
                openingStock: Number(field("stock")),
              },
        );
      }}
    >
      <h2>
        <Icon size={22} />
        {item
          ? tr("تعديل الصنف", "Edit product")
          : tr("إضافة صنف", "Add product")}
      </h2>
      <p>
        {item
          ? tr(
              "التعديلات هتظهر في المبيعات الجديدة. الفواتير السابقة هتفضل بنفس بياناتها.",
              "Changes apply to new sales. Previous invoices keep their original details.",
            )
          : forPurchase
            ? tr(
                "الصنف هيتحفظ برصيد صفر حتى لو لغيت الفاتورة. الكمية والتكلفة هيتسجّلوا عند الاستلام.",
                "The product is saved with zero stock even if you cancel the invoice. Stock and cost update on receipt.",
              )
            : tr(
                "كود الصنف بيتولّد تلقائيًا. الصنف هيتضاف للمخزون والكاشير.",
                "The SKU is generated automatically. The product will appear in inventory and checkout.",
              )}
      </p>
      <div className="product-fields">
        <label>
          {tr("اسم الصنف", "Product name")}
          <input
            autoFocus
            required
            name="name"
            defaultValue={item?.name}
            maxLength={100}
            placeholder={tr("مثلاً قهوة ٢٥٠ جم", "e.g. Coffee 250 g")}
          />
        </label>
        <label>
          {tr("الفئة", "Category")}
          <input
            required
            name="category"
            defaultValue={item?.category}
            maxLength={60}
            list="product-categories"
            placeholder={tr(
              "اختار أو اكتب فئة جديدة",
              "Choose or enter a category",
            )}
          />
        </label>
        <datalist id="product-categories">
          {[...new Set(items.map((i) => i.category))].map((c) => (
            <option key={c} value={c} />
          ))}
        </datalist>
        <div className="barcode-field">
          <div className="flex items-center justify-between gap-2">
            <label htmlFor="product-barcode">{tr("الباركود", "Barcode")}</label>
            {!item && (
              <button
                type="button"
                className="generate-code"
                disabled={busy}
                onClick={() => {
                  setBarcode(generateBarcode(items, barcode));
                  setError("");
                }}
              >
                <Barcode size={17} />
                {tr("توليد باركود", "Generate barcode")}
              </button>
            )}
          </div>
          <input
            id="product-barcode"
            required
            name="barcode"
            inputMode="numeric"
            pattern="[0-9]{6,20}"
            maxLength={20}
            value={barcode}
            onChange={(e) => setBarcode(e.target.value)}
            placeholder={tr("من 6 إلى 20 رقم", "6 to 20 digits")}
          />
        </div>
        <label>
          {tr("سعر البيع بالجنيه", "Selling price in EGP")}
          <input
            required
            name="price"
            type="number"
            min=".01"
            step=".01"
            max="1000000"
            defaultValue={item?.price}
            placeholder="0.00"
          />
        </label>
        {!forPurchase &&
          item?.lastCost == null &&
          item?.openingCost == null && (
            <label>
              {tr(
                "تكلفة الوحدة الافتتاحية (اختياري)",
                "Opening unit cost (optional)",
              )}
              <input
                name="openingCost"
                type="number"
                min=".01"
                max="1000000"
                step=".01"
                placeholder={tr("للمبيعات الجديدة فقط", "New sales only")}
              />
            </label>
          )}
        {!item && (
          <>
            <label>
              {tr("وحدة البيع", "Selling unit")}
              <select value={unit} onChange={(e) => setUnit(e.target.value)}>
                <option value="PCS">{tr("قطعة", "pc")}</option>
                <option value="KG">{tr("كجم كامل", "Whole kg")}</option>
              </select>
            </label>
            {!forPurchase && (
              <label>
                {tr("الرصيد الافتتاحي", "Opening stock")}
                <input
                  required
                  name="stock"
                  type="number"
                  min="0"
                  max="1000000"
                  step="1"
                  defaultValue="0"
                />
              </label>
            )}
          </>
        )}
      </div>
      {error && (
        <p role="alert" className="text-red-700">
          {error}
        </p>
      )}
      <div className="flex items-center gap-5">
        <button className="primary" disabled={busy}>
          {item
            ? tr("حفظ التعديلات", "Save changes")
            : forPurchase
              ? tr("حفظ وإضافة للفاتورة", "Save and add to invoice")
              : tr("حفظ الصنف", "Save product")}
        </button>
        <button type="button" disabled={busy} onClick={cancel}>
          {tr("إلغاء", "Cancel")}
        </button>
      </div>
    </form>
  );
}
