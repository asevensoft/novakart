import { expect, test } from "@playwright/test";

test("shows the English catalog when a shopper opens the storefront", async ({
  page,
}) => {
  await page.goto("/", { waitUntil: "domcontentloaded" });

  await expect(page).toHaveURL(/\/en\/?$/);
  await expect(
    page.getByRole("heading", { name: "Today's picks", exact: true }),
  ).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "Amber glass carafe", exact: true }),
  ).toBeVisible();
});
