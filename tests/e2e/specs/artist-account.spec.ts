import { expect, test } from '../src/fixtures';
import { confirmEmail, createTrackedEmail, login, registerArtist, signOut, testPassword } from '../src/accounts';

test.describe('artist registration and studio access', () => {
  test('confirms the artist account and opens the dashboard', async ({ page, trackedEmails }) => {
    const email = createTrackedEmail(trackedEmails);

    await registerArtist(page, email);

    await login(page, email, testPassword);
    await expect(page.getByRole('alert')).toContainText('Please confirm your email address before signing in.');

    await confirmEmail(page, email);
    await login(page, email, testPassword);
    await expect(page.getByRole('button', { name: 'Sign Out' })).toBeVisible();

    await page.goto('/dashboard');
    await expect(page).toHaveURL(/\/dashboard$/);
    await expect(page.getByRole('heading', { name: 'Manage Your Exhibition' })).toBeVisible();

    await signOut(page);
    await page.goto('/dashboard');
    await expect(page).toHaveURL(/\/account\/login\?ReturnUrl=%2Fdashboard$/);
  });

  test('duplicate artist email does not reveal that the account exists', async ({ page, trackedEmails }) => {
    const email = createTrackedEmail(trackedEmails);
    await registerArtist(page, email);

    await page.goto('/account/register-artist');
    await page.locator('#FullName').fill('E2E Artist Duplicate');
    await page.locator('#Email').fill(email);
    await page.locator('#Password').fill(testPassword);
    await page.locator('#ConfirmPassword').fill(testPassword);
    await page.locator('#DisplayName').fill(`E2E Dup ${Date.now().toString(36)}`);
    await page.locator('#Bio').fill('A second artist submission that should not disclose the existing account.');
    await page.locator('#City').fill('Karachi');
    await page.locator('#PortfolioUrl').fill('https://portfolio.example.local/numaish-e2e-duplicate');
    await page.getByRole('button', { name: 'Create Artist Account' }).click();

    await expect(page.getByRole('heading', { name: 'Check your inbox' })).toBeVisible();
    await expect(page.getByText('If this email is available, we have sent a confirmation link')).toBeVisible();
    await expect(page.getByText(/already (taken|registered|exists)/i)).toHaveCount(0);
  });
});
