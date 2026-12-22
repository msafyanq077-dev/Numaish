import { expect, test } from '@playwright/test';
import { uniqueEmail } from '../src/config';

test.describe('security headers, cookies, and anonymous access', () => {
  test('responses include the baseline security headers', async ({ request }) => {
    const response = await request.get('/');
    expect(response.ok()).toBeTruthy();

    const headers = response.headers();
    expect(headers['x-content-type-options']).toBe('nosniff');
    expect(headers['x-frame-options']).toBe('DENY');
    expect(headers['referrer-policy']).toBe('strict-origin-when-cross-origin');
    expect(headers['permissions-policy']).toContain('camera=()');
    expect(headers['permissions-policy']).toContain('microphone=()');
    expect(headers['permissions-policy']).toContain('geolocation=()');

    const csp = headers['content-security-policy'] ?? '';
    expect(csp).toContain("default-src 'self'");
    expect(csp).toContain("frame-ancestors 'none'");
    expect(csp).toContain("object-src 'none'");
    expect(csp).toContain("form-action 'self'");
  });

  test('anonymous dashboard visits redirect to login', async ({ page }) => {
    await page.goto('/dashboard');
    await expect(page).toHaveURL(/\/account\/login\?ReturnUrl=%2Fdashboard$/);
    await expect(page.getByRole('heading', { name: 'Sign In' })).toBeVisible();
    await expect(page.locator('input[name="ReturnUrl"]')).toHaveValue('/dashboard');
  });

  test('anonymous logout posts redirect to login and do not sign anyone in', async ({ page }) => {
    const response = await page.request.post('/account/logout', { maxRedirects: 0 });
    expect(response.status()).toBe(302);
    expect(response.headers().location).toContain('/account/login?ReturnUrl=%2Faccount%2Flogout');
  });

  test('the antiforgery cookie is HttpOnly and SameSite=Strict', async ({ page }) => {
    await page.goto('/account/login');
    const cookies = await page.context().cookies();
    const antiforgery = cookies.find((cookie) => cookie.name.startsWith('.AspNetCore.Antiforgery.'));

    expect(antiforgery).toBeDefined();
    expect(antiforgery?.httpOnly).toBe(true);
    expect(antiforgery?.sameSite).toBe('Strict');
    expect(antiforgery?.secure).toBe(false);
  });

  test('login and registration posts without a request token are rejected', async ({ page }) => {
    await page.goto('/account/login');

    const login = await page.request.post('/account/login', {
      form: {
        Email: uniqueEmail(),
        Password: 'NotAReal1',
      },
    });
    expect(login.status()).toBe(400);

    const register = await page.request.post('/account/register-visitor', {
      form: {
        FullName: 'CSRF Probe',
        Email: uniqueEmail(),
        Password: 'NotAReal1',
        ConfirmPassword: 'NotAReal1',
      },
    });
    expect(register.status()).toBe(400);
  });
});
