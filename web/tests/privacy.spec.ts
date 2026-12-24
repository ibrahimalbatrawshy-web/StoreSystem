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
  await expect(button("Try the demo")).toBeVisible();
  await button("Try the demo").click();
  await expect(button("Cookie settings")).toBeVisible();
  const third = await context.newPage();
  await third.goto("/");
  await expect(third.getByRole("button", { name: "جرّب الديمو" })).toBeVisible();
  await expect(third.getByRole("button", { name: "تذكّر اللغة" })).toHaveCount(
    0,
  );
});
