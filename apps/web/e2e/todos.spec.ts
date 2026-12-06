import { expect, test } from '@playwright/test';
import { addItem, createList, listLink, openNewList, unique } from './lists';

test('creates a list, which starts empty', async ({ page }) => {
  const name = unique('Groceries');
  await createList(page, name);

  await expect(listLink(page, name)).toContainText('0 of 0 done');
});

test('adds an item to a list', async ({ page }) => {
  await openNewList(page);

  await addItem(page, 'Buy milk');

  await expect(page.getByText('Nothing to do yet.')).toBeHidden();
});

test('assigns an item and sets its due date', async ({ page }) => {
  await openNewList(page);
  await addItem(page, 'Book the venue');

  const assignee = page.getByLabel('Assignee of Book the venue');
  await assignee.fill('user-1');
  await assignee.press('Enter');
  await page.getByLabel('Due date of Book the venue').fill('2030-01-15');

  await expect(page.getByText('Due Jan 15, 2030')).toBeVisible();
  await page.reload();
  await expect(page.getByLabel('Assignee of Book the venue')).toHaveValue('user-1');
  await expect(page.getByLabel('Due date of Book the venue')).toHaveValue('2030-01-15');
});

test('completes an item and shows it done', async ({ page }) => {
  await openNewList(page);
  await addItem(page, 'Send the invites');

  // The checkbox is controlled by the server's answer, so it changes after the request, not on the click.
  await page.getByRole('checkbox', { name: 'Complete Send the invites' }).click();

  await expect(page.getByRole('checkbox', { name: 'Reopen Send the invites' })).toBeChecked();
  await expect(page.getByText('Send the invites', { exact: true })).toHaveClass(/line-through/);
});

test('refuses an item with an empty title', async ({ page }) => {
  await openNewList(page);

  await page.getByRole('button', { name: 'Add', exact: true }).click();

  await expect(page.getByRole('alert')).toHaveText('The Title field is required.');
  await expect(page.getByText('Nothing to do yet.')).toBeVisible();
});

test('the app runs with the due-dates flag on', async ({ request }) => {
  const features = await request.get('/api/features');

  expect(features.ok()).toBe(true);
  expect(await features.json()).toContain('due-dates');
});

test('hides the due date of an item while the due-dates flag is off', async ({ page }) => {
  await page.route('**/api/features', (route) => route.fulfill({ json: [] }));
  await openNewList(page);
  await addItem(page, 'Pick up the keys');

  await expect(page.getByLabel('Assignee of Pick up the keys')).toBeVisible();
  await expect(page.getByLabel('Due date of Pick up the keys')).toHaveCount(0);
});
