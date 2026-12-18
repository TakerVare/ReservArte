import { beforeEach, describe, expect, it, vi } from 'vitest';
import { createPinia, setActivePinia } from 'pinia';
import { setAccessToken } from '@lib/api/accessToken';
import { router } from '@/router';
import { useAuthStore } from '@stores/authStore';
import { useUiStore } from '@stores/uiStore';
import type { UserRole } from '@features/auth/types/auth.types';

vi.mock('@features/auth/api/auth.api', () => ({
  refreshSession: vi.fn().mockRejectedValue(new Error('AUTH_REFRESH_INVALID')),
  logout: vi.fn().mockResolvedValue(undefined),
}));

/**
 * Guard por rol (`1an3cktg5zm`): meta `requiresRole` en las rutas de gestión y en el listado de
 * citas del personal; sin el rol, a Mis citas con un aviso. Es UX: la seguridad está en la API.
 * Tests de aceptación escritos por Claude (H-69): no se modifican.
 */

const MANAGEMENT = ['Admin', 'Manager'];
const STAFF = ['Admin', 'Employee', 'Manager'];

function signIn(rol: UserRole | null) {
  const auth = useAuthStore();
  auth.login({
    user: rol ? { id: 1, email: 'a@b.com', firstName: 'Ana', lastName: 'López', rol } : null,
    accessToken: 'jwt',
  });
}

beforeEach(async () => {
  setAccessToken(null);
  setActivePinia(createPinia());
  await router.replace('/contacto');
});

describe('meta requiresRole', () => {
  it.each([
    ['employees', MANAGEMENT],
    ['employee-new', MANAGEMENT],
    ['employee-detail', MANAGEMENT],
    ['customers', STAFF],
    ['customer-new', MANAGEMENT],
    ['customer-detail', STAFF],
    ['service-new', MANAGEMENT],
    ['service-detail', MANAGEMENT],
    ['payments', MANAGEMENT],
    ['reminders', MANAGEMENT],
    ['settings', MANAGEMENT],
    ['appointments', STAFF],
  ])('%s exige %j', (name, roles) => {
    const route = router.getRoutes().find((r) => r.name === name);
    expect(route?.meta.requiresAuth).toBe(true);
    expect([...(route?.meta.requiresRole ?? [])].sort()).toEqual(roles);
  });

  it.each(['services', 'my-appointments', 'booking', 'account', 'account-profile', 'contact'])(
    '%s queda para cualquier sesión',
    (name) => {
      const route = router.getRoutes().find((r) => r.name === name);
      expect(route).toBeDefined();
      expect(route?.meta.requiresRole).toBeUndefined();
    }
  );
});

describe('guard por rol', () => {
  it.each(['/empleados', '/clientes/3', '/servicios/nuevo', '/configuracion', '/citas'])(
    'una clienta en %s acaba en Mis citas con un aviso',
    async (path) => {
      signIn('Customer');

      await router.push(path);

      expect(router.currentRoute.value.name).toBe('my-appointments');
      const toasts = useUiStore().toasts;
      expect(toasts).toHaveLength(1);
      expect(toasts[0].message).toBe('No tienes acceso a esa pantalla.');
    }
  );

  it.each([
    '/empleados',
    '/clientes/nuevo',
    '/servicios/4',
    '/pagos',
    '/recordatorios',
    '/configuracion',
    '/citas',
  ])('un Admin entra en %s', async (path) => {
    signIn('Admin');

    await router.push(path);

    expect(router.currentRoute.value.path).toBe(path);
    expect(useUiStore().toasts).toHaveLength(0);
  });

  it('un Manager entra en gestión', async () => {
    signIn('Manager');

    await router.push('/empleados/5');

    expect(router.currentRoute.value.path).toBe('/empleados/5');
  });

  it('un Employee entra en /citas pero no en /configuracion', async () => {
    signIn('Employee');

    await router.push('/citas');
    expect(router.currentRoute.value.path).toBe('/citas');

    await router.push('/configuracion');
    expect(router.currentRoute.value.name).toBe('my-appointments');
    expect(useUiStore().toasts).toHaveLength(1);
  });

  it('un Employee lee clientes y su ficha, pero no da de alta (la API le permite leer)', async () => {
    signIn('Employee');

    await router.push('/clientes');
    expect(router.currentRoute.value.path).toBe('/clientes');
    await router.push('/clientes/3');
    expect(router.currentRoute.value.path).toBe('/clientes/3');
    expect(useUiStore().toasts).toHaveLength(0);

    await router.push('/clientes/nuevo');
    expect(router.currentRoute.value.name).toBe('my-appointments');
    expect(useUiStore().toasts).toHaveLength(1);
  });

  it('cualquier sesión entra en el catálogo de servicios y en Mis citas', async () => {
    signIn('Customer');

    await router.push('/servicios');
    expect(router.currentRoute.value.path).toBe('/servicios');
    await router.push('/mis-citas');
    expect(router.currentRoute.value.path).toBe('/mis-citas');
    expect(useUiStore().toasts).toHaveLength(0);
  });

  it('sin usuario cargado no hay acceso a gestión', async () => {
    signIn(null);

    await router.push('/empleados');

    expect(router.currentRoute.value.name).toBe('my-appointments');
  });

  it('sin sesión, requiresAuth manda a login antes que el rol', async () => {
    await router.push('/empleados');

    expect(router.currentRoute.value.name).toBe('login');
    expect(router.currentRoute.value.query.redirect).toBe('/empleados');
    expect(useUiStore().toasts).toHaveLength(0);
  });
});
