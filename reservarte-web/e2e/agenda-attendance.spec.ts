// Tests de aceptación escritos por Claude (H-69, `1an3cktfxzk`): el implementador no los modifica.
import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

/**
 * Indicador de asistencia confirmada por la clienta (H-54) en el listado de citas del personal,
 * con la API simulada. Misma excepción de contraste que login.a11y.spec.ts (RA-869f0v6vm).
 */

const ok = (data: unknown) => ({
  status: 200,
  contentType: 'application/json',
  body: JSON.stringify({ success: true, data, error: null, meta: {} }),
});

const pad = (n: number) => String(n).padStart(2, '0');
const today = new Date();
const TODAY = `${today.getFullYear()}-${pad(today.getMonth() + 1)}-${pad(today.getDate())}`;

const base = {
  employeeId: 2,
  employeeName: 'Ana',
  appointmentDate: TODAY,
  status: 'confirmed',
};
const confirmed = {
  ...base,
  id: 1,
  customerId: 41,
  startTime: '09:00:00',
  endTime: '09:40:00',
  customerName: 'Laura Gómez',
  attendanceConfirmedAt: '2031-03-07T08:30:00Z',
};
const unconfirmed = {
  ...base,
  id: 2,
  customerId: 42,
  startTime: '11:00:00',
  endTime: '11:40:00',
  customerName: 'Sofía Ruiz',
  attendanceConfirmedAt: null,
};

test.beforeEach(async ({ page }) => {
  // Lo no simulado responde vacío (RA-869d7fbyt); las rutas de después mandan.
  await page.route('**/api/v1/**', (route) => route.fulfill(ok({ items: [] })));
  await page.route('**/api/v1/auth/login', (route) =>
    route.fulfill(
      ok({
        accessToken: 'fake',
        refreshToken: 'r',
        mfaRequired: false,
        mfaTicket: null,
        user: { id: 2, email: 'x@reservarte.com', firstName: 'X', lastName: 'Y', rol: 'Employee' },
      })
    )
  );
  await page.route('**/api/v1/organization/settings', (route) =>
    route.fulfill(
      ok({ timeZone: 'Europe/Madrid', cancellationHoursThreshold: 24, maxNoShowsBeforeBlock: 3 })
    )
  );
  await page.route(/\/api\/v1\/appointments\/1$/, (route) =>
    route.fulfill(ok({ ...confirmed, totalPrice: 22, notes: null, items: [], warnings: [] }))
  );
  await page.route(/\/api\/v1\/appointments(\?|$)/, (route) =>
    route.fulfill(ok({ items: [confirmed, unconfirmed] }))
  );

  await page.goto('/login');
  await page.getByLabel('Usuario').fill('x@reservarte.com');
  await page.getByLabel('Contraseña').fill('Secreta123!');
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL('/mis-citas');
  await page.getByRole('link', { name: 'Mi cuenta' }).click();
  await page.getByRole('link', { name: 'Citas' }).click();
  await expect(page).toHaveURL('/citas');
});

test('muestra el indicador de asistencia confirmada solo en las citas confirmadas por la clienta', async ({
  page,
}) => {
  const rows = page.locator('main ul button');
  await expect(rows).toHaveCount(2);

  const indicator = (row: number) =>
    rows.nth(row).getByRole('img', { name: 'Asistencia confirmada por la clienta' });
  await expect(indicator(0)).toHaveCount(1);
  await expect(indicator(1)).toHaveCount(0);
  await expect(rows.nth(1)).toContainText('Sofía Ruiz');
});

test('el detalle dice cuándo confirmó la clienta, en hora del centro', async ({ page }) => {
  await page.locator('main ul button').first().click();

  await expect(page.getByRole('dialog')).toContainText(
    'Asistencia confirmada el 07/03/2031 a las 09:30'
  );
});

test('el listado con el indicador es accesible', async ({ page }) => {
  await expect(page.locator('main ul button')).toHaveCount(2);

  const results = await new AxeBuilder({ page }).disableRules(['color-contrast']).analyze();

  expect(results.violations).toEqual([]);
});
