import { test, expect, type Page } from '@playwright/test';

/**
 * Guard por rol y destino tras iniciar sesión (`1an3cktg5zm`). La API está simulada: lo no
 * simulado responde vacío; el login devuelve el rol pedido. Es UX: la seguridad está en los
 * `[Authorize(Roles = …)]` de la API. Tests de aceptación escritos por Claude (H-69): no se
 * modifican.
 */

const ok = (data: unknown) => ({
  status: 200,
  contentType: 'application/json',
  body: JSON.stringify({ success: true, data, error: null, meta: {} }),
});

const FORBIDDEN_TEXT = 'No tienes acceso a esa pantalla.';

/** Inicia sesión por la pantalla de login con el rol dado; no espera ningún destino. */
async function logIn(page: Page, rol: string, path = '/login') {
  await page.route('**/api/v1/**', (route) => route.fulfill(ok({ items: [], totalCount: 0 })));
  await page.route('**/api/v1/auth/refresh-token', (route) =>
    route.fulfill({
      status: 401,
      contentType: 'application/json',
      body: JSON.stringify({
        success: false,
        data: null,
        error: { code: 'AUTH_REFRESH_INVALID', message: 'stub', details: null },
        meta: {},
      }),
    })
  );
  await page.route('**/api/v1/auth/login', (route) =>
    route.fulfill(
      ok({
        accessToken: 'fake',
        mfaRequired: false,
        mfaTicket: null,
        user: { id: 1, email: 'x@reservarte.com', firstName: 'A', lastName: 'B', rol },
      })
    )
  );
  await page.goto(path);
  await page.getByLabel('Usuario').fill('x@reservarte.com');
  await page.getByLabel('Contraseña').fill('Secreta123!');
  await page.getByRole('button', { name: 'Entrar' }).click();
}

/** Navegación dentro de la SPA (sin recargar): la sesión sigue en memoria. */
async function spaNavigate(page: Page, path: string) {
  await page.evaluate((to) => {
    window.history.pushState({}, '', to);
    window.dispatchEvent(new PopStateEvent('popstate'));
  }, path);
}

test.describe('Destino tras iniciar sesión', () => {
  test('una clienta va a Mis citas', async ({ page }) => {
    await logIn(page, 'Customer');
    await expect(page).toHaveURL('/mis-citas');
  });

  for (const rol of ['Admin', 'Manager', 'Employee']) {
    test(`el personal (${rol}) va al listado de citas`, async ({ page }) => {
      await logIn(page, rol);
      await expect(page).toHaveURL('/citas');
    });
  }

  test('con redirect, manda el destino pedido', async ({ page }) => {
    await logIn(page, 'Admin', '/login?redirect=/cuenta');
    await expect(page).toHaveURL('/cuenta');
  });
});

test.describe('Guard por rol', () => {
  test('una clienta en /empleados acaba en Mis citas con el aviso', async ({ page }) => {
    await logIn(page, 'Customer');
    await expect(page).toHaveURL('/mis-citas');

    await spaNavigate(page, '/empleados');

    await expect(page).toHaveURL('/mis-citas');
    await expect(page.getByText(FORBIDDEN_TEXT, { exact: true })).toBeVisible();
  });

  test('una clienta tampoco entra en el listado de citas del personal', async ({ page }) => {
    await logIn(page, 'Customer');
    await expect(page).toHaveURL('/mis-citas');

    await spaNavigate(page, '/citas');

    await expect(page).toHaveURL('/mis-citas');
    await expect(page.getByText(FORBIDDEN_TEXT, { exact: true })).toBeVisible();
  });

  test('un Admin entra en /empleados', async ({ page }) => {
    await logIn(page, 'Admin');
    await expect(page).toHaveURL('/citas');

    await spaNavigate(page, '/empleados');

    await expect(page).toHaveURL('/empleados');
    await expect(page.getByText(FORBIDDEN_TEXT, { exact: true })).toHaveCount(0);
  });

  test('un Employee entra en /citas y no en /configuracion', async ({ page }) => {
    await logIn(page, 'Employee');
    await expect(page).toHaveURL('/citas');

    await spaNavigate(page, '/configuracion');

    await expect(page).toHaveURL('/mis-citas');
    await expect(page.getByText(FORBIDDEN_TEXT, { exact: true })).toBeVisible();
  });
});
