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
 * Fin de sesión por código de error (RA-869f18urw).
 *
 * En el 403 el interceptor de `client.ts` discrimina por `error.code` (en el
 * 401 decide por status, con la lista de endpoints exceptuados: login, MFA y
 * refresh, cuyos 401 son resultado de negocio).
 *
 * Todos los 403 de la API llevan envelope (desde RA-869f1anz3), pero no todos
 * significan lo mismo, y este spec separa los que se confunden:
 *  - `ORG_TENANT_MISMATCH` (TenantMiddleware): la sesión es de otro tenant →
 *    es el único que cierra la sesión.
 *  - `GEN_FORBIDDEN`: el 403 real de `[Authorize(Roles=…)]` (evento
 *    OnForbidden de JwtBearer) y de las reglas por dato de los servicios
 *    (p. ej. un Manager que intenta tocar a un Admin, RA-869d7ezz4) →
 *    «no tienes permiso», NO cierra la sesión.
 *  - **Sin cuerpo**: la API ya no lo emite, pero puede llegar de un proxy o
 *    WAF intermedio → el interceptor no debe romperse ni cerrar la sesión.
 *
 * La enumeración NO es el catálogo completo de 403: un controlador puede
 * devolver otro 403 de negocio con envelope (p. ej. `CUST_BLOCKED`), que
 * tampoco cerraría la sesión.
 */

const json = (status: number, body: unknown) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

const errorEnvelope = (code: string) => ({
  success: false,
  data: null,
  error: { code, message: 'stub', details: null },
  meta: null,
});

/**
 * Token con forma de JWT (con `sub`): Mis citas pide las citas de la sesión, cuya cabecera
 * `Authorization` muestra que el token sigue en memoria (H-64).
 */
function fakeJwt(sub: string): string {
  const encode = (value: object) => Buffer.from(JSON.stringify(value)).toString('base64url');
  return `${encode({ alg: 'HS256' })}.${encode({ sub })}.firma`;
}

/** Respuesta del refresh-token con la cookie válida: access token y usuario. */
function sessionFromCookie(accessToken: string) {
  return json(200, {
    success: true,
    data: {
      accessToken,
      user: { id: 7, email: 'a@b.com', firstName: 'Ana', lastName: 'López', rol: 'Customer' },
      mfaRequired: false,
      mfaTicket: null,
    },
    error: null,
    meta: null,
  });
}

/**
 * Abre sesión como tras el callback OAuth (`1an3cktg5zk`): el primer refresh-token devuelve la
 * sesión de la cookie y los siguientes, el 401 del `beforeEach`. Aterriza en Mis citas, que pide
 * las citas: el endpoint protegido con el que se ejercita el interceptor.
 */
async function startSession(page: import('@playwright/test').Page, token: string) {
  await page.route(
    '**/api/v1/auth/refresh-token',
    (route) => route.fulfill(sessionFromCookie(token)),
    { times: 1 }
  );
  await page.goto('/auth/callback');
}

/**
 * Responde a las citas con el envelope de error y el `code` dado. Con `code === null` responde
 * SIN CUERPO: la forma que tenía el 403 de `[Authorize(Roles=…)]` antes de RA-869f1anz3, y la
 * que aún puede llegar de un proxy intermedio.
 */
async function stubAppointments(
  page: import('@playwright/test').Page,
  status: number,
  code: string | null
) {
  await page.route(/\/api\/v1\/appointments(\?|$)/, (route) =>
    code === null
      ? route.fulfill({ status, body: '' })
      : route.fulfill(json(status, errorEnvelope(code)))
  );
}

test.describe('Fin de sesión: 401 por status, 403 por error.code', () => {
  test('403 ORG_TENANT_MISMATCH cierra la sesión y vuelve a login', async ({ page }) => {
    await stubAppointments(page, 403, 'ORG_TENANT_MISMATCH');
    const logout = page.waitForRequest('**/api/v1/auth/logout');

    await startSession(page, fakeJwt('7'));

    await expect(page).toHaveURL(/\/login/);

    // Antes de volver a login se revoca la cookie: si no, la recarga recuperaría la sesión.
    expect((await logout).headers()['x-requested-with']).toBe('ReservArte');
    expect(await page.evaluate(() => localStorage.getItem('authToken'))).toBeNull();
  });

  test('403 SIN cuerpo (p. ej. de un proxy) no rompe el interceptor ni cierra la sesión', async ({
    page,
  }) => {
    // Sin cuerpo no hay error.code que consultar: el interceptor no debe
    // romperse ni cerrar sesión. La API ya no lo emite (RA-869f1anz3), pero
    // un intermediario sí podría.
    await stubAppointments(page, 403, null);
    const appointments = page.waitForRequest(/\/api\/v1\/appointments(\?|$)/);

    const token = fakeJwt('7');
    await startSession(page, token);

    await expect(page).toHaveURL('/mis-citas');

    // La sesión sigue: la llamada llevaba el token (en memoria, no en localStorage).
    expect((await appointments).headers().authorization).toBe(`Bearer ${token}`);
    expect(await page.evaluate(() => localStorage.getItem('authToken'))).toBeNull();
  });

  // Forma real del 403 de rol desde RA-869f1anz3: envelope con GEN_FORBIDDEN
  // (verificado en runtime contra /api/v1/employees con un token de Employee).
  test('403 GEN_FORBIDDEN (el real de [Authorize(Roles)]) NO cierra la sesión', async ({
    page,
  }) => {
    await stubAppointments(page, 403, 'GEN_FORBIDDEN');
    const appointments = page.waitForRequest(/\/api\/v1\/appointments(\?|$)/);

    const token = fakeJwt('8');
    await startSession(page, token);

    await expect(page).toHaveURL('/mis-citas');
    expect((await appointments).headers().authorization).toBe(`Bearer ${token}`);
    expect(await page.evaluate(() => localStorage.getItem('authToken'))).toBeNull();
  });
});

test.describe('Token caducado: renovación con la cookie (1an3cktg5zj)', () => {
  test('un 401 renueva el token, repite la petición y la página carga sin salir', async ({
    page,
  }) => {
    const expired = fakeJwt('7');
    const renewed = fakeJwt('7') + 'nuevo';
    const seen: (string | undefined)[] = [];
    await page.route(/\/api\/v1\/appointments(\?|$)/, (route) => {
      const auth = route.request().headers().authorization;
      seen.push(auth);
      return route.fulfill(
        auth === `Bearer ${renewed}`
          ? json(200, { success: true, data: { items: [] }, error: null, meta: null })
          : json(401, errorEnvelope('GEN_UNAUTHORIZED'))
      );
    });
    // El primer refresh es el del arranque (sesión con el token ya caducado); el segundo, la renovación.
    const refreshes: string[] = [];
    await page.route('**/api/v1/auth/refresh-token', (route) => {
      refreshes.push(route.request().headers()['x-requested-with'] ?? '');
      return route.fulfill(sessionFromCookie(refreshes.length === 1 ? expired : renewed));
    });

    await page.goto('/auth/callback');

    await expect(page).toHaveURL('/mis-citas');
    await expect.poll(() => seen).toContain(`Bearer ${renewed}`);
    expect(seen[0]).toBe(`Bearer ${expired}`);
    expect(refreshes).toEqual(['ReservArte', 'ReservArte']);
    await expect(page).toHaveURL('/mis-citas');
    await expect(page.getByText('No hay citas asignadas')).toBeVisible();
  });

  test('si la renovación falla, cierra la sesión y vuelve a login', async ({ page }) => {
    await page.route(/\/api\/v1\/appointments(\?|$)/, (route) =>
      route.fulfill(json(401, errorEnvelope('GEN_UNAUTHORIZED')))
    );
    const logout = page.waitForRequest('**/api/v1/auth/logout');

    await startSession(page, fakeJwt('7'));

    await expect(page).toHaveURL(/\/login/);
    expect((await logout).headers()['x-requested-with']).toBe('ReservArte');
  });
});
