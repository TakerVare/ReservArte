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
 * E2E de la pantalla de retorno OAuth (RA-869d7f7r1).
 *
 * El backend redirige a /auth/callback con los tokens en el FRAGMENTO de la
 * URL (vol. 1 §4.4), o con #error=<código> si el proveedor falló. Estos tests
 * cubren los dos caminos sin necesitar la API real: el fragmento lo escribe
 * el propio navegador y la única llamada de red (/account/me) se intercepta.
 */

const OAUTH_ERROR_TEXT =
  'No se pudo completar el inicio de sesión con el proveedor externo. Inténtalo de nuevo.';

test.describe('OAuthCallbackPage', () => {
  test('con tokens en el fragmento inicia sesión y entra en la app', async ({ page }) => {
    await page.route('**/api/v1/account/me', async (route) => {
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          success: true,
          data: {
            id: '42',
            email: 'oauth@reservarte.com',
            role: 'Admin',
            organizationId: 'AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE',
          },
          error: null,
          meta: null,
        }),
      });
    });

    const appointments = page.waitForRequest(/\/api\/v1\/appointments(\?|$)/);
    await page.goto('/auth/callback#access_token=fake-access&refresh_token=fake-refresh');

    // Sesión iniciada: aterriza en el área privada (el guard requiresAuth
    // la habría devuelto a /login si el store no tuviera sesión).
    await expect(page).toHaveURL('/mis-citas');

    // El token queda en memoria para el interceptor Bearer de client.ts, nunca en localStorage.
    expect((await appointments).headers().authorization).toBe('Bearer fake-access');
    expect(await page.evaluate(() => localStorage.getItem('authToken'))).toBeNull();

    // Los tokens no sobreviven en la barra de direcciones ni en el historial.
    const hash = await page.evaluate(() => window.location.hash);
    expect(hash).toBe('');
  });

  test('con error del proveedor vuelve a login con el aviso', async ({ page }) => {
    await page.goto('/auth/callback#error=external_auth_failed');

    await expect(page).toHaveURL('/login?error=oauth_failed');
    await expect(page.getByRole('alert')).toHaveText(OAUTH_ERROR_TEXT);
  });

  test('sin fragmento vuelve a login con el aviso', async ({ page }) => {
    await page.goto('/auth/callback');

    await expect(page).toHaveURL('/login?error=oauth_failed');
    await expect(page.getByRole('alert')).toHaveText(OAUTH_ERROR_TEXT);
  });

  test('el retorno fallido no deja sesión iniciada', async ({ page }) => {
    await page.goto('/auth/callback#error=external_auth_failed');
    await expect(page).toHaveURL('/login?error=oauth_failed');

    const storedToken = await page.evaluate(() => localStorage.getItem('authToken'));
    expect(storedToken).toBeNull();
  });
});
