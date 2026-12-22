import { expect, test } from '../src/fixtures';
import {
  chooseNewPassword,
  confirmEmail,
  createTrackedEmail,
  login,
  openPasswordReset,
  registerVisitor,
  replacementPassword,
  testPassword,
} from '../src/accounts';
import { uniqueEmail } from '../src/config';

test.describe('password reset through Mailpit', () => {
  test('replaces the password and rejects the previous one', async ({ page, trackedEmails }) => {
    const email = createTrackedEmail(trackedEmails);

    await registerVisitor(page, email);
    await confirmEmail(page, email);

    await openPasswordReset(page, email);
    await chooseNewPassword(page);

    await login(page, email, testPassword);
    await expect(page.getByRole('alert')).toContainText('Invalid email or password.');

    await login(page, email, replacementPassword);
    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByRole('button', { name: 'Sign Out' })).toBeVisible();
  });

  test('an unknown address still gets the same reset acknowledgement', async ({ page }) => {
    const email = uniqueEmail();

    await page.goto('/account/forgot-password');
    await page.locator('#Email').fill(email);
    await page.getByRole('button', { name: 'Send Reset Link' }).click();

    await expect(page.getByRole('heading', { name: 'Check your inbox' })).toBeVisible();
    await expect(page.getByText('If an active account matches that email address')).toBeVisible();
  });
});
