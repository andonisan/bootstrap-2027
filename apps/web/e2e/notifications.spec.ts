import { expect, test } from '@playwright/test';
import { addItem, openNewList } from './lists';

// Mailpit's HTTP API, which `scripts/verify.mjs --step e2e` passes in; by hand, the mailpit resource's http URL.
const mailpit = process.env.E2E_MAILPIT_URL;

test('assigning an item mails the assignee through Mailpit', async ({ page, request }) => {
  if (!mailpit) throw new Error('E2E_MAILPIT_URL is not set: pass the http URL of the mailpit resource');
  const assignee = `e2e-${Date.now().toString(36)}${Math.random().toString(36).slice(2, 6)}`;
  await openNewList(page);
  await addItem(page, 'Pack the boxes');

  const field = page.getByLabel('Assignee of Pack the boxes');
  await field.fill(assignee);
  await field.press('Enter');

  const subjects = async () => {
    const query = encodeURIComponent(`to:"${assignee}@bootstrap.test"`);
    const response = await request.get(`${mailpit}/api/v1/search?query=${query}`);
    const body = (await response.json()) as { messages: { Subject: string }[] };
    return body.messages.map((message) => message.Subject);
  };
  await expect.poll(subjects, { timeout: 30_000 }).toEqual(['Assigned to you: Pack the boxes']);
});
