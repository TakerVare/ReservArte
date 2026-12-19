import { test, expect, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

/**
 * Mis datos (H-71) con la API simulada: carga, edición correcta, error de
 * validación de la API en su campo y accesibilidad. Misma excepción de
 * contraste que login.a11y.spec.ts (RA-869f0v6vm).
 */

const PROFILE = '**/api/v1/account/profile';

const ok = (data: unknown) => ({
  status: 200,
  contentType: 'application/json',
  body: JSON.stringify({ success: true, data, error: null, meta: {} }),
});
const fail = (status: number, code: string, message: string, details: unknown = null) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify({ success: false, data: null, error: { code, message, details }, meta: {} }),
});

const PROFILE_DATA = {
  id: 1,
  email: 'eva@example.com',
  firstName: 'Eva',
  lastName: 'Ruiz',
  phone: '600123456',
  rol: 'Customer',
  twoFactorEnabled: false,
  hasPassword: true,
  hasCustomerProfile: true,
};

async function startSession(page: Page) {
  const puts: unknown[] = [];
  let saved: Record<string, unknown> = { ...PROFILE_DATA };

  await page.route('**/api/v1/**', (route) => route.fulfill(ok({ items: [] })));
  await page.route('**/api/v1/auth/login', (route) =>
    route.fulfill(
      ok({
        accessToken: 'fake',
        refreshToken: 'r',
        mfaRequired: false,
        mfaTicket: null,
        user: {
          id: 1,
          email: 'eva@example.com',
          firstName: 'Eva',
          lastName: 'Ruiz',
          rol: 'Customer',
        },
      })
    )
  );
  await page.route(PROFILE, (route) => {
    const request = route.request();
    if (request.method() === 'PUT') {
      const body = request.postDataJSON();
      puts.push(body);
      saved = { ...saved, ...body };
      return route.fulfill(ok(saved));
    }
    return route.fulfill(ok(saved));
  });

  await page.goto('/login');
  await page.getByLabel('Usuario').fill('eva@example.com');
  await page.getByLabel('Contraseña').fill('Secreta123!');
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL('/mis-citas');
  await page.getByRole('link', { name: 'Mi cuenta' }).click();
  await expect(page).toHaveURL('/cuenta');
  await page.getByRole('link', { name: 'Datos de usuario' }).click();
  await expect(page).toHaveURL('/cuenta/datos');
  return puts;
}

test.describe('Mis datos', () => {
  test('muestra los datos de la cuenta con el email en solo lectura', async ({ page }) => {
    await startSession(page);

    await expect(page.getByLabel('Nombre')).toHaveValue('Eva');
    await expect(page.getByLabel('Apellidos')).toHaveValue('Ruiz');
    await expect(page.getByLabel('Teléfono')).toHaveValue('600123456');
    await expect(page.getByLabel('Email')).toHaveValue('eva@example.com');
    await expect(page.getByLabel('Email')).not.toBeEditable();
    await expect(page.getByText('Para cambiar el email, pídelo en el centro')).toBeVisible();
  });

  test('guarda nombre, apellidos y teléfono', async ({ page }) => {
    const puts = await startSession(page);

    await page.getByLabel('Nombre').fill('Elena');
    await page.getByLabel('Apellidos').fill('Ruiz Pérez');
    await page.getByLabel('Teléfono').fill('+34 611 222 333');
    await page.getByRole('button', { name: 'Guardar', exact: true }).click();

    await expect(page.locator('[data-type="success"]')).toContainText('Datos guardados.');
    expect(puts).toEqual([
      { firstName: 'Elena', lastName: 'Ruiz Pérez', phone: '+34 611 222 333' },
    ]);
  });

  test('el error de validación de la API sale en su campo', async ({ page }) => {
    await startSession(page);
    await page.route(PROFILE, (route) =>
      route.request().method() === 'PUT'
        ? route.fulfill(
            fail(400, 'GEN_VALIDATION_FAILED', 'La petición no supera las validaciones.', [
              { field: 'phone', code: 'InvalidPhone', message: 'El teléfono no es válido.' },
            ])
          )
        : route.fallback()
    );

    await page.getByRole('button', { name: 'Guardar', exact: true }).click();
    await expect(page.getByText('El teléfono no es válido.')).toBeVisible();
  });

  test('si no carga, avisa y deja reintentar', async ({ page }) => {
    await startSession(page);
    await page.route(PROFILE, (route) =>
      route.fulfill(fail(500, 'GEN_INTERNAL_ERROR', 'Error interno.'))
    );
    await page.getByRole('button', { name: 'Volver' }).click();
    await page.getByRole('link', { name: 'Datos de usuario' }).click();

    await expect(page.getByText('No se han podido cargar tus datos.')).toBeVisible();
    await page.unroute(PROFILE);
    await page.route(PROFILE, (route) => route.fulfill(ok(PROFILE_DATA)));
    await page.getByRole('button', { name: 'Reintentar' }).click();
    await expect(page.getByLabel('Nombre')).toHaveValue('Eva');
  });

  test('cumple WCAG 2.1 AA, también con errores', async ({ page }) => {
    await startSession(page);
    const axe = () =>
      new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
        .disableRules(['color-contrast'])
        .analyze();

    await expect(page.getByLabel('Nombre')).toHaveValue('Eva');
    expect((await axe()).violations).toEqual([]);
    await page.getByLabel('Nombre').fill('');
    await page.getByRole('button', { name: 'Guardar', exact: true }).click();
    await expect(page.getByText('El nombre es obligatorio.')).toBeVisible();
    expect((await axe()).violations).toEqual([]);
  });
});
