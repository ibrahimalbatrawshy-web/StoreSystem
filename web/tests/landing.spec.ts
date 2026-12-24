import { chooseFeature } from "./feature-picker";
import { test, expect } from "@playwright/test";

for (const width of [375, 1360]) {
  test(
    "Explore landing sections and try the example at " + width,
    async ({ page }) => {
      await page.setViewportSize({ width, height: 830 });
      await page.goto("/");
      await expect(page.locator("header .logo")).toHaveCount(0);
      await expect(page.locator("#developer b")).toHaveText(
        "Software Engineer",
      );
      await page.getByRole("link", { name: "المطوّر" }).click();
      const contacts = page.locator("#developer .socials");
      await expect(contacts.locator('a[href*="github.com"]')).toHaveCount(0);
      await expect(
        contacts.getByRole("link", { name: "البورتفوليو" }),
      ).toHaveAttribute(
        "href",
        "https://ibrahim-albatrawshy-sigma-one.vercel.app/",
      );
      await expect(
        contacts.getByRole("link", { name: "واتساب" }),
      ).toHaveAttribute("href", "https://wa.me/201113669782");
      await expect(
        contacts.getByRole("link", { name: "الإيميل" }),
      ).toHaveAttribute("href", "mailto:ibrahimalbatrawshy@gmail.com");
      await expect(page.locator("#developer h2")).toHaveText(
        "Ibrahim Al-Batrawshy",
      );
      await expect
        .poll(() =>
          page
            .locator("#developer img")
            .evaluate((i: HTMLImageElement) => i.naturalWidth),
        )
        .toBeGreaterThan(0);
      await expect(
        page.getByRole("link", { name: "LinkedIn" }),
      ).toHaveAttribute(
        "href",
        "https://www.linkedin.com/in/ibrahimal-batrawshy/",
      );
      const faq = page.locator(".landing details").first();
      await faq.locator("summary").click();
      await expect(faq.locator("p")).toBeVisible();
      await page.getByRole("link", { name: "طريقة الاستخدام" }).click();
      await page.getByRole("button", { name: /سجّل البيع/ }).click();
      await expect(page.locator(".balance")).toContainText("156");
      await page.getByRole("button", { name: /رجّع عبوة/ }).click();
      await expect(page.locator(".balance")).toContainText("157");
      await expect(page.locator(".net")).toContainText("11.11");
      expect(
        await page.evaluate(() => document.documentElement.scrollWidth),
      ).toBeLessThanOrEqual(width);
      await page.getByRole("button", { name: "جرّب بنفسك" }).click();
      await expect(page.getByRole("textbox")).toHaveValue("QA-0001");
      await expect(page.getByText("متاح 158 قطعة")).toBeVisible();
      await page.getByText("الرئيسية").click();
      await chooseFeature(page, "متابعة المخزون");
      await page.getByRole("button", { name: "راجع المخزون" }).click();
      await expect(
        page.getByRole("heading", { name: "المخزون", exact: true }),
      ).toBeVisible();
    },
  );
}
