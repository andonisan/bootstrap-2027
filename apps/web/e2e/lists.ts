import { expect, type Page } from '@playwright/test';

export const unique = (name: string) => `${name} ${Date.now().toString(36)}${Math.random().toString(36).slice(2, 6)}`;

// The link's name is the list name followed by its count, and every list name here is unique.
export const listLink = (page: Page, name: string) => page.getByRole('link').filter({ hasText: name });

export async function createList(page: Page, name: string) {
  await page.goto('/');
  await page.getByLabel('New list name').fill(name);
  await page.getByRole('button', { name: 'Create list' }).click();
  await expect(listLink(page, name)).toBeVisible();
}

export async function openNewList(page: Page) {
  const name = unique('E2E list');
  await createList(page, name);
  await listLink(page, name).click();
  await expect(page.getByRole('heading', { name })).toBeVisible();
}

export async function addItem(page: Page, title: string) {
  await page.getByLabel('New item title').fill(title);
  await page.getByRole('button', { name: 'Add', exact: true }).click();
  await expect(page.getByText(title, { exact: true })).toBeVisible();
}
