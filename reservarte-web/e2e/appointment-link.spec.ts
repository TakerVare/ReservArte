// Tests de aceptación escritos por Claude (H-69, `1an3cktfxwq`): el implementador no los modifica.
import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

/**
 * Página pública del enlace del recordatorio (H-54) con la API simulada: abrirla no ejecuta la
 * acción (los antivirus del correo abren los enlaces); solo el botón la ejecuta. Misma excepción
 * de contraste que login.a11y.spec.ts (RA-869f0v6vm).
 */

const link = {
  action: 'cancel',
  appointmentDate: '2031-03-07',
  startTime: '09:05:00',
  serviceName: 'Diseño de cejas',
  employeeName: 'Ana Gil',
  organizationName: 'More Than Brows',
};

const ok = (data: unknown) => ({
  status: 200,
  contentType: 'application/json',
  body: JSON.stringify({ success: true, data, error: null, meta: {} }),
});

test('abrir el enlace no ejecuta la acción; el botón sí', async ({ page }) => {
  const calls: string[] = [];
  await page.route('**/api/v1/appointment-links/**', (route) => {
    calls.push(`${route.request().method()} ${new URL(route.request().url()).pathname}`);
    return route.fulfill(ok(link));
  });

  await page.goto('/cita/enlace?token=tok%2B1');
  await expect(page.getByText('Diseño de cejas')).toBeVisible();
  await page.waitForTimeout(300);

  expect(calls).toEqual(['GET /api/v1/appointment-links/tok%2B1']);

  await page.getByRole('button', { name: 'Cancelar cita' }).click();
  await expect(page.getByRole('button', { name: 'Cancelar cita' })).toHaveCount(0);

  expect(calls).toEqual([
    'GET /api/v1/appointment-links/tok%2B1',
    'POST /api/v1/appointment-links/tok%2B1',
  ]);
});

test('un enlace caducado muestra el aviso sin botones', async ({ page }) => {
  await page.route('**/api/v1/appointment-links/**', (route) =>
    route.fulfill({
      status: 400,
      contentType: 'application/json',
      body: JSON.stringify({
        success: false,
        data: null,
        error: { code: 'APT_LINK_INVALID', message: 'El enlace no es válido o ha caducado.' },
        meta: {},
      }),
    })
  );

  await page.goto('/cita/enlace?token=caducado');

  await expect(page.getByText('Este enlace ya no es válido.')).toBeVisible();
  await expect(page.getByRole('button')).toHaveCount(0);
});

test('la página es accesible', async ({ page }) => {
  await page.route('**/api/v1/appointment-links/**', (route) => route.fulfill(ok(link)));
  await page.goto('/cita/enlace?token=abc');
  await expect(page.getByRole('button', { name: 'Cancelar cita' })).toBeVisible();

  const results = await new AxeBuilder({ page }).disableRules(['color-contrast']).analyze();

  expect(results.violations).toEqual([]);
});
