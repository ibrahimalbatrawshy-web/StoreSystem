// Prices are stored in cents and quantities in thousandths. Match .NET decimal midpoint-to-even.
export function lineCents(price: number, qty: number) {
  if (!Number.isFinite(price) || !Number.isFinite(qty)) return 0;
  const scaled =
    BigInt(Math.round(price * 100)) * BigInt(Math.round(qty * 1000));
  const whole = scaled / BigInt(1000),
    tail = Number(scaled % BigInt(1000));
  return (
    Number(whole) +
    (tail > 500 || (tail === 500 && Number(whole) % 2 === 1) ? 1 : 0)
  );
}
export const normalQty = (n: number) => Math.round(n * 1000) / 1000;
