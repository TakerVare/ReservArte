import { test, expect } from '@playwright/test';

// Al aterrizar en Mis citas, la página pide las citas (RA-869faaunu): sin este
// stub la petición iría a la API real con un token falso.
test.beforeEach(async ({ page }) => {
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
  await page.route(/\/api\/v1\/appointments(\?|$)/, (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: { items: [] }, error: null, meta: null }),
    })
  );
});

/**
 * E2E de la pantalla de retorno OAuth (RA-869d7f7r1; sin tokens en la URL desde `1an3cktg5zk`).
 *
 * Con éxito, el callback de la API fija la cookie httpOnly del refresh token y redirige a
 * /auth/callback SIN fragmento; la SPA recupera la sesión con POST refresh-token. Con fallo,
 * redirige con #error=<código>. La cookie no se puede simular desde aquí: se simula la respuesta
 * del refresh-token, que es lo que la SPA ve.
 */

const OAUTH_ERROR_TEXT =
  'No se pudo completar el inicio de sesión con el proveedor externo. Inténtalo de nuevo.';

/** Respuesta del refresh-token con la cookie válida: access token y usuario, sin refresh token. */
function sessionFromCookie(accessToken: string) {
  return {
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({
      success: true,
      data: {
        accessToken,
        user: {
          id: 42,
          email: 'oauth@reservarte.com',
          firstName: 'Ana',
          lastName: 'López',
          rol: 'Admin',
        },
        mfaRequired: false,
        mfaTicket: null,
      },
      error: null,
      meta: null,
    }),
  };
}

test.describe('OAuthCallbackPage', () => {
  test('con la cookie del callback recupera la sesión y entra en la app', async ({ page }) => {
    const refreshes: (string | undefined)[] = [];
    await page.route('**/api/v1/auth/refresh-token', (route) => {
      refreshes.push(route.request().headers()['x-requested-with']);
      return route.fulfill(sessionFromCookie('fake-access'));
    });

    const appointments = page.waitForRequest(/\/api\/v1\/appointments(\?|$)/);
    await page.goto('/auth/callback');

    // Sesión iniciada: aterriza en el área privada (el guard requiresAuth
    // la habría devuelto a /login si el store no tuviera sesión). El admin
    // aterriza en Citas, el inicio del personal (1an3cktg5zm).
    await expect(page).toHaveURL('/citas');

    // El access token llega por el refresh (con la cabecera anti-CSRF) y queda en memoria.
    expect(refreshes.length).toBeGreaterThan(0);
    expect(refreshes.every((h) => h === 'ReservArte')).toBe(true);
    expect((await appointments).headers().authorization).toBe('Bearer fake-access');
    expect(await page.evaluate(() => localStorage.getItem('authToken'))).toBeNull();
    expect(await page.evaluate(() => window.location.hash)).toBe('');
  });

  test('tokens en el fragmento (el contrato anterior) ya no abren sesión y se borran', async ({
    page,
  }) => {
    await page.goto('/auth/callback#access_token=fake-access&refresh_token=fake-refresh');

    await expect(page).toHaveURL('/login?error=oauth_failed');
    await expect(page.getByRole('alert')).toHaveText(OAUTH_ERROR_TEXT);
    expect(await page.evaluate(() => window.location.href)).not.toContain('fake-access');
  });

  test('con error del proveedor vuelve a login con el aviso', async ({ page }) => {
    await page.goto('/auth/callback#error=external_auth_failed');

    await expect(page).toHaveURL('/login?error=oauth_failed');
    await expect(page.getByRole('alert')).toHaveText(OAUTH_ERROR_TEXT);
  });

  test('sin cookie (el refresh da 401) vuelve a login con el aviso', async ({ page }) => {
    await page.goto('/auth/callback');

    await expect(page).toHaveURL('/login?error=oauth_failed');
    await expect(page.getByRole('alert')).toHaveText(OAUTH_ERROR_TEXT);
  });

  test('el retorno fallido no deja sesión iniciada', async ({ page }) => {
    await page.goto('/auth/callback#error=external_auth_failed');
    await expect(page).toHaveURL('/login?error=oauth_failed');

    const storedToken = await page.evaluate(() => localStorage.getItem('authToken'));
    expect(storedToken).toBeNull();

    // Sin sesión, un área privada lleva a login.
    await page.goto('/cuenta');
    await expect(page).toHaveURL(/\/login\?redirect=/);
  });
});
