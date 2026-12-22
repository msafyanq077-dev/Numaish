import { test as base } from '@playwright/test';
import { Mailpit } from './mailpit';

type E2EFixtures = {
  trackedEmails: string[];
};

/**
 * Collects addresses a test created. Mail for those addresses is removed
 * when the test finishes. User rows are removed once, in global teardown,
 * so a serial flow can keep the same account across tests.
 */
export const test = base.extend<E2EFixtures>({
  trackedEmails: async ({}, use) => {
    const emails: string[] = [];
    const mailpit = new Mailpit();

    try {
      await use(emails);
    } finally {
      for (const email of emails) {
        await mailpit.deleteMessagesFor(email);
      }
    }
  },
});

export { expect } from '@playwright/test';
