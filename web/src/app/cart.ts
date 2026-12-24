import { create } from "zustand";
import type { Item } from "./store-types";
type Cart = {
  quantities: Record<string, number>;
  change: (sku: string, qty: number) => void;
  clear: () => void;
};
export const useCart = create<Cart>((set) => ({
  quantities: {},
  change: (sku, qty) =>
    set((s) => ({ quantities: { ...s.quantities, [sku]: qty } })),
  clear: () => set({ quantities: {} }),
}));

export function currentPrice() {
  const today = new Intl.DateTimeFormat("sv-SE", {
    timeZone: "Africa/Cairo",
  }).format(new Date());
  function priceFor(i: Item, n: number) {
    const p = i.plan;
    if (!p) return i.price;
    const retail = Math.round(i.price * 100);
    return (
      Math.min(
        retail,
        p.wholesale && n >= p.minimum ? Math.round(p.wholesale * 100) : retail,
        !p.until || p.until >= today
          ? Math.round((retail * (100 - p.discount)) / 100)
          : retail,
      ) / 100
    );
  }
  return priceFor;
}
