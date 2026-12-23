import type { Page } from "@playwright/test";
export async function chooseFeature(page: Page, title: string) {
  const section = page.locator("#features");
  const menu = section.getByRole("combobox");
  if (await menu.isVisible()) await menu.selectOption({ label: title });
  else await section.getByRole("button", { name: title, exact: true }).click();
}
