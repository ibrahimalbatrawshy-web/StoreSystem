import { lineCents } from "./amounts";
import { HistoryPages } from "./history-pages";
import { tr } from "./language";
import { useState } from "react";
import { PackagePlus, Plus, Trash2, Truck } from "lucide-react";
import type { Item } from "./store-types";
import type { Account } from "./accounts";
import { useConfirmation } from "./confirmation";
import { useScreenField } from "./resume";
import { ProductEditor, type ProductActions } from "./products";
import { PurchasePaste } from "./purchase-paste";

import { StockExits, type ExitProps, cairoDate } from "./stock-exits";
type Line = {
  sku: string;
  quantity: number;
  cost: number;
  pack: number;
  batch?: string;
  expiry?: string;
  remaining?: number | null;
};
export type PurchaseCommand = {
  supplierId: number;
  reference: string;
  paid: number;
  due?: string;
  lines: Line[];
};
export type Purchase = Omit<PurchaseCommand, "lines" | "due"> & {
  lines: (Line & { name: string; unit: string })[];
  total: number;
  createdAt: string;
  due: string | null;
};
export type Row = {
  sku: string;
  quantity: string;
  cost: string;
  pack?: string;
  batch?: string;
  expiry?: string;
};
type Props = ExitProps & {
  items: Item[];
  createProduct: ProductActions["submit"];
  suppliers: Account[];
  purchases: Purchase[];
  busy: boolean;
  create: (name: string, done: (id: number) => void) => void;
  receive: (command: PurchaseCommand, done: () => void) => void;
};
const cash = (cents: number) => (cents / 100).toFixed(2) + tr(" ج.م", " EGP");
const cents = (value: number) => Math.round(value * 100);
const subtotal = (row: Row) =>
  lineCents(Number(row.cost) || 0, Number(row.quantity) || 0);

export function Purchases({
  items: allItems,
  exits,
  postExit,
  createProduct,
  suppliers,
  purchases,
  busy,
  create,
  receive,
}: Props) {
  const items = allItems.filter((i) => !i.archived);
  const [tool, setTool] = useState<"product" | "paste" | null>(null);
  const [supplierId, choose] = useScreenField<number>(
    "supplierId",
    0,
    undefined,
    true,
  );
  const [reference, setReference] = useScreenField<string>(
    "purchaseRef",
    "",
    undefined,
    true,
  );
  const [paid, setPaid] = useScreenField<string>(
    "purchasePaid",
    "",
    undefined,
    true,
  );
  const [due, setDue] = useScreenField<string>(
    "purchaseDue",
    "",
    undefined,
    true,
  );
  const catalog = new Map(items.map((i) => [i.sku, i]));
  const [rows, setRows] = useScreenField<Row[]>(
    "purchaseRows",
    [],
    (v) =>
      Array.isArray(v) &&
      v.length <= 100 &&
      v.every(
        (row) =>
          row &&
          typeof row.sku === "string" &&
          typeof row.quantity === "string" &&
          typeof row.cost === "string",
      ),
    true,
  );
  const [query, search] = useState("");
  const [notice, tell] = useState("");
  const { ask, dialog } = useConfirmation();
  const supplier = suppliers.find((a) => a.id === supplierId);
  const adding = !suppliers.length || supplierId === -1;
  const duplicate = supplier?.entries.some(
    (e) => e.reference.toLowerCase() === reference.trim().toLowerCase(),
  );
  const matches = query.trim()
    ? items
        .filter((i) =>
          [i.sku, i.name, i.barcode, ...(i.aliases ?? [])].some((s) =>
            s.toLowerCase().includes(query.trim().toLowerCase()),
          ),
        )
        .slice(0, 6)
    : [];
  const total = rows.reduce((sum, row) => sum + subtotal(row), 0);
  const remaining = total - cents(Number(paid));
  const invalid =
    busy ||
    tool !== null ||
    !supplier ||
    !reference.trim() ||
    duplicate ||
    !rows.length ||
    rows.some(
      (r) =>
        !catalog.has(r.sku) || Number(r.cost) <= 0 || Number(r.quantity) <= 0,
    ) ||
    remaining < 0 ||
    total > 99999999999;
  function change(sku: string, patch: Partial<Row>) {
    setRows(rows.map((r) => (r.sku === sku ? { ...r, ...patch } : r)));
  }
  function add(item: Item) {
    setTool(null);
    setRows([
      ...rows,
      { sku: item.sku, quantity: "1", cost: item.lastCost?.toFixed(2) ?? "" },
    ]);
    search("");
    tell("");
  }
  function confirm() {
    if (invalid || !supplier) return;
    const command: PurchaseCommand = {
      supplierId,
      reference: reference.trim(),
      paid: Number(paid),
      due: remaining > 0 && due ? due : undefined,
      lines: rows.map((r) => ({
        sku: r.sku,
        quantity: Number(r.quantity),
        pack: Number(r.pack || 1),
        batch: r.batch?.trim() || undefined,
        expiry: r.expiry || undefined,
        cost: Number(r.cost),
      })),
    };
    ask({
      kind: "purchase",
      title: tr("تأكيد استلام البضاعة", "Confirm delivery"),
      description:
        tr("هنضيف ", "Add ") +
        rows.length +
        tr(" صنف للمخزون من ", " products to stock from ") +
        supplier.name +
        tr(" بإجمالي ", " for a total of ") +
        cash(total) +
        tr(". المتبقي للمورد ", ". Supplier balance ") +
        cash(remaining) +
        ".",
      label: tr("تأكيد الاستلام", "Confirm receipt"),
      accept: () =>
        receive(command, () => {
          setRows([]);
          setPaid("");
          setDue("");
          setReference("");
          search("");
          tell(
            tr("تم استلام فاتورة ", "Received invoice ") +
              command.reference +
              tr(
                " وتحديث المخزون وحساب المورد.",
                " and updated stock and the supplier account.",
              ),
          );
        }),
    });
  }

  return (
    <div className="books purchasing">
      {dialog}
      <StockExits
        {...{ items: allItems, suppliers, purchases, exits, postExit, busy }}
      />
      {notice && (
        <p className="badge" role="status">
          {notice}
        </p>
      )}
      <section className="panel">
        <h2>
          <Truck />
          {tr("فاتورة مورد جديدة", "New supplier invoice")}
        </h2>
        <div className="book-form">
          <select
            aria-label={tr("المورد", "Supplier")}
            disabled={busy}
            value={adding ? -1 : supplierId}
            onChange={(e) => {
              choose(Number(e.target.value));
              tell("");
            }}
          >
            <option value={0} disabled>
              {tr("اختار المورد", "Choose supplier")}
            </option>
            {suppliers.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name}
              </option>
            ))}
            <option value={-1}>{tr("إضافة مورد جديد", "New supplier")}</option>
          </select>
          <input
            aria-label={tr("رقم فاتورة المورد", "Supplier invoice number")}
            placeholder={tr("رقم فاتورة المورد", "Supplier invoice number")}
            disabled={busy}
            maxLength={60}
            value={reference}
            onChange={(e) => {
              setReference(e.target.value);
              tell("");
            }}
          />
        </div>
        {adding && (
          <form
            className="book-form"
            onSubmit={(e) => {
              e.preventDefault();
              const name = String(
                new FormData(e.currentTarget).get("supplier"),
              ).trim();
              if (name) create(name, choose);
            }}
          >
            <input
              aria-label={tr("اسم المورد", "Supplier name")}
              placeholder={tr("اسم المورد", "Supplier name")}
              name="supplier"
              required
              maxLength={80}
              disabled={busy}
            />
            <button className="primary" disabled={busy}>
              {tr("إضافة المورد", "Add supplier")}
            </button>
          </form>
        )}
        {duplicate && (
          <p role="alert" className="text-red-700">
            {tr(
              "رقم الفاتورة مسجّل قبل كده عند المورد ده.",
              "This supplier already has an invoice with that number.",
            )}
          </p>
        )}
        <div className="invoice-tools">
          <b>
            {tr("أصناف الفاتورة", "Invoice items")} ({rows.length}/100)
          </b>
          <button
            className="stockToggle"
            disabled={busy || rows.length >= 100 || !!tool}
            onClick={() => setTool("paste")}
          >
            {tr("لصق من Excel", "Paste from Excel")}
          </button>
          <button
            className="stockToggle"
            disabled={busy || rows.length >= 100 || !!tool}
            onClick={() => setTool("product")}
          >
            <Plus size={16} />
            {tr("صنف جديد", "New product")}
          </button>
        </div>
        {tool === "product" && (
          <ProductEditor
            item={null}
            items={allItems}
            busy={busy}
            forPurchase
            cancel={() => setTool(null)}
            save={(command) => {
              if (command.operation !== "create") return;
              createProduct(command, (next) => {
                const created = next.find((i) => i.barcode === command.barcode);
                if (created) add(created);
              });
            }}
          />
        )}
        {tool === "paste" && (
          <PurchasePaste
            items={items}
            rows={rows}
            cancel={() => setTool(null)}
            append={(lines) => {
              setRows([...rows, ...lines]);
              setTool(null);
              search("");
              tell("");
            }}
          />
        )}
        <label>
          <PackagePlus />
          <input
            aria-label={tr("بحث أصناف الشراء", "Search purchase items")}
            placeholder={tr(
              "ابحث بالاسم أو الكود أو الباركود",
              "Search by name, SKU or barcode",
            )}
            value={query}
            disabled={busy || !!tool}
            onChange={(e) => search(e.target.value)}
            onKeyDown={(e) => {
              if (
                e.key === "Enter" &&
                matches.length === 1 &&
                rows.length < 100 &&
                !rows.some((r) => r.sku === matches[0].sku)
              )
                add(matches[0]);
            }}
          />
        </label>
        {query.trim() && !matches.length && (
          <p className="mt-3">
            {tr(
              "مفيش صنف مطابق. اختار «صنف جديد» لإضافته للفاتورة.",
              "No match. Choose New product to add it to the invoice.",
            )}
          </p>
        )}
        {matches.map((i) => {
          const selected = rows.some((r) => r.sku === i.sku);
          return (
            <button
              key={i.sku}
              className="purchase-match"
              disabled={busy || !!tool || selected || rows.length >= 100}
              onClick={() => add(i)}
            >
              <span>
                {i.name} <small>{i.sku}</small>
              </span>
              {selected ? tr("مضاف", "Added") : <Plus size={18} />}
            </button>
          );
        })}
        {!rows.length && (
          <p className="text-center py-6">
            {tr(
              "اختار الأصناف، وبعدها اكتب الكمية وتكلفة الوحدة لكل صنف.",
              "Select products, then enter each quantity and unit cost.",
            )}
          </p>
        )}
        <form
          onSubmit={(e) => {
            e.preventDefault();
            confirm();
          }}
        >
          <fieldset disabled={busy || !!tool}>
            {rows.map((r) => {
              const item = catalog.get(r.sku);
              if (!item)
                return (
                  <div className="purchase-match" key={r.sku}>
                    {tr("الصنف ", "Product ")}
                    {r.sku}
                    {tr(
                      " غير متاح. استعده من المخزون أو احذفه من الفاتورة.",
                      " Unavailable. Restore in Inventory or remove from invoice.",
                    )}
                    <button
                      type="button"
                      onClick={() =>
                        setRows(rows.filter((x) => x.sku !== r.sku))
                      }
                    >
                      {tr("حذف", "Remove")}
                    </button>
                  </div>
                );
              return (
                <div className="purchase-row" key={r.sku}>
                  <div>
                    <b>{item.name}</b>
                    <small className="block">
                      {r.sku}
                      {tr(" • الرصيد ", " • Stock ")}
                      {item.stock}{" "}
                      {item.unit === "KG" ? tr("كجم", "kg") : tr("قطعة", "pc")}
                    </small>
                  </div>
                  <label>
                    {Number(r.pack) > 1
                      ? tr("عدد الكراتين", "Cartons")
                      : tr("الكمية", "Quantity")}
                    <input
                      type="number"
                      step={item.unit === "KG" ? ".001" : "1"}
                      min={item.unit === "KG" ? ".001" : "1"}
                      max="1000000"
                      required
                      value={r.quantity}
                      onChange={(e) =>
                        change(r.sku, { quantity: e.target.value })
                      }
                    />
                  </label>
                  <label>
                    {Number(r.pack) > 1
                      ? tr("تكلفة الكرتونة", "Carton cost")
                      : tr("تكلفة الوحدة", "Unit cost")}
                    <input
                      type="number"
                      step=".01"
                      min=".01"
                      max="1000000"
                      required
                      placeholder="0.00"
                      value={r.cost}
                      onChange={(e) => change(r.sku, { cost: e.target.value })}
                    />
                  </label>
                  <b>{cash(subtotal(r))}</b>
                  <button
                    type="button"
                    aria-label={tr("حذف ", "Remove ") + item.name}
                    onClick={() => setRows(rows.filter((x) => x.sku !== r.sku))}
                  >
                    <Trash2 size={19} />
                  </button>
                  <details
                    className="lot-fields"
                    open={!!(r.pack || r.batch || r.expiry) || undefined}
                  >
                    <summary>
                      {tr(
                        "التشغيلة والصلاحية والتعبئة",
                        "Batch, expiry and packaging",
                      )}
                    </summary>
                    <div>
                      {item.unit === "PCS" && (
                        <label>
                          {tr("قطع في الكرتونة", "Pieces per carton")}
                          <input
                            type="number"
                            min="1"
                            max="10000"
                            step="1"
                            placeholder="1"
                            value={r.pack ?? ""}
                            onChange={(e) =>
                              change(r.sku, { pack: e.target.value })
                            }
                          />
                        </label>
                      )}
                      <label>
                        {tr("رقم التشغيلة", "Batch number")}
                        <input
                          maxLength={50}
                          value={r.batch ?? ""}
                          onChange={(e) =>
                            change(r.sku, { batch: e.target.value })
                          }
                        />
                      </label>
                      <label>
                        {tr("تاريخ الصلاحية", "Expiry date")}
                        <input
                          type="date"
                          min={cairoDate()}
                          value={r.expiry ?? ""}
                          onChange={(e) =>
                            change(r.sku, { expiry: e.target.value })
                          }
                        />
                      </label>
                    </div>
                    {Number(r.pack) > 1 && (
                      <strong>
                        {tr("هيضاف للمخزون ", "Units received ")}
                        {Number(r.quantity) * Number(r.pack)} {tr("قطعة", "pc")}
                      </strong>
                    )}
                  </details>
                </div>
              );
            })}
            {rows.length > 0 && (
              <>
                <div className="book-form">
                  <label>
                    {tr("المدفوع الآن", "Paid now")}
                    <input
                      type="number"
                      step=".01"
                      min="0"
                      max={total / 100}
                      value={paid}
                      placeholder="0.00"
                      onChange={(e) => setPaid(e.target.value)}
                    />
                  </label>
                  <button
                    type="button"
                    className="stockToggle"
                    onClick={() => setPaid((total / 100).toFixed(2))}
                  >
                    {tr("دفع بالكامل", "Pay in full")}
                  </button>
                  {remaining > 0 && (
                    <label>
                      {tr("الاستحقاق (اختياري)", "Due date (optional)")}
                      <input
                        type="date"
                        value={due}
                        onChange={(e) => setDue(e.target.value)}
                      />
                    </label>
                  )}
                </div>
                {remaining < 0 && (
                  <p role="alert">
                    {tr(
                      "المدفوع أكبر من إجمالي الفاتورة.",
                      "Payment exceeds the invoice total.",
                    )}
                  </p>
                )}
                {total > 99999999999 && (
                  <p role="alert">
                    {tr(
                      "إجمالي الفاتورة أكبر من الحد المسموح.",
                      "Invoice total exceeds the supported limit.",
                    )}
                  </p>
                )}
                <div className="book-totals">
                  <div>
                    {tr("إجمالي الشراء", "Purchase total")}
                    <strong>{cash(total)}</strong>
                  </div>
                  <div>
                    {tr("المتبقي للمورد", "Owed to supplier")}
                    <strong>{cash(Math.max(0, remaining))}</strong>
                  </div>
                </div>
                <button className="primary mt-4" disabled={invalid}>
                  {tr("استلام البضاعة", "Receive goods")}
                </button>
              </>
            )}
          </fieldset>
        </form>
      </section>
      <section className="panel">
        <h2>
          {tr("فواتير المشتريات (", "Purchase invoices (")}
          {purchases.length})
        </h2>
        {!purchases.length && (
          <small>
            {tr(
              "الفواتير المستلمة هتظهر هنا.",
              "Received invoices will appear here.",
            )}
          </small>
        )}
        <HistoryPages rows={purchases}>
          {(p) => {
            const owner = suppliers.find((s) => s.id === p.supplierId)!;
            const left = owner.entries
              .filter((e) => e.reference === p.reference)
              .reduce((sum, e) => sum + cents(e.amount), 0);
            return (
              <details
                className="purchase-history"
                key={JSON.stringify([p.supplierId, p.reference])}
              >
                <summary>
                  {owner.name} • <bdi>{p.reference}</bdi> •{" "}
                  {cash(cents(p.total))} •{" "}
                  {left
                    ? tr("متبقي ", "Remaining ") + cash(left)
                    : tr("مسددة", "Paid")}
                </summary>
                <small>
                  {new Date(p.createdAt).toLocaleString(tr("ar-EG", "en-GB"))}
                  {tr(" • دُفع عند الاستلام ", " • Paid on receipt ")}
                  {cash(cents(p.paid))}{" "}
                  {left > 0 && p.due && tr(" • الاستحقاق ", " • Due ") + p.due}
                </small>
                {p.lines.map((l) => (
                  <p key={l.sku}>
                    {l.name} ({l.sku}) • {l.quantity}{" "}
                    {l.pack > 1
                      ? tr("كرتونة", "cartons") +
                        " (" +
                        l.pack +
                        " × " +
                        tr("قطعة", "pc") +
                        ")"
                      : l.unit === "KG"
                        ? tr("كجم", "kg")
                        : tr("قطعة", "pc")}{" "}
                    × {cash(cents(l.cost))} ={" "}
                    {cash(lineCents(l.cost, l.quantity))}
                    <small className="block">
                      {[l.batch, l.expiry].filter(Boolean).join(" • ")}{" "}
                      {l.remaining != null &&
                        tr(" المتاح من الدفعة ", " Available from batch ") +
                          l.remaining}
                    </small>
                  </p>
                ))}
              </details>
            );
          }}
        </HistoryPages>
      </section>
    </div>
  );
}
