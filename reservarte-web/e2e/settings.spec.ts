import { test, expect, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

/**
 * Configuración del centro (RA-869f6r71x) con la API simulada: carga, edición,
 * errores del formulario y de la API, y quién ve la entrada en el menú. Misma
 * excepción de contraste que login.a11y.spec.ts (RA-869f0v6vm).
 */

const SETTINGS = '**/api/v1/organization/settings';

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

const DEFAULTS = {
  timeZone: 'Europe/Madrid',
  cancellationHoursThreshold: 24,
  maxNoShowsBeforeBlock: 3,
  updatedAt: null,
};

const REMINDERS = '**/api/v1/reminders/configuration**';
const EMAIL_REMINDER = {
  id: 7,
  reminderOrder: 1,
  hoursBeforeAppointment: 24,
  channel: 'email',
  isActive: true,
  allowedSendStartTime: '09:00:00',
  allowedSendEndTime: '20:00:00',
  messageTemplateId: 3,
  messageTemplateName: 'Recordatorio',
};

const WHATSAPP = '**/api/v1/organization/whatsapp';
const WHATSAPP_DEFAULTS = {
  provider: 'none',
  wahaServerAssigned: true,
  metaPhoneNumberId: null,
  metaTokenConfigured: false,
  wahaRiskAcceptedAt: null,
};

interface Calls {
  gets: number;
  puts: unknown[];
  reminderPuts: unknown[];
  whatsappPuts: unknown[];
}

/** Sesión del rol indicado, en la pantalla de Usuario. La configuración responde lo guardado. */
async function startSessionAs(
  page: Page,
  rol: string,
  whatsapp: Record<string, unknown> = WHATSAPP_DEFAULTS
) {
  const calls: Calls = { gets: 0, puts: [], reminderPuts: [], whatsappPuts: [] };
  let savedWhatsapp = { ...whatsapp };
  let saved: Record<string, unknown> = { ...DEFAULTS };

  // Lo no simulado responde vacío (regla de frontend).
  await page.route('**/api/v1/**', (route) => route.fulfill(ok({ items: [] })));
  await page.route('**/api/v1/auth/login', (route) =>
    route.fulfill(
      ok({
        accessToken: 'fake',
        refreshToken: 'r',
        mfaRequired: false,
        mfaTicket: null,
        user: { id: 1, email: 'admin@reservarte.com', firstName: 'A', lastName: 'B', rol },
      })
    )
  );
  await page.route(REMINDERS, (route) => {
    const request = route.request();
    if (request.method() === 'PUT') {
      calls.reminderPuts.push(request.postDataJSON());
      return route.fulfill(ok({ ...EMAIL_REMINDER, ...request.postDataJSON() }));
    }
    return route.fulfill(ok({ items: [EMAIL_REMINDER] }));
  });
  await page.route(WHATSAPP, (route) => {
    const request = route.request();
    if (request.method() === 'PUT') {
      const body = request.postDataJSON();
      calls.whatsappPuts.push(body);
      // Como la API real: con Meta exige identificador, y token si no hay uno guardado.
      if (body.provider === 'meta' && !body.metaPhoneNumberId) {
        return route.fulfill(
          fail(400, 'GEN_VALIDATION_FAILED', 'Datos no válidos.', [
            {
              field: 'metaPhoneNumberId',
              code: 'MetaPhoneNumberIdRequired',
              message: 'El identificador es obligatorio.',
            },
          ])
        );
      }
      if (body.provider === 'meta' && !body.metaAccessToken && !savedWhatsapp.metaTokenConfigured) {
        return route.fulfill(
          fail(400, 'GEN_VALIDATION_FAILED', 'Datos no válidos.', [
            {
              field: 'metaAccessToken',
              code: 'MetaAccessTokenRequired',
              message: 'Falta el token.',
            },
          ])
        );
      }
      savedWhatsapp = {
        ...savedWhatsapp,
        provider: body.provider,
        metaPhoneNumberId: body.metaPhoneNumberId ?? savedWhatsapp.metaPhoneNumberId,
        metaTokenConfigured: savedWhatsapp.metaTokenConfigured || !!body.metaAccessToken,
        wahaRiskAcceptedAt: body.acceptWahaRisk
          ? '2026-12-16T10:00:00Z'
          : savedWhatsapp.wahaRiskAcceptedAt,
      };
      return route.fulfill(ok(savedWhatsapp));
    }
    return route.fulfill(ok(savedWhatsapp));
  });
  await page.route(SETTINGS, (route) => {
    const request = route.request();
    if (request.method() === 'PUT') {
      calls.puts.push(request.postDataJSON());
      saved = { ...request.postDataJSON(), updatedAt: '2026-10-05T06:20:52Z' };
      return route.fulfill(ok(saved));
    }
    calls.gets += 1;
    return route.fulfill(ok(saved));
  });

  await page.goto('/login');
  await page.getByLabel('Usuario').fill('admin@reservarte.com');
  await page.getByLabel('Contraseña').fill('Secreta123!');
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL('/mis-citas');
  await page.getByRole('link', { name: 'Mi cuenta' }).click();
  await expect(page).toHaveURL('/cuenta');
  return calls;
}

/** «Configuración» del Área de administración (la del Área de usuario es otra pantalla). */
async function openSettings(page: Page) {
  await page.getByRole('link', { name: 'Configuración' }).first().click();
  await expect(page).toHaveURL('/configuracion');
  await expect(page.getByRole('heading', { name: 'Configuración del centro' })).toBeVisible();
}

test.describe('Configuración del centro', () => {
  test('muestra la configuración guardada y la reemplaza entera al guardar', async ({ page }) => {
    const calls = await startSessionAs(page, 'Admin');
    await openSettings(page);

    await expect(page.getByLabel('Zona horaria')).toContainText('Península y Baleares');
    await expect(page.getByLabel('Cancelación tardía (horas)')).toHaveValue('24');
    await expect(page.getByLabel('No presentaciones antes de bloquear')).toHaveValue('3');

    await page.getByLabel('Zona horaria').click();
    await page.getByRole('option', { name: 'Canarias (Atlantic/Canary)' }).click();
    await page.getByLabel('Cancelación tardía (horas)').fill('48');
    await page.getByLabel('No presentaciones antes de bloquear').fill('5');
    await page.getByRole('button', { name: 'Guardar', exact: true }).click();

    await expect(page.locator('[data-type="success"]')).toContainText('Configuración guardada.');
    expect(calls.puts).toEqual([
      { timeZone: 'Atlantic/Canary', cancellationHoursThreshold: 48, maxNoShowsBeforeBlock: 5 },
    ]);
    await expect(page.getByLabel('Zona horaria')).toContainText('Canarias');
    await expect(page.getByLabel('Cancelación tardía (horas)')).toHaveValue('48');

    // Al volver a entrar se pide de nuevo y sale lo guardado.
    await page.getByRole('button', { name: 'Volver' }).click();
    await expect(page).toHaveURL('/cuenta');
    await openSettings(page);
    await expect(page.getByLabel('Zona horaria')).toContainText('Canarias');
    await expect(page.getByLabel('No presentaciones antes de bloquear')).toHaveValue('5');
    expect(calls.gets).toBe(2);
  });

  test('carga el recordatorio por email y guarda 48 h conservando canal y franja', async ({
    page,
  }) => {
    const calls = await startSessionAs(page, 'Admin');
    await openSettings(page);

    await expect(page.getByLabel('Enviar recordatorio por email')).toBeChecked();
    await expect(page.getByLabel('Antelación (horas)')).toHaveValue('24');

    await page.getByLabel('Antelación (horas)').fill('48');
    await page.getByRole('button', { name: 'Guardar recordatorio' }).click();

    await expect(page.locator('[data-type="success"]')).toContainText('Recordatorio guardado.');
    expect(calls.reminderPuts).toEqual([
      {
        hoursBeforeAppointment: 48,
        channel: 'email',
        isActive: true,
        allowedSendStartTime: '09:00:00',
        allowedSendEndTime: '20:00:00',
      },
    ]);
  });

  test('valida los rangos antes de enviar y admite 0 horas', async ({ page }) => {
    const calls = await startSessionAs(page, 'Manager');
    await openSettings(page);

    await page.getByLabel('Cancelación tardía (horas)').fill('');
    await page.getByLabel('No presentaciones antes de bloquear').fill('0');
    await page.getByRole('button', { name: 'Guardar', exact: true }).click();

    await expect(page.getByText('Indica las horas.')).toBeVisible();
    await expect(page.getByText('Debe estar entre 1 y 99.')).toBeVisible();
    expect(calls.puts).toEqual([]);

    await page.getByLabel('Cancelación tardía (horas)').fill('721');
    await expect(page.getByText('Debe estar entre 0 y 720 horas.')).toBeVisible();

    await page.getByLabel('Cancelación tardía (horas)').fill('0');
    await page.getByLabel('No presentaciones antes de bloquear').fill('1');
    await page.getByRole('button', { name: 'Guardar', exact: true }).click();

    await expect(page.locator('[data-type="success"]')).toContainText('Configuración guardada.');
    expect(calls.puts).toEqual([
      { timeZone: 'Europe/Madrid', cancellationHoursThreshold: 0, maxNoShowsBeforeBlock: 1 },
    ]);
  });

  test('el error de la API sale en su campo, y un 403 como aviso', async ({ page }) => {
    await startSessionAs(page, 'Admin');
    await openSettings(page);

    await page.route(SETTINGS, (route) =>
      route.request().method() === 'PUT'
        ? route.fulfill(
            fail(400, 'GEN_VALIDATION_FAILED', 'La petición no supera las validaciones.', [
              {
                field: 'timeZone',
                code: 'UnknownTimeZone',
                message: 'La zona horaria no es válida.',
              },
            ])
          )
        : route.fallback()
    );
    await page.getByRole('button', { name: 'Guardar', exact: true }).click();
    await expect(page.getByText('La zona horaria no es válida.')).toBeVisible();

    await page.unroute(SETTINGS);
    await page.route(SETTINGS, (route) =>
      route.request().method() === 'PUT'
        ? route.fulfill(
            fail(403, 'GEN_FORBIDDEN', 'No tienes permiso para realizar esta operación.')
          )
        : route.fulfill(ok(DEFAULTS))
    );
    await page.getByRole('button', { name: 'Guardar', exact: true }).click();
    await expect(page.locator('[data-type="error"]')).toContainText(
      'No tienes permiso para realizar esta operación.'
    );
    // Un 403 de permiso no cierra la sesión.
    await expect(page).toHaveURL('/configuracion');
  });

  test('si no carga, avisa y deja reintentar', async ({ page }) => {
    await startSessionAs(page, 'Admin');
    await page.route(SETTINGS, (route) =>
      route.fulfill(fail(500, 'GEN_INTERNAL_ERROR', 'Error interno.'))
    );
    await page.getByRole('link', { name: 'Configuración' }).first().click();

    await expect(page.getByText('No se ha podido cargar la configuración.')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Guardar', exact: true })).toHaveCount(0);

    await page.unroute(SETTINGS);
    await page.route(SETTINGS, (route) => route.fulfill(ok(DEFAULTS)));
    await page.getByRole('button', { name: 'Reintentar' }).click();

    await expect(page.getByLabel('Cancelación tardía (horas)')).toHaveValue('24');
  });

  test('una empleada no tiene la entrada en el Área de administración', async ({ page }) => {
    await startSessionAs(page, 'Employee');

    await expect(page.getByRole('heading', { name: 'Área de administración' })).toBeVisible();
    // Solo queda la «Configuración» de la cuenta, en el Área de usuario.
    await expect(page.getByRole('link', { name: 'Configuración' })).toHaveCount(1);
    await page.getByRole('link', { name: 'Configuración' }).click();
    await expect(page).toHaveURL('/cuenta/configuracion');
  });

  // Sin el desplegable abierto: Reka (patrón de Radix) oculta el resto de la página
  // con aria-hidden mientras está abierto y axe lo marca (`aria-hidden-focus`); los
  // demás specs tampoco lo miden así.
  test('cumple WCAG 2.1 AA, también con errores', async ({ page }) => {
    await startSessionAs(page, 'Admin');
    await openSettings(page);
    const axe = () =>
      new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
        .disableRules(['color-contrast'])
        .analyze();

    await expect(page.getByLabel('Antelación (horas)')).toBeVisible();
    expect((await axe()).violations).toEqual([]);
    await page.getByLabel('Cancelación tardía (horas)').fill('');
    await page.getByLabel('No presentaciones antes de bloquear').fill('0');
    await page.getByRole('button', { name: 'Guardar', exact: true }).click();
    await expect(page.getByText('Indica las horas.')).toBeVisible();
    expect((await axe()).violations).toEqual([]);
  });

  test.describe('WhatsApp', () => {
    test('elegir WAHA y cancelar no guarda y deja el valor anterior', async ({ page }) => {
      const calls = await startSessionAs(page, 'Admin');
      await openSettings(page);

      await page.getByLabel('Proveedor de WhatsApp').click();
      await page.getByRole('option', { name: 'WAHA (no oficial)' }).click();
      const dialog = page.getByRole('dialog');
      await expect(dialog).toContainText('incumple las condiciones de WhatsApp');
      await dialog.getByRole('button', { name: 'Cancelar' }).click();

      await expect(dialog).toHaveCount(0);
      await expect(page.getByLabel('Proveedor de WhatsApp')).toContainText('Sin WhatsApp');
      expect(calls.whatsappPuts).toEqual([]);
    });

    test('elegir WAHA y aceptar guarda con acceptWahaRisk y sin sesión', async ({ page }) => {
      const calls = await startSessionAs(page, 'Admin');
      await openSettings(page);

      await page.getByLabel('Proveedor de WhatsApp').click();
      await page.getByRole('option', { name: 'WAHA (no oficial)' }).click();
      await page.getByRole('button', { name: 'Acepto el riesgo' }).click();

      await expect(page.locator('[data-type="success"]')).toContainText(
        'Proveedor de WhatsApp guardado.'
      );
      expect(calls.whatsappPuts).toEqual([
        { provider: 'waha', metaPhoneNumberId: null, metaAccessToken: null, acceptWahaRisk: true },
      ]);
      expect(calls.whatsappPuts[0]).not.toHaveProperty('wahaSession');
      await expect(page.getByLabel('Proveedor de WhatsApp')).toContainText('WAHA (no oficial)');
      await expect(page.getByText('Riesgo aceptado el 16/12/2026')).toBeVisible();
    });

    test('sin servidor de WAHA asignado la opción está deshabilitada', async ({ page }) => {
      const calls = await startSessionAs(page, 'Admin', {
        ...WHATSAPP_DEFAULTS,
        wahaServerAssigned: false,
      });
      await openSettings(page);

      await expect(
        page.getByText('Tu centro aún no tiene un servidor de WAHA asignado')
      ).toBeVisible();
      await page.getByLabel('Proveedor de WhatsApp').click();
      await expect(page.getByRole('option', { name: 'WAHA (no oficial)' })).toHaveAttribute(
        'aria-disabled',
        'true'
      );
      await expect(page.getByRole('dialog')).toHaveCount(0);
      expect(calls.whatsappPuts).toEqual([]);
    });

    test('un 409 de servidor de WAHA avisa y vuelve al valor anterior', async ({ page }) => {
      await startSessionAs(page, 'Admin');
      await openSettings(page);
      await page.route(WHATSAPP, (route) =>
        route.request().method() === 'PUT'
          ? route.fulfill(
              fail(409, 'ORG_WHATSAPP_NO_WAHA_SERVER', 'El centro no tiene servidor de WAHA.')
            )
          : route.fallback()
      );

      await page.getByLabel('Proveedor de WhatsApp').click();
      await page.getByRole('option', { name: 'WAHA (no oficial)' }).click();
      await page.getByRole('button', { name: 'Acepto el riesgo' }).click();

      await expect(page.locator('[data-type="error"]')).toContainText(
        'Tu centro aún no tiene un servidor de WAHA asignado'
      );
      await expect(page.getByLabel('Proveedor de WhatsApp')).toContainText('Sin WhatsApp');
    });

    test.describe('Meta', () => {
      const META_SAVED = {
        ...WHATSAPP_DEFAULTS,
        provider: 'meta',
        metaPhoneNumberId: '1234567890',
        metaTokenConfigured: true,
      };
      const META_STATUS = '**/api/v1/organization/whatsapp/meta/status';

      async function pickMeta(page: Page) {
        await page.getByLabel('Proveedor de WhatsApp').click();
        await page.getByRole('option', { name: 'API oficial de Meta' }).click();
      }

      test('elegir Meta muestra el formulario sin guardar nada y el PUT lleva todo junto', async ({
        page,
      }) => {
        const calls = await startSessionAs(page, 'Admin');
        await openSettings(page);
        await expect(page.getByLabel('Identificador del número')).toHaveCount(0);

        await pickMeta(page);
        await expect(page.getByLabel('Identificador del número')).toBeVisible();
        expect(calls.whatsappPuts).toEqual([]);

        await page.getByLabel('Identificador del número').fill('1234567890');
        await page.getByLabel('Token de acceso').fill('EAAB-secreto');
        await page.getByRole('button', { name: 'Guardar', exact: true }).last().click();

        await expect(page.locator('[data-type="success"]')).toContainText(
          'Proveedor de WhatsApp guardado.'
        );
        expect(calls.whatsappPuts).toEqual([
          {
            provider: 'meta',
            metaPhoneNumberId: '1234567890',
            metaAccessToken: 'EAAB-secreto',
            acceptWahaRisk: false,
          },
        ]);
        await expect(page.getByLabel('Proveedor de WhatsApp')).toContainText('API oficial de Meta');
        await expect(page.getByLabel('Token de acceso')).toHaveValue('');
      });

      test('un identificador no numérico se rechaza en su campo sin llamar a la API', async ({
        page,
      }) => {
        const calls = await startSessionAs(page, 'Admin');
        await openSettings(page);
        await pickMeta(page);
        await page.getByLabel('Identificador del número').fill('abc-123');
        await page.getByLabel('Token de acceso').fill('tok');
        await page.getByRole('button', { name: 'Guardar', exact: true }).last().click();

        await expect(page.getByText('El identificador solo lleva dígitos.')).toBeVisible();
        expect(calls.whatsappPuts).toEqual([]);
      });

      test('sin token guardado el token es obligatorio y no se llama a la API', async ({
        page,
      }) => {
        const calls = await startSessionAs(page, 'Admin');
        await openSettings(page);
        await pickMeta(page);
        await page.getByLabel('Identificador del número').fill('123');
        await page.getByRole('button', { name: 'Guardar', exact: true }).last().click();

        await expect(page.getByText('Indica el token de acceso.')).toBeVisible();
        expect(calls.whatsappPuts).toEqual([]);
      });

      test('guardar sin token conserva el guardado: el PUT va sin token', async ({ page }) => {
        const calls = await startSessionAs(page, 'Admin', META_SAVED);
        await openSettings(page);
        await expect(page.getByLabel('Identificador del número')).toHaveValue('1234567890');
        await expect(page.getByLabel('Token de acceso')).toHaveValue('');

        await page.getByLabel('Identificador del número').fill('987654321');
        await page.getByRole('button', { name: 'Guardar', exact: true }).last().click();

        await expect(page.locator('[data-type="success"]')).toBeVisible();
        expect(calls.whatsappPuts).toEqual([
          {
            provider: 'meta',
            metaPhoneNumberId: '987654321',
            metaAccessToken: null,
            acceptWahaRisk: false,
          },
        ]);
      });

      test('un 400 deja el formulario, lo escrito y el selector en Meta, con el error en su campo', async ({
        page,
      }) => {
        await startSessionAs(page, 'Admin');
        await page.route(WHATSAPP, (route) =>
          route.request().method() === 'PUT'
            ? route.fulfill(
                fail(400, 'GEN_VALIDATION_FAILED', 'Datos no válidos.', [
                  {
                    field: 'metaAccessToken',
                    code: 'MetaAccessTokenRequired',
                    message: 'El token de Meta es obligatorio.',
                  },
                ])
              )
            : route.fulfill(ok(WHATSAPP_DEFAULTS))
        );
        await openSettings(page);
        await pickMeta(page);
        await page.getByLabel('Identificador del número').fill('1234567890');
        await page.getByLabel('Token de acceso').fill('tok');
        await page.getByRole('button', { name: 'Guardar', exact: true }).last().click();

        await expect(page.getByText('El token de Meta es obligatorio.')).toBeVisible();
        await expect(page.getByLabel('Identificador del número')).toHaveValue('1234567890');
        await expect(page.getByLabel('Token de acceso')).toHaveValue('tok');
        await expect(page.getByLabel('Proveedor de WhatsApp')).toContainText('API oficial de Meta');
      });

      test('un 500 avisa y deja el formulario intacto', async ({ page }) => {
        await startSessionAs(page, 'Admin');
        await page.route(WHATSAPP, (route) =>
          route.request().method() === 'PUT'
            ? route.fulfill(fail(500, 'GEN_INTERNAL_ERROR', 'Error.'))
            : route.fulfill(ok(WHATSAPP_DEFAULTS))
        );
        await openSettings(page);
        await pickMeta(page);
        await page.getByLabel('Identificador del número').fill('1234567890');
        await page.getByLabel('Token de acceso').fill('tok');
        await page.getByRole('button', { name: 'Guardar', exact: true }).last().click();

        await expect(page.locator('[data-type="error"]')).toContainText(
          'No se han podido guardar las credenciales de Meta.'
        );
        await expect(page.getByLabel('Identificador del número')).toHaveValue('1234567890');
        await expect(page.getByLabel('Token de acceso')).toHaveValue('tok');
        await expect(page.getByLabel('Proveedor de WhatsApp')).toContainText('API oficial de Meta');
      });

      test('cambiar a Sin WhatsApp oculta el formulario y guarda como siempre', async ({
        page,
      }) => {
        const calls = await startSessionAs(page, 'Admin');
        await openSettings(page);
        await pickMeta(page);
        await expect(page.getByLabel('Identificador del número')).toBeVisible();
        await page.getByLabel('Proveedor de WhatsApp').click();
        await page.getByRole('option', { name: 'Sin WhatsApp' }).click();
        await expect(page.getByLabel('Identificador del número')).toHaveCount(0);
        expect(calls.whatsappPuts).toEqual([]);
      });

      test('comprobar conexión muestra el número verificado', async ({ page }) => {
        await startSessionAs(page, 'Admin', META_SAVED);
        await page.route(META_STATUS, (route) =>
          route.fulfill(ok({ status: 'connected', displayPhoneNumber: '+34 600 000 000' }))
        );
        await openSettings(page);
        await page.getByRole('button', { name: 'Comprobar conexión' }).click();
        await expect(page.getByRole('status').filter({ hasText: 'Conectado' })).toContainText(
          '+34 600 000 000'
        );
      });

      test('comprobar conexión con credenciales inválidas avisa', async ({ page }) => {
        await startSessionAs(page, 'Admin', META_SAVED);
        await page.route(META_STATUS, (route) =>
          route.fulfill(ok({ status: 'invalid_credentials', displayPhoneNumber: null }))
        );
        await openSettings(page);
        await page.getByRole('button', { name: 'Comprobar conexión' }).click();
        await expect(
          page.getByRole('alert').filter({ hasText: 'Credenciales no válidas' })
        ).toBeVisible();
      });

      test('el formulario de Meta cumple WCAG 2.1 AA', async ({ page }) => {
        await startSessionAs(page, 'Admin', META_SAVED);
        await openSettings(page);
        await expect(page.getByLabel('Identificador del número')).toBeVisible();

        const results = await new AxeBuilder({ page })
          .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
          .disableRules(['color-contrast'])
          .analyze();
        expect(results.violations).toEqual([]);
      });
    });

    test('una Manager no ve la sección de WhatsApp', async ({ page }) => {
      await startSessionAs(page, 'Manager');
      await openSettings(page);
      await expect(page.getByLabel('Antelación (horas)')).toBeVisible();
      await expect(page.getByLabel('Proveedor de WhatsApp')).toHaveCount(0);
    });

    // Con el diálogo abierto (no un Select): Reka oculta lo demás con aria-hidden.
    test('el diálogo de riesgo cumple WCAG 2.1 AA', async ({ page }) => {
      await startSessionAs(page, 'Admin');
      await openSettings(page);
      await page.getByLabel('Proveedor de WhatsApp').click();
      await page.getByRole('option', { name: 'WAHA (no oficial)' }).click();
      await expect(page.getByRole('dialog')).toBeVisible();

      const results = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
        .disableRules(['color-contrast'])
        .analyze();
      expect(results.violations).toEqual([]);
    });
  });

  test.describe('Vinculación de WAHA', () => {
    const WAHA_PROVIDER = { ...WHATSAPP_DEFAULTS, provider: 'waha' };
    const STATUS = '**/api/v1/organization/whatsapp/waha/status';
    const START = '**/api/v1/organization/whatsapp/waha/start';
    const QR = '**/api/v1/organization/whatsapp/waha/qr';
    // PNG de 1x1 distintos: basta con que el base64 cambie.
    const PNG_A =
      'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==';
    const PNG_B =
      'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGNgYGD4DwABBAEAHnOcQAAAAABJRU5ErkJggg==';

    interface WahaCalls {
      status: number;
      qr: number;
      start: number;
    }

    /** Simula los tres endpoints; `statuses` se consume en orden y repite el último. */
    async function mockWaha(
      page: Page,
      options: {
        statuses: string[];
        start?: string | ReturnType<typeof fail>;
        qr?: (n: number) => ReturnType<typeof ok> | ReturnType<typeof fail>;
      }
    ) {
      const calls: WahaCalls = { status: 0, qr: 0, start: 0 };
      await page.route(STATUS, (route) => {
        const status = options.statuses[Math.min(calls.status, options.statuses.length - 1)];
        calls.status += 1;
        return route.fulfill(ok({ status }));
      });
      await page.route(START, (route) => {
        calls.start += 1;
        const start = options.start ?? 'waiting_qr';
        return route.fulfill(typeof start === 'string' ? ok({ status: start }) : start);
      });
      await page.route(QR, (route) => {
        calls.qr += 1;
        return route.fulfill(
          options.qr ? options.qr(calls.qr) : ok({ qrPngBase64: calls.qr % 2 ? PNG_A : PNG_B })
        );
      });
      return calls;
    }

    test('con la sesión conectada muestra el estado y no ofrece vincular', async ({ page }) => {
      await startSessionAs(page, 'Admin', WAHA_PROVIDER);
      const calls = await mockWaha(page, { statuses: ['connected'] });
      await openSettings(page);

      await expect(page.getByRole('status').filter({ hasText: 'Conectado' })).toBeVisible();
      await expect(page.getByRole('button', { name: 'Vincular número' })).toHaveCount(0);
      expect(calls.start).toBe(0);
    });

    test('sin proveedor WAHA no aparece el panel', async ({ page }) => {
      await startSessionAs(page, 'Admin');
      await openSettings(page);
      await expect(page.getByLabel('Proveedor de WhatsApp')).toBeVisible();
      await expect(page.getByTestId('waha-link-panel')).toHaveCount(0);
    });

    test('vincula: sin vincular → QR que se renueva → conectado', async ({ page }) => {
      await page.clock.install();
      await startSessionAs(page, 'Admin', WAHA_PROVIDER);
      const calls = await mockWaha(page, {
        statuses: ['not_configured', 'waiting_qr', 'waiting_qr', 'connected'],
      });
      await openSettings(page);

      await expect(page.getByText('Sin vincular')).toBeVisible();
      await page.getByRole('button', { name: 'Vincular número' }).click();
      const qr = page.getByAltText('Código QR para vincular el número de WhatsApp del centro');
      await expect(qr).toBeVisible();
      const first = await qr.getAttribute('src');

      await page.clock.runFor(3100);
      await expect.poll(() => qr.getAttribute('src')).not.toBe(first);
      expect(calls.qr).toBeGreaterThanOrEqual(2);

      await page.clock.runFor(3100);
      await page.clock.runFor(3100);
      await expect(page.getByRole('status').filter({ hasText: 'Conectado' })).toBeVisible();
      await expect(qr).toHaveCount(0);
      await expect(page.getByRole('button', { name: 'Vincular número' })).toHaveCount(0);
    });

    test('un 502 al pedir el QR detiene el sondeo y avisa', async ({ page }) => {
      await page.clock.install();
      await startSessionAs(page, 'Admin', WAHA_PROVIDER);
      const calls = await mockWaha(page, {
        statuses: ['not_configured', 'waiting_qr'],
        qr: () => fail(502, 'ORG_WHATSAPP_UNAVAILABLE', 'WAHA no responde.'),
      });
      await openSettings(page);
      await page.getByRole('button', { name: 'Vincular número' }).click();

      const alert = page
        .getByRole('alert')
        .filter({ hasText: 'El servidor de WhatsApp no responde' });
      await expect(alert).toContainText('inténtalo más tarde');
      await expect(page.getByRole('button', { name: 'Vincular número' })).toBeVisible();
      const before = { status: calls.status, qr: calls.qr };

      await page.clock.runFor(30_000);
      await expect(alert).toBeVisible();
      expect({ status: calls.status, qr: calls.qr }).toEqual(before);
    });

    test('un 409 sin servidor asignado al arrancar avisa y no sondea', async ({ page }) => {
      await page.clock.install();
      await startSessionAs(page, 'Admin', WAHA_PROVIDER);
      const calls = await mockWaha(page, {
        statuses: ['not_configured'],
        start: fail(409, 'ORG_WHATSAPP_NO_WAHA_SERVER', 'Sin servidor.'),
      });
      await openSettings(page);
      await page.getByRole('button', { name: 'Vincular número' }).click();

      const alert = page.getByRole('alert').filter({ hasText: 'aún no tiene un servidor de WAHA' });
      await expect(alert).toBeVisible();
      const before = { status: calls.status, qr: calls.qr };
      await page.clock.runFor(30_000);
      await expect(alert).toBeVisible();
      expect({ status: calls.status, qr: calls.qr }).toEqual(before);
    });

    test('un error de red durante el sondeo avisa y permite reintentar', async ({ page }) => {
      await page.clock.install();
      await startSessionAs(page, 'Admin', WAHA_PROVIDER);
      let statusCalls = 0;
      await page.route(STATUS, (route) => {
        statusCalls += 1;
        return statusCalls === 1
          ? route.fulfill(ok({ status: 'not_configured' }))
          : route.abort('failed');
      });
      await page.route(START, (route) => route.fulfill(ok({ status: 'starting' })));
      await openSettings(page);
      await page.getByRole('button', { name: 'Vincular número' }).click();

      await page.clock.runFor(3100);
      await expect(page.getByRole('alert')).toContainText('No se ha podido comprobar');
      await expect(page.getByRole('button', { name: 'Vincular número' })).toBeVisible();
      const before = statusCalls;
      await page.clock.runFor(30_000);
      expect(statusCalls).toBe(before);
    });

    test('a los 2 minutos oculta el QR y avisa de que caducó', async ({ page }) => {
      await page.clock.install();
      await startSessionAs(page, 'Admin', WAHA_PROVIDER);
      await mockWaha(page, { statuses: ['not_configured', 'waiting_qr'] });
      await openSettings(page);
      await page.getByRole('button', { name: 'Vincular número' }).click();
      const qr = page.getByAltText('Código QR para vincular el número de WhatsApp del centro');
      await expect(qr).toBeVisible();

      for (let i = 0; i < 42; i += 1) await page.clock.runFor(3000);

      await expect(qr).toHaveCount(0);
      await expect(page.getByRole('alert')).toContainText('ha caducado');
      await expect(page.getByRole('button', { name: 'Vincular número' })).toBeVisible();
    });

    test('con el QR visible cumple WCAG 2.1 AA', async ({ page }) => {
      await startSessionAs(page, 'Admin', WAHA_PROVIDER);
      await mockWaha(page, { statuses: ['waiting_qr'] });
      await openSettings(page);
      await expect(
        page.getByAltText('Código QR para vincular el número de WhatsApp del centro')
      ).toBeVisible();

      const results = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
        .disableRules(['color-contrast'])
        .analyze();
      expect(results.violations).toEqual([]);
    });
  });
});
