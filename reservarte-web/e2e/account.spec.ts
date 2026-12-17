import { test, expect, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

// Al aterrizar en Mis citas, la página pide las citas (RA-869faaunu): sin este
// stub la petición iría a la API real con un token falso.
test.beforeEach(async ({ page }) => {
  await page.route(/\/api\/v1\/appointments(\?|$)/, (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: { items: [] }, error: null, meta: null }),
    })
  );
});

/**
 * Pantalla de Usuario y navegación del área privada (RA-869ep9p36): sin
 * Sidebar ni Header; la gestión se abre desde /cuenta, al que se llega por el
 * BottomNav. Misma excepción de contraste que login.a11y.spec.ts (RA-869f0v6vm).
 */

async function startSessionAs(page: Page, role: string) {
  // Sin cookie de sesión (H-64): el refresh del arranque responde 401 y el logout, 200.
  await page.route('**/api/v1/auth/refresh-token', (route) =>
    route.fulfill({
      status: 401,
      contentType: 'application/json',
      body: JSON.stringify({
        success: false,
        data: null,
        error: { code: 'AUTH_REFRESH_INVALID', message: 'stub', details: null },
        meta: null,
      }),
    })
  );
  await page.route('**/api/v1/auth/logout', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: null, error: null, meta: null }),
    })
  );
  await page.route('**/api/v1/account/me', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: { id: '1', email: 'a@b.com', role, organizationId: 'org' },
        error: null,
        meta: null,
      }),
    })
  );
  await page.goto('/auth/callback#access_token=fake-access&refresh_token=fake-refresh');
  await expect(page).toHaveURL('/mis-citas');
  // Navegación SPA (sin recargar): el usuario sigue en el store.
  await page.getByRole('link', { name: 'Mi cuenta' }).click();
  await expect(page).toHaveURL('/cuenta');
}

test.describe('Pantalla de Usuario', () => {
  test('el personal ve las dos áreas y entra a un módulo desde el menú', async ({ page }) => {
    await startSessionAs(page, 'Employee');

    await expect(page.getByRole('heading', { name: 'Área de administración' })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Área de usuario' })).toBeVisible();

    await page.getByRole('link', { name: 'Servicios' }).click();
    await expect(page).toHaveURL('/servicios');
  });

  test('una clienta solo ve el área de usuario', async ({ page }) => {
    await startSessionAs(page, 'Customer');

    await expect(page.getByRole('heading', { name: 'Área de usuario' })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Área de administración' })).toHaveCount(0);
  });

  test('el área privada no tiene Sidebar ni Header: solo el BottomNav', async ({ page }) => {
    await startSessionAs(page, 'Admin');
    // Recarga: la sesión vuelve con la cookie del refresh token (H-64), simulada aquí.
    await page.route('**/api/v1/auth/refresh-token', (route) =>
      route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          success: true,
          data: {
            accessToken: 'fake-access',
            refreshToken: 'fake-refresh',
            user: { id: 1, email: 'a@b.com', firstName: 'Ana', lastName: 'López', rol: 'Admin' },
            mfaRequired: false,
            mfaTicket: null,
          },
          error: null,
          meta: null,
        }),
      })
    );
    await page.goto('/servicios');
    await expect(page).toHaveURL('/servicios');

    await expect(page.getByRole('button', { name: 'Abrir menú' })).toHaveCount(0);
    await expect(page.locator('aside')).toHaveCount(0);
    await expect(page.getByRole('link', { name: 'Mi cuenta' })).toBeVisible();
  });

  test('«Cerrar sesión» cierra la sesión en la API y vuelve a login', async ({ page }) => {
    await startSessionAs(page, 'Employee');
    const logout = page.waitForRequest('**/api/v1/auth/logout');

    await page.getByRole('button', { name: 'Cerrar sesión' }).click();

    await expect(page).toHaveURL(/\/login/);
    const request = await logout;
    expect(request.method()).toBe('POST');
    expect(request.headers()['x-requested-with']).toBe('ReservArte');
    expect(await page.evaluate(() => localStorage.getItem('authToken'))).toBeNull();

    // Sin cookie (el refresh da 401), recargar un área privada lleva a login.
    await page.goto('/cuenta');
    await expect(page).toHaveURL(/\/login\?redirect=/);
  });

  test('sin violaciones WCAG 2.1 AA (salvo el contraste de marca)', async ({ page }) => {
    await startSessionAs(page, 'Admin');

    const results = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
      .disableRules(['color-contrast'])
      .analyze();

    expect(results.violations).toEqual([]);
  });
});
