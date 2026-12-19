import { test, expect, type Page, type Request } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

/**
 * Gestión de categorías de servicio con la API simulada: listar activas y de baja,
 * crear, editar, dar de baja con confirmación, reactivar, error de validación en su
 * campo y axe. Misma excepción de contraste que login.a11y.spec.ts (RA-869f0v6vm).
 */

const ok = (data: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify({ success: true, data, error: null, meta: {} }),
});
const fail = (status: number, code: string, field: string | null, message: string) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify({
    success: false,
    data: null,
    error: {
      code,
      message,
      details: field ? [{ field, code: 'X', message }] : [],
    },
    meta: {},
  }),
});

interface Calls {
  lists: URL[];
  bodies: Record<string, unknown[]>;
  paths: string[];
}

async function setup(page: Page, options: { forbidDelete?: boolean } = {}) {
  const calls: Calls = { lists: [], bodies: {}, paths: [] };
  const record = (key: string, request: Request) => {
    (calls.bodies[key] ??= []).push(request.postDataJSON());
  };
  let categories = [
    {
      id: 1,
      name: 'Cejas',
      description: 'Todo para cejas',
      color: '#ff00aa',
      displayOrder: 0,
      isActive: true,
    },
    { id: 2, name: 'Pestañas', description: null, color: null, displayOrder: 1, isActive: true },
    { id: 3, name: 'Antigua', description: null, color: null, displayOrder: 2, isActive: false },
  ];

  await page.route('**/api/v1/**', (route) => route.fulfill(ok({ items: [] })));
  await page.route('**/api/v1/auth/login', (route) =>
    route.fulfill(
      ok({
        accessToken: 'fake',
        refreshToken: 'r',
        mfaRequired: false,
        mfaTicket: null,
        user: { id: 1, email: 'admin@reservarte.com', firstName: 'A', lastName: 'B', rol: 'Admin' },
      })
    )
  );
  await page.route(/\/api\/v1\/services\/categories(\?.*)?$/, (route) => {
    const request = route.request();
    if (request.method() === 'POST') {
      record('create', request);
      const body = request.postDataJSON();
      if (body.name === 'Rechazada') {
        return route.fulfill(
          fail(400, 'GEN_VALIDATION_FAILED', 'Name', 'Ya existe una categoría con ese nombre.')
        );
      }
      const created = { id: 9, isActive: true, ...body };
      categories = [...categories, created];
      return route.fulfill(ok(created, 201));
    }
    const url = new URL(request.url());
    calls.lists.push(url);
    const isActive = url.searchParams.get('isActive');
    const items = categories.filter((c) => isActive === null || String(c.isActive) === isActive);
    return route.fulfill(ok({ items }));
  });
  await page.route(/\/api\/v1\/services\/categories\/\d+(\/reactivate)?$/, (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const id = Number(path.split('/').filter((p) => /^\d+$/.test(p))[0]);
    calls.paths.push(`${request.method()} ${path}`);
    if (request.method() === 'PUT') {
      record('update', request);
      categories = categories.map((c) => (c.id === id ? { ...c, ...request.postDataJSON() } : c));
    } else if (request.method() === 'DELETE') {
      if (options.forbidDelete) {
        return route.fulfill(fail(403, 'GEN_FORBIDDEN', null, 'No tienes permiso para esto.'));
      }
      categories = categories.map((c) => (c.id === id ? { ...c, isActive: false } : c));
    } else {
      categories = categories.map((c) => (c.id === id ? { ...c, isActive: true } : c));
    }
    return route.fulfill(ok(categories.find((c) => c.id === id)));
  });

  await page.goto('/login');
  await page.getByLabel('Usuario').fill('admin@reservarte.com');
  await page.getByLabel('Contraseña').fill('Secreta123!');
  await page.getByRole('button', { name: 'Entrar' }).click();
  // El personal aterriza en Citas desde 1an3cktg5zm.
  await expect(page).toHaveURL('/citas');
  await page.getByRole('link', { name: 'Mi cuenta' }).click();
  await page.getByRole('link', { name: 'Categorías' }).click();
  await expect(page).toHaveURL('/categorias');
  return calls;
}

test.describe('Gestión de categorías', () => {
  test('lista las activas y las de baja, y la búsqueda filtra por nombre', async ({ page }) => {
    const calls = await setup(page);

    const rows = page.locator('main li');
    await expect(rows).toHaveCount(2);
    await expect(rows.nth(0)).toContainText('Cejas');
    await expect(rows.nth(0)).toContainText('Todo para cejas');
    expect(calls.lists.at(-1)!.searchParams.get('isActive')).toBe('true');

    await page.getByRole('searchbox').fill('pest');
    await expect(rows).toHaveCount(1);
    await expect(rows.nth(0)).toContainText('Pestañas');
    await page.getByRole('searchbox').fill('');

    await page.getByLabel('Estado').click();
    await page.getByRole('option', { name: 'De baja' }).click();
    await expect(rows).toHaveCount(1);
    await expect(rows.nth(0)).toContainText('Antigua');
    await expect.poll(() => calls.lists.at(-1)!.searchParams.get('isActive')).toBe('false');
  });

  test('crea una categoría y valida antes de enviar', async ({ page }) => {
    const calls = await setup(page);

    await page.getByRole('button', { name: 'Nueva', exact: true }).click();
    const dialog = page.getByRole('dialog', { name: 'Nueva categoría' });
    await dialog.getByRole('button', { name: 'Guardar' }).click();
    await expect(dialog.getByText('El nombre es obligatorio.')).toBeVisible();
    expect(calls.bodies.create).toBeUndefined();

    await dialog.getByLabel('Nombre').fill('Laminados');
    await dialog.getByLabel(/Descripción/).fill('Laminado de cejas');
    await dialog.getByLabel('Orden').fill('4');
    await dialog.getByRole('button', { name: 'Guardar' }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect(page.locator('main li')).toHaveCount(3);
    expect(calls.bodies.create![0]).toEqual({
      name: 'Laminados',
      description: 'Laminado de cejas',
      color: null,
      displayOrder: 4,
    });
  });

  test('edita una categoría con su color', async ({ page }) => {
    const calls = await setup(page);

    await page.getByRole('button', { name: 'Editar Cejas' }).click();
    const dialog = page.getByRole('dialog', { name: 'Editar categoría' });
    await expect(dialog.getByLabel('Nombre')).toHaveValue('Cejas');
    await expect(dialog.getByLabel(/Color/)).toHaveValue('#ff00aa');
    await dialog.getByLabel('Nombre').fill('Cejas y frente');
    await dialog.getByRole('button', { name: 'Quitar color' }).click();
    await dialog.getByRole('button', { name: 'Guardar' }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    expect(calls.bodies.update![0]).toEqual({
      name: 'Cejas y frente',
      description: 'Todo para cejas',
      color: null,
      displayOrder: 0,
    });
    expect(calls.paths).toContain('PUT /api/v1/services/categories/1');
  });

  test('el error de validación de la API sale en su campo', async ({ page }) => {
    await setup(page);

    await page.getByRole('button', { name: 'Nueva', exact: true }).click();
    const dialog = page.getByRole('dialog', { name: 'Nueva categoría' });
    await dialog.getByLabel('Nombre').fill('Rechazada');
    await dialog.getByRole('button', { name: 'Guardar' }).click();
    await expect(dialog.getByText('Ya existe una categoría con ese nombre.')).toBeVisible();
    await expect(dialog.getByLabel('Nombre')).toHaveAttribute('aria-invalid', 'true');
  });

  test('la baja pide confirmación y la reactivación vuelve a activarla', async ({ page }) => {
    const calls = await setup(page);

    await page.getByRole('button', { name: 'Eliminar Pestañas' }).click();
    const confirm = page.getByRole('dialog', { name: 'Dar de baja la categoría' });
    await expect(confirm).toContainText('Los servicios que la usan la conservan');
    expect(calls.paths).toEqual([]);
    await confirm.getByRole('button', { name: 'Dar de baja' }).click();
    await expect(page.locator('main li')).toHaveCount(1);
    expect(calls.paths).toEqual(['DELETE /api/v1/services/categories/2']);

    await page.getByLabel('Estado').click();
    await page.getByRole('option', { name: 'De baja' }).click();
    await expect(page.locator('main li')).toHaveCount(2);
    await expect(page.getByRole('button', { name: 'Eliminar Antigua' })).toHaveCount(0);
    await page.getByRole('button', { name: 'Editar Antigua' }).click();
    await page.getByRole('dialog').getByRole('button', { name: 'Reactivar' }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    expect(calls.paths).toContain('POST /api/v1/services/categories/3/reactivate');
    await expect(page.locator('main li')).toHaveCount(1);
  });

  test('un 403 se muestra como aviso', async ({ page }) => {
    await setup(page, { forbidDelete: true });

    await page.getByRole('button', { name: 'Eliminar Cejas' }).click();
    await page
      .getByRole('dialog', { name: 'Dar de baja la categoría' })
      .getByRole('button', { name: 'Dar de baja' })
      .click();
    await expect(page.locator('[data-type="error"]')).toContainText('No tienes permiso para esto.');
  });

  test('la lista y el formulario cumplen WCAG 2.1 AA', async ({ page }) => {
    await setup(page);
    const axe = () =>
      new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
        .disableRules(['color-contrast'])
        .analyze();

    expect((await axe()).violations).toEqual([]);
    await page.getByRole('button', { name: 'Editar Cejas' }).click();
    await expect(page.getByRole('dialog', { name: 'Editar categoría' })).toBeVisible();
    expect((await axe()).violations).toEqual([]);
  });
});
