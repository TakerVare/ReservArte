import { test, expect, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

/**
 * Configuración de la cuenta, sección Contraseña (1an3ckthc99), con la API
 * simulada. Misma excepción de contraste que login.a11y.spec.ts (RA-869f0v6vm).
 */

const PROFILE = '**/api/v1/account/profile';
const CHANGE = '**/api/v1/account/change-password';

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
  phone: null,
  rol: 'Customer',
  twoFactorEnabled: false,
  hasPassword: true,
  hasCustomerProfile: true,
};

async function startSession(page: Page, hasPassword = true) {
  const posts: unknown[] = [];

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
  await page.route(PROFILE, (route) => route.fulfill(ok({ ...PROFILE_DATA, hasPassword })));
  await page.route(CHANGE, (route) => {
    posts.push(route.request().postDataJSON());
    return route.fulfill(ok({ changed: true }));
  });

  await page.goto('/login');
  await page.getByLabel('Usuario').fill('eva@example.com');
  await page.getByLabel('Contraseña').fill('Secreta123!');
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL('/mis-citas');
  await page.getByRole('link', { name: 'Mi cuenta' }).click();
  await expect(page).toHaveURL('/cuenta');
  await page.getByRole('link', { name: 'Configuración' }).click();
  await expect(page).toHaveURL('/cuenta/configuracion');
  return posts;
}

test.describe('Configuración de la cuenta: contraseña', () => {
  test('cambia la contraseña, avisa y vacía el formulario', async ({ page }) => {
    const posts = await startSession(page);

    await page.getByLabel('Contraseña actual', { exact: true }).fill('Secreta123!');
    await page.getByLabel('Nueva contraseña', { exact: true }).fill('Nueva456$');
    await page.getByLabel('Repite la nueva contraseña').fill('Nueva456$');
    await page.getByRole('button', { name: 'Cambiar contraseña' }).click();

    await expect(page.locator('[data-type="success"]')).toContainText(
      'Contraseña cambiada. Se ha cerrado la sesión en tus otros dispositivos.'
    );
    expect(posts).toEqual([{ currentPassword: 'Secreta123!', newPassword: 'Nueva456$' }]);
    await expect(page.getByLabel('Contraseña actual', { exact: true })).toHaveValue('');
    await expect(page.getByLabel('Nueva contraseña', { exact: true })).toHaveValue('');
    await expect(page).toHaveURL('/cuenta/configuracion');
  });

  test('la contraseña actual incorrecta sale en su campo sin salir a /login', async ({ page }) => {
    await startSession(page);
    await page.route(CHANGE, (route) =>
      route.fulfill(
        fail(400, 'GEN_VALIDATION_FAILED', 'La petición no supera las validaciones.', [
          {
            field: 'currentPassword',
            code: 'InvalidCurrentPassword',
            message: 'La contraseña actual no es correcta.',
          },
        ])
      )
    );

    await page.getByLabel('Contraseña actual', { exact: true }).fill('Mala123!');
    await page.getByLabel('Nueva contraseña', { exact: true }).fill('Nueva456$');
    await page.getByLabel('Repite la nueva contraseña').fill('Nueva456$');
    await page.getByRole('button', { name: 'Cambiar contraseña' }).click();

    await expect(page.getByText('La contraseña actual no es correcta.')).toBeVisible();
    await expect(page).toHaveURL('/cuenta/configuracion');
  });

  test('una cuenta solo social no tiene formulario', async ({ page }) => {
    await startSession(page, false);

    await expect(
      page.getByText('Tu cuenta entra con Google, Apple o Instagram y no tiene contraseña.')
    ).toBeVisible();
    await expect(page.getByRole('button', { name: 'Cambiar contraseña' })).toHaveCount(0);
  });

  test('cumple WCAG 2.1 AA, también con errores', async ({ page }) => {
    await startSession(page);
    const axe = () =>
      new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
        .disableRules(['color-contrast'])
        .analyze();

    await expect(page.getByLabel('Contraseña actual', { exact: true })).toBeVisible();
    expect((await axe()).violations).toEqual([]);
    await page.getByRole('button', { name: 'Cambiar contraseña' }).click();
    await expect(page.getByText('La contraseña actual es obligatoria.')).toBeVisible();
    expect((await axe()).violations).toEqual([]);
  });
});
