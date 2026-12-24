import { test, expect } from "@playwright/test";
test("Dokkanji preferences save only the selected language and can be withdrawn", async ({
  page,
  context,
}) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await page.goto("/");
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await expect(
    page.getByRole("banner").getByAltText("دكّانجي | Dokkanji"),
  ).toBeVisible();
  await button("English").click();
  const language = () =>
    page.evaluate(() => localStorage.getItem("systemstore:language"));
  expect(await language()).toBeNull();
  await button("Remember language").click();
  await expect(page.locator(".privacy-trigger")).toHaveCount(0);
  await expect(page.locator(".privacy-link")).toHaveText("Privacy");
  expect(await language()).toBe("en");
  const second = await context.newPage();
  await second.goto("/");
  await expect(
    second.getByRole("button", { name: "Cookie settings" }),
  ).toBeVisible();
  await button("Cookie settings").click();
  await expect(page.getByRole("dialog")).toContainText("store-demo");
  await page.getByRole("checkbox", { name: /Remember language/ }).uncheck();
  await button("Save choice").click();
  expect(await language()).toBeNull();
  await page.reload();
  await expect(page.locator(".privacy-trigger")).toHaveCount(0);
  await expect(button("Try the demo")).toBeVisible();
  await button("Try the demo").click();
  await expect(button("Cookie settings")).toBeVisible();
  await expect(page.locator(".privacy-trigger")).toHaveCount(0);
  const third = await context.newPage();
  await third.goto("/");
  await expect(third.getByRole("button", { name: "جرّب الديمو" })).toBeVisible();
  await expect(third.getByRole("button", { name: "تذكّر اللغة" })).toHaveCount(
    0,
  );
});

test("dismissing keeps the icon until a choice is saved", async ({ page }) => {
  await page.goto("/");
  await page.getByRole("button", { name: "إخفاء الإشعار" }).click();
  await page.locator(".privacy-trigger").click();
  await page.getByRole("button", { name: "الضروري فقط" }).click();
  await expect(page.locator(".privacy-link")).toHaveText("الخصوصية");
  await page.reload();
  await expect(page.locator(".privacy-link")).toHaveText("الخصوصية");
  await expect(page.locator(".privacy-bar, .privacy-trigger")).toHaveCount(0);
});
