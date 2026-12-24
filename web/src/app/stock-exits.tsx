import { lineCents } from "./amounts";
import { useState } from "react";
import { tr } from "./language";
import type { Item } from "./store-types";
import type { Account } from "./accounts";
import type { Purchase } from "./purchases";
import { useConfirmation } from "./confirmation";
import { HistoryPages } from "./history-pages";

export type ExitCommand = {
  sku: string;
  quantity: number;
  exitKind: string;
  purchaseNumber?: number;
  note?: string;
};
export type StockExit = ExitCommand & {
  number: number;
  at: string;
  value: number;
  cash: number;
};
export type ExitProps = {
  exits: StockExit[];
  postExit: (command: ExitCommand, done: () => void) => void;
};
export const cairoDate = (offset = 0) =>
  new Intl.DateTimeFormat("sv-SE", { timeZone: "Africa/Cairo" }).format(
    Date.now() + offset * 86400000,
  );

export function StockExits({
  items,
  purchases,
  suppliers,
  busy,
  exits,
  postExit,
}: ExitProps & {
  items: Item[];
  purchases: Purchase[];
  suppliers: Account[];
  busy: boolean;
}) {
  const [kind, choose] = useState("supplier"),
    [code, select] = useState(""),
    [source, pick] = useState(""),
    [qty, amount] = useState(""),
    [note, write] = useState("");
  const { ask, dialog } = useConfirmation();
  const labels: Record<string, string> = {
    supplier: tr("مرتجع للمورد", "Supplier return"),
    damage: tr("تالف", "Damage"),
    expiry: tr("منتهي الصلاحية", "Expired"),
    loss: tr("فاقد", "Loss"),
  };
  const product = items.find(
    (i) => i.sku === code || i.barcode === code || i.aliases?.includes(code),
  );
  const lots = purchases.flatMap((p, i) =>
    p.lines.map((l) => ({ p, l, id: i + 1 })),
  );
  const today = cairoDate(),
    soon = cairoDate(30);
  const alerts = lots
    .filter(({ l }) => l.expiry && l.expiry <= soon && Number(l.remaining) > 0)
    .sort((a, b) => a.l.expiry!.localeCompare(b.l.expiry!));
  const choices = lots.filter(({ l }) => l.sku === product?.sku);
  const untracked = Math.max(
    0,
    Number(
      (
        (product?.stock ?? 0) -
        choices.reduce((s, x) => s + (x.l.remaining ?? 0), 0)
      ).toFixed(3),
    ),
  );
  const lot = choices.find((x) => x.id === Number(source));
  const supplier = suppliers.find((s) => s.id === lot?.p.supplierId);
  const refund = kind === "supplier",
    pack = refund ? (lot?.l.pack ?? 1) : 1;
  const available =
    lot?.l.remaining ??
    (lot
      ? Math.min(
          untracked,
          lot.l.quantity -
            exits
              .filter(
                (e) => e.purchaseNumber === lot.id && e.sku === product?.sku,
              )
              .reduce((s, e) => s + e.quantity, 0),
        )
      : untracked);
  const cost = lot
    ? lot.l.cost / lot.l.pack
    : (product?.lastCost ?? product?.openingCost);
  const priorQty = exits
    .filter(
      (e) =>
        e.exitKind === "supplier" &&
        e.purchaseNumber === lot?.id &&
        e.sku === product?.sku,
    )
    .reduce((total, e) => total + e.quantity, 0);
  const value =
    refund && lot
      ? (lineCents(lot.l.cost, priorQty / pack + Number(qty)) -
          lineCents(lot.l.cost, priorQty / pack)) /
        100
      : lineCents(cost ?? 0, Number(qty) * pack) / 100;
  const due =
    supplier?.entries
      .filter((e) => e.reference === lot?.p.reference)
      .reduce((s, e) => s + e.amount, 0) ?? 0;
  const money = (v: number) => v.toFixed(2) + tr(" ج.م", " EGP");
  const invalid =
    busy ||
    !product ||
    !source ||
    (!lot && source !== "0") ||
    (refund && !lot) ||
    cost == null ||
    !(Number(qty) > 0) ||
    Number(qty) * pack > available;
  const desc = refund
    ? tr("خصم من المستحق ", "Reduce payable ") +
      money(Math.min(due, value)) +
      tr(" • نقدية مستردة للدرج ", " • Cash received ") +
      money(Math.max(0, value - due))
    : tr("قيمة الهالك ", "Loss ") + money(value);
  return (
    <section className="panel exit-panel">
      {dialog}
      <details>
        <summary>
          {tr("مرتجع المورد والهالك", "Supplier returns and write-offs")} ·{" "}
          {tr("تنبيهات الصلاحية", "Expiry alerts")} ({alerts.length})
        </summary>
        {alerts.map(({ p, l, id }) => (
          <button
            key={id + ":" + l.sku}
            className="purchase-match"
            onClick={() => {
              select(l.sku);
              pick(String(id));
              amount("");
              choose(l.expiry! < today ? "expiry" : "supplier");
            }}
          >
            {l.name} • {p.reference} • {l.batch} • {l.remaining} •{" "}
            {l.expiry! < today
              ? tr("منتهي", "Expired")
              : tr("خلال ٣٠ يوم", "Within 30 days")}{" "}
            {l.expiry}
          </button>
        ))}
        <form
          className="product-fields"
          onSubmit={(e) => {
            e.preventDefault();
            if (invalid || !product) return;
            const command = {
              sku: product.sku,
              exitKind: kind,
              quantity: Number(qty) * pack,
              purchaseNumber: lot?.id,
              note,
            };
            ask({
              kind: "refund",
              title: labels[kind],
              description:
                product.name + " × " + command.quantity + " • " + desc,
              label: tr("تأكيد الخصم", "Confirm removal"),
              accept: () =>
                postExit(command, () => {
                  amount("");
                  write("");
                  pick("");
                }),
            });
          }}
        >
          <label>
            {tr("نوع الحركة", "Movement")}
            <select
              value={kind}
              onChange={(e) => {
                choose(e.target.value);
                pick("");
                amount("");
              }}
            >
              {Object.entries(labels).map(([v, t]) => (
                <option value={v} key={v}>
                  {t}
                </option>
              ))}
            </select>
          </label>
          <label>
            {tr("الصنف المراد خصمه", "Product to remove")}
            <input
              list="exit-items"
              value={code}
              onChange={(e) => {
                select(e.target.value);
                pick("");
                amount("");
              }}
              placeholder={tr("كود أو باركود", "SKU or barcode")}
            />
          </label>
          <datalist id="exit-items">
            {items
              .filter((i) => i.stock > 0)
              .map((i) => (
                <option value={i.sku} key={i.sku}>
                  {i.name}
                </option>
              ))}
          </datalist>
          <label>
            {tr("فاتورة التوريد", "Source receipt")}
            <select
              value={source}
              onChange={(e) => {
                pick(e.target.value);
                amount("");
              }}
            >
              <option value="">{tr("اختار الفاتورة", "Select receipt")}</option>
              {!refund && untracked > 0 && (
                <option value="0">
                  {tr("بدون تشغيلة", "Untracked")} • {untracked}
                </option>
              )}
              {choices.map(({ p, l, id }) => (
                <option key={id} value={id}>
                  {suppliers.find((s) => s.id === p.supplierId)?.name} •{" "}
                  {p.reference} • {l.batch} {l.expiry} • {l.remaining ?? "—"}
                </option>
              ))}
            </select>
          </label>
          <label>
            {pack > 1
              ? tr("كراتين مرتجعة", "Cartons returned")
              : tr("كمية الخصم", "Remove quantity")}
            <input
              type="number"
              required
              min={product?.unit === "KG" ? ".001" : "1"}
              step={product?.unit === "KG" ? ".001" : "1"}
              max={available / pack}
              value={qty}
              onChange={(e) => amount(e.target.value)}
            />
          </label>
          <label>
            {tr("ملاحظة", "Note")}
            <input
              maxLength={120}
              value={note}
              onChange={(e) => write(e.target.value)}
            />
          </label>
          {product && source && (
            <p>
              {product.name} •{" "}
              {tr("المتاح بالوحدة الأساسية ", "Available units ")}
              {available}
              <br />
              {cost == null
                ? tr("حدّد تكلفة الصنف أولاً", "Set product cost first")
                : desc}
            </p>
          )}
          <button className="primary" disabled={invalid}>
            {tr("مراجعة الحركة", "Review movement")}
          </button>
        </form>
        <b>
          {tr("إجمالي الهالك ", "Total write-offs ")}
          {money(
            exits
              .filter((e) => e.exitKind !== "supplier")
              .reduce((s, e) => s + e.value, 0),
          )}
        </b>
        <HistoryPages rows={exits}>
          {(e) => (
            <p key={e.number}>
              #{e.number} • {new Date(e.at).toLocaleDateString()} •{" "}
              {labels[e.exitKind]} •{" "}
              {purchases[(e.purchaseNumber ?? 0) - 1]?.reference} • {e.sku} ×{" "}
              {e.quantity} • {money(e.value)} • {e.note}
            </p>
          )}
        </HistoryPages>
      </details>
    </section>
  );
}
