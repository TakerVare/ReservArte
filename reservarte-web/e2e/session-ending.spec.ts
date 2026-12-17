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

/**
 * Responde al endpoint protegido con el envelope de error y el `code` dado.
 * Con `code === null` responde SIN CUERPO: la forma que tenía el 403 de
 * `[Authorize(Roles=…)]` antes de RA-869f1anz3, y la que aún puede llegar de
 * un proxy intermedio.
 */
async function stubAccountMe(
  page: import('@playwright/test').Page,
  status: number,
  code: string | null
) {
  await page.route('**/api/v1/account/me', async (route) => {
    if (code === null) {
      return route.fulfill({ status, body: '' });
    }
    return route.fulfill({
      status,
      contentType: 'application/json',
      body: JSON.stringify({
        success: false,
        data: null,
        error: { code, message: 'stub', details: null },
        meta: null,
      }),
    });
  });
}

/**
 * Token con forma de JWT (con `sub`): sin usuario cargado (el `/account/me` falla), Mis citas
 * saca de él de quién es la sesión y pide sus citas, cuya cabecera `Authorization` muestra que
 * el token sigue en memoria (H-64).
 */
function fakeJwt(sub: string): string {
  const encode = (value: object) => Buffer.from(JSON.stringify(value)).toString('base64url');
  return `${encode({ alg: 'HS256' })}.${encode({ sub })}.firma`;
}

/** Deja una sesión iniciada y aterriza en el área privada vía callback OAuth. */
async function startSession(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/account/me', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: { id: '1', email: 'a@b.com', role: 'Employee', organizationId: 'org' },
        error: null,
        meta: null,
      }),
    })
  );

  await page.goto('/auth/callback#access_token=fake-access&refresh_token=fake-refresh');
  await expect(page).toHaveURL('/mis-citas');
  await page.unroute('**/api/v1/account/me');
}

test.describe('Fin de sesión: 401 por status, 403 por error.code', () => {
  test('403 ORG_TENANT_MISMATCH cierra la sesión y vuelve a login', async ({ page }) => {
    await startSession(page);
    await stubAccountMe(page, 403, 'ORG_TENANT_MISMATCH');
    const logout = page.waitForRequest('**/api/v1/auth/logout');

    // Provoca una llamada al endpoint protegido desde la propia app.
    await page.evaluate(() => {
      window.location.href = '/auth/callback#access_token=otro&refresh_token=otro';
    });

    await expect(page).toHaveURL(/\/login/);

    // Antes de volver a login se revoca la cookie: si no, la recarga recuperaría la sesión.
    expect((await logout).headers()['x-requested-with']).toBe('ReservArte');
    expect(await page.evaluate(() => localStorage.getItem('authToken'))).toBeNull();
  });

  test('403 SIN cuerpo (p. ej. de un proxy) no rompe el interceptor ni cierra la sesión', async ({
    page,
  }) => {
    await startSession(page);

    // Sin cuerpo no hay error.code que consultar: el interceptor no debe
    // romperse ni cerrar sesión. La API ya no lo emite (RA-869f1anz3), pero
    // un intermediario sí podría.
    await stubAccountMe(page, 403, null);
    const appointments = page.waitForRequest(/\/api\/v1\/appointments(\?|$)/);

    const token = fakeJwt('7');
    await page.goto(`/auth/callback#access_token=${token}&refresh_token=r`);

    await expect(page).toHaveURL('/mis-citas');

    // La sesión sigue: la siguiente llamada lleva el token (en memoria, no en localStorage).
    expect((await appointments).headers().authorization).toBe(`Bearer ${token}`);
    expect(await page.evaluate(() => localStorage.getItem('authToken'))).toBeNull();
  });

  // Forma real del 403 de rol desde RA-869f1anz3: envelope con GEN_FORBIDDEN
  // (verificado en runtime contra /api/v1/employees con un token de Employee).
  test('403 GEN_FORBIDDEN (el real de [Authorize(Roles)]) NO cierra la sesión', async ({
    page,
  }) => {
    await startSession(page);
    await stubAccountMe(page, 403, 'GEN_FORBIDDEN');
    const appointments = page.waitForRequest(/\/api\/v1\/appointments(\?|$)/);

    // Se provoca la llamada DESDE la app (el callback consulta /me con el
    // mismo cliente Axios), que es la única forma de ejercitar el interceptor:
    // un fetch suelto no pasaría por él y el test no probaría nada.
    const token = fakeJwt('8');
    await page.goto(`/auth/callback#access_token=${token}&refresh_token=r`);

    // La página tolera que /me falle y sigue a la app: la sesión NO se cierra.
    await expect(page).toHaveURL('/mis-citas');

    expect((await appointments).headers().authorization).toBe(`Bearer ${token}`);
    expect(await page.evaluate(() => localStorage.getItem('authToken'))).toBeNull();
  });
});

test.describe('Token caducado: renovación con la cookie (1an3cktg5zj)', () => {
  const ok = (data: unknown) => ({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify({ success: true, data, error: null, meta: null }),
  });

  test('un 401 renueva el token, repite la petición y la página carga sin salir', async ({
    page,
  }) => {
    const expired = fakeJwt('7');
    const renewed = fakeJwt('7') + 'nuevo';
    const seen: (string | undefined)[] = [];
    let expiredServed = false;
    await page.route(/\/api\/v1\/appointments(\?|$)/, (route) => {
      const auth = route.request().headers().authorization;
      seen.push(auth);
      if (auth === `Bearer ${renewed}`) {
        return route.fulfill(ok({ items: [] }));
      }
      expiredServed = true;
      return route.fulfill({
        status: 401,
        contentType: 'application/json',
        body: JSON.stringify({
          success: false,
          data: null,
          error: { code: 'GEN_UNAUTHORIZED', message: 'stub', details: null },
          meta: null,
        }),
      });
    });
    await page.route('**/api/v1/account/me', (route) =>
      route.fulfill(ok({ id: '7', email: 'a@b.com', role: 'Customer', organizationId: 'org' }))
    );
    const refreshes: string[] = [];
    await page.route('**/api/v1/auth/refresh-token', (route) => {
      if (!expiredServed) {
        // El refresh del arranque de cada carga: todavía sin cookie.
        return route.fulfill({ status: 401, body: '' });
      }
      refreshes.push(route.request().headers()['x-requested-with'] ?? '');
      return route.fulfill(
        ok({
          accessToken: renewed,
          refreshToken: 'r',
          user: { id: 7, email: 'a@b.com', firstName: 'Ana', lastName: 'López', rol: 'Customer' },
          mfaRequired: false,
          mfaTicket: null,
        })
      );
    });
    await page.goto(`/auth/callback#access_token=${expired}&refresh_token=r`);

    await expect(page).toHaveURL('/mis-citas');
    await expect.poll(() => seen).toContain(`Bearer ${renewed}`);
    expect(seen[0]).toBe(`Bearer ${expired}`);
    expect(refreshes).toEqual(['ReservArte']);
    await expect(page).toHaveURL('/mis-citas');
    await expect(page.getByText('No hay citas asignadas')).toBeVisible();
  });

  test('si la renovación falla, cierra la sesión y vuelve a login', async ({ page }) => {
    await page.route(/\/api\/v1\/appointments(\?|$)/, (route) =>
      route.fulfill({
        status: 401,
        contentType: 'application/json',
        body: JSON.stringify({
          success: false,
          data: null,
          error: { code: 'GEN_UNAUTHORIZED', message: 'stub', details: null },
          meta: null,
        }),
      })
    );
    await page.route('**/api/v1/account/me', (route) =>
      route.fulfill(ok({ id: '7', email: 'a@b.com', role: 'Customer', organizationId: 'org' }))
    );
    const logout = page.waitForRequest('**/api/v1/auth/logout');

    await page.goto(`/auth/callback#access_token=${fakeJwt('7')}&refresh_token=r`);

    await expect(page).toHaveURL(/\/login/);
    expect((await logout).headers()['x-requested-with']).toBe('ReservArte');
  });
});
