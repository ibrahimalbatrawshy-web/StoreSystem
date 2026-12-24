import "@fontsource-variable/cairo";
import "./globals.css";
import "./store.css";
import "./landing.css";
import "./accounts.css";
import "./brand.css";
export const metadata = {
  title: "دكّانجي | Dokkanji",
  description:
    "جرّب البيع والمرتجعات ومتابعة المخزون وتحليل المبيعات في ديمو دكّانجي من تطوير Ibrahim Al-Batrawshy.",
};
export default function Layout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="ar" dir="rtl">
      <body>{children}</body>
    </html>
  );
}
