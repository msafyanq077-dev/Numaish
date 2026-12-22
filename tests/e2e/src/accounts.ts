import { expect, type Page } from '@playwright/test';
import { replacementPassword, testPassword, uniqueEmail } from './config';
import { Mailpit } from './mailpit';

const mailpit = new Mailpit();

export function createTrackedEmail(bucket: string[]): string {
  const email = uniqueEmail();
  bucket.push(email);
  return email;
}

export async function registerVisitor(page: Page, email: string, fullName = 'E2E Visitor'): Promise<void> {
  await page.goto('/account/register-visitor');
  await page.locator('#FullName').fill(fullName);
  await page.locator('#Email').fill(email);
  await page.locator('#Password').fill(testPassword);
  await page.locator('#ConfirmPassword').fill(testPassword);
  await page.getByRole('button', { name: 'Create Account' }).click();
  await expect(page.getByRole('heading', { name: 'Check your inbox' })).toBeVisible();
}

export async function registerArtist(page: Page, email: string): Promise<void> {
  const displayName = `E2E ${email.split('@')[0].replace(/[^a-z0-9]/gi, '').slice(-18)}`;

  await page.goto('/account/register-artist');
  await page.locator('#FullName').fill('E2E Artist');
  await page.locator('#Email').fill(email);
  await page.locator('#Password').fill(testPassword);
  await page.locator('#ConfirmPassword').fill(testPassword);
  await page.locator('#DisplayName').fill(displayName);
  await page.locator('#Bio').fill('Automated exhibition profile used only by the Numaish end-to-end suite.');
  await page.locator('#City').fill('Lahore');
  await page.locator('#PortfolioUrl').fill('https://portfolio.example.local/numaish-e2e');
  await page.getByRole('button', { name: 'Create Artist Account' }).click();
  await expect(page.getByRole('heading', { name: 'Check your inbox' })).toBeVisible();
  await expect(page.getByText('Your artist profile has been created.')).toBeVisible();
}

export async function login(page: Page, email: string, password: string): Promise<void> {
  for (let attempt = 0; attempt < 3; attempt++) {
    await page.goto('/account/login');
    await page.locator('#Email').fill(email);
    await page.locator('#Password').fill(password);

    const responsePromise = page.waitForResponse(
      (response) => response.url().includes('/account/login') && response.request().method() === 'POST',
    );
    await page.getByRole('button', { name: 'Sign In' }).click();
    const response = await responsePromise;

    if (response.status() !== 429) {
      return;
    }

    await page.waitForTimeout(61_000);
  }

  throw new Error('Sign-in remained rate limited after waiting for the login window.');
}

export async function confirmEmail(page: Page, email: string): Promise<void> {
  const link = await mailpit.waitForConfirmationLink(email);
  await page.goto(link);
  await expect(page).toHaveURL(/\/account\/confirm-email/);
  await expect(page.getByRole('heading', { name: 'Your email is confirmed' })).toBeVisible();
}

export async function openPasswordReset(page: Page, email: string): Promise<void> {
  await page.goto('/account/forgot-password');
  await page.locator('#Email').fill(email);
  await page.getByRole('button', { name: 'Send Reset Link' }).click();
  await expect(page.getByRole('heading', { name: 'Check your inbox' })).toBeVisible();
  await expect(page.getByText('password reset link valid for 1 hour')).toBeVisible();

  const link = await mailpit.waitForResetLink(email);
  await page.goto(link);
  await expect(page).toHaveURL(/\/account\/reset-password/);
  await expect(page.getByRole('heading', { name: 'Choose a New Password' })).toBeVisible();
}

export async function chooseNewPassword(page: Page, password = replacementPassword): Promise<void> {
  await page.locator('#Password').fill(password);
  await page.locator('#ConfirmPassword').fill(password);
  await page.getByRole('button', { name: 'Update Password' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await expect(page.getByText('Your password has been updated. Please sign in with your new password.')).toBeVisible();
}

export async function signOut(page: Page): Promise<void> {
  await page.getByRole('button', { name: 'Sign Out' }).click();
  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByRole('link', { name: 'Sign In' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Sign Out' })).toHaveCount(0);
}

export { mailpit, replacementPassword, testPassword };
