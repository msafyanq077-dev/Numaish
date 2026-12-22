import { expect, test } from '../src/fixtures';
import {
  confirmEmail,
  createTrackedEmail,
  login,
  registerVisitor,
  signOut,
  testPassword,
} from '../src/accounts';

test.describe.configure({ mode: 'serial' });

test.describe('visitor registration, confirmation, and sign-in', () => {
  const emails: string[] = [];
  let email = '';

  test.beforeAll(() => {
    email = createTrackedEmail(emails);
  });

  test('rejects sign-in until the Mailpit confirmation link is used', async ({ page, trackedEmails }) => {
    trackedEmails.push(...emails);

    await registerVisitor(page, email);
    await expect(page.getByText('confirmation link to your email address')).toBeVisible();

    await login(page, email, testPassword);
    await expect(page.getByRole('alert')).toContainText('Please confirm your email address before signing in.');
    await expect(page.getByRole('link', { name: 'Send it again' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Sign Out' })).toHaveCount(0);

    await page.getByRole('link', { name: 'Send it again' }).click();
    await expect(page).toHaveURL(/\/account\/resend-confirmation/);
    await page.locator('#Email').fill(email);
    await page.getByRole('button', { name: 'Send Confirmation Link' }).click();
    await expect(page.getByRole('heading', { name: 'Check your inbox' })).toBeVisible();
    await expect(page.getByText('fresh confirmation link valid for 24 hours')).toBeVisible();

    await confirmEmail(page, email);
  });

  test('signs in, sets a protected auth cookie, and signs out', async ({ page, trackedEmails }) => {
    trackedEmails.push(email);

    await login(page, email, testPassword);
    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByRole('button', { name: 'Sign Out' })).toBeVisible();

    const cookies = await page.context().cookies();
    const authCookie = cookies.find((cookie) => cookie.name === '.AspNetCore.Identity.Application');
    expect(authCookie).toBeDefined();
    expect(authCookie?.httpOnly).toBe(true);
    expect(authCookie?.sameSite).toBe('Lax');
    expect(authCookie?.secure).toBe(false);

    await signOut(page);
    const afterLogout = await page.context().cookies();
    expect(afterLogout.some((cookie) => cookie.name === '.AspNetCore.Identity.Application')).toBe(false);
  });

  test('duplicate visitor registration stays neutral and the original password still works', async ({ page, trackedEmails }) => {
    trackedEmails.push(email);

    await page.goto('/account/register-visitor');
    await page.locator('#FullName').fill('E2E Visitor Duplicate');
    await page.locator('#Email').fill(email);
    await page.locator('#Password').fill('DifferentPass1');
    await page.locator('#ConfirmPassword').fill('DifferentPass1');
    await page.getByRole('button', { name: 'Create Account' }).click();

    await expect(page.getByRole('heading', { name: 'Check your inbox' })).toBeVisible();
    await expect(page.getByText('If this email is available, we have sent a confirmation link')).toBeVisible();
    await expect(page.getByText(/already (taken|registered|exists)/i)).toHaveCount(0);

    await login(page, email, 'DifferentPass1');
    await expect(page.getByRole('alert')).toContainText('Invalid email or password.');

    await login(page, email, testPassword);
    await expect(page.getByRole('button', { name: 'Sign Out' })).toBeVisible();
  });
});
