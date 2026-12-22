import { expect, test } from '@playwright/test';

test.describe('public account routes', () => {
  test('home page is available', async ({ page }) => {
    const response = await page.goto('/');
    expect(response?.ok()).toBeTruthy();
    await expect(page).toHaveTitle(/Numaish/);
    await expect(page.getByRole('link', { name: 'For Artists' })).toBeVisible();
  });

  test('registration, login, and recovery pages render', async ({ page }) => {
    await page.goto('/account/register-visitor');
    await expect(page.getByRole('heading', { name: 'Create a Visitor Account' })).toBeVisible();

    await page.goto('/account/register-artist');
    await expect(page.getByRole('heading', { name: 'Register as an Artist' })).toBeVisible();

    await page.goto('/account/login');
    await expect(page.getByRole('heading', { name: 'Sign In' })).toBeVisible();
    await expect(page.getByRole('link', { name: 'Forgot password?' })).toBeVisible();

    await page.goto('/account/resend-confirmation');
    await expect(page.getByRole('heading', { name: 'Send a Fresh Link' })).toBeVisible();

    await page.goto('/account/forgot-password');
    await expect(page.getByRole('heading', { name: 'Forgot Your Password?' })).toBeVisible();
  });

  test('confirmation and reset pages reject a missing token', async ({ page }) => {
    await page.goto('/account/confirm-email');
    await expect(page.getByRole('heading', { name: 'We could not confirm your email' })).toBeVisible();
    await expect(page.getByRole('link', { name: 'Send New Link' })).toHaveAttribute('href', '/account/resend-confirmation');

    await page.goto('/account/reset-password');
    await expect(page.getByRole('heading', { name: 'Choose a New Password' })).toBeVisible();
    await expect(page.getByText('This reset link is incomplete or has expired.')).toBeVisible();
    await expect(page.getByRole('link', { name: 'Request New Link' })).toHaveAttribute('href', '/account/forgot-password');
  });
});
