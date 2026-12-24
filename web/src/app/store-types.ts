import type { Operations } from "./operations";
import type { StaffRole } from "./staff";
import type { Invoice } from "./invoices";
import type { Employee } from "./team";
import type { Account } from "./accounts";
import type { StockExit } from "./stock-exits";
import type { Shift } from "./cash";
import type { StockCount } from "./stock-count";
import type { Purchase } from "./purchases";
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
export type BasketCommand =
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
