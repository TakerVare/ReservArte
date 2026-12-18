import { beforeEach, describe, expect, it, vi } from 'vitest';
import { createPinia, setActivePinia } from 'pinia';
import { getAccessToken, setAccessToken } from '@lib/api/accessToken';
import { router as appRouter } from '@/router';
import { useAuthStore, type AuthUser } from '../authStore';

vi.mock('@features/auth/api/auth.api', () => ({
  refreshSession: vi.fn(),
  logout: vi.fn(),
}));

import { logout as logoutApi, refreshSession } from '@features/auth/api/auth.api';

/**
 * Store de sesión (H-64, `1an3cktg5zh`). El access token vive solo en memoria (`accessToken.ts`,
 * que lee el interceptor de client.ts); nada de la sesión va a localStorage. Al cargar, la sesión
 * se recupera con la cookie del refresh token (`restoreSession`, una vez), y el router la espera
 * antes de evaluar `requiresAuth`. `refreshAccessToken` renueva el token al recibir un 401
 * (`1an3cktg5zj`). Tests de aceptación escritos por Claude (H-69): no se modifican.
 */

const user: AuthUser = {
  id: 7,
  email: 'ana@reservarte.com',
  firstName: 'Ana',
  lastName: 'López',
  rol: 'Employee',
};

const refreshMock = vi.mocked(refreshSession);
const logoutMock = vi.mocked(logoutApi);

beforeEach(() => {
  localStorage.clear();
  setAccessToken(null);
  refreshMock.mockReset();
  logoutMock.mockReset();
  logoutMock.mockResolvedValue();
  setActivePinia(createPinia());
});

describe('authStore', () => {
  it('arranca sin sesión', () => {
    const store = useAuthStore();

    expect(store.isAuthenticated).toBe(false);
    expect(store.accessToken).toBeNull();
    expect(getAccessToken()).toBeNull();
  });

  it('un token antiguo en localStorage no abre sesión', () => {
    localStorage.setItem('authToken', 'jwt-guardado');

    const store = useAuthStore();

    expect(store.isAuthenticated).toBe(false);
    expect(store.accessToken).toBeNull();
    expect(getAccessToken()).toBeNull();
  });

  it('login deja el access token en memoria para el interceptor y nada en localStorage', () => {
    const store = useAuthStore();

    store.login({ user, accessToken: 'jwt-1' });

    expect(store.isAuthenticated).toBe(true);
    expect(store.user).toEqual(user);
    expect(store.accessToken).toBe('jwt-1');
    expect(getAccessToken()).toBe('jwt-1');
    expect(localStorage.length).toBe(0);
  });

  it('el store no guarda el refresh token: va en la cookie httpOnly (1an3cktg5zk)', () => {
    const store = useAuthStore();

    store.login({ user, accessToken: 'jwt-1' });

    expect(Object.keys(store.$state)).not.toContain('refreshToken');
    expect(JSON.stringify(store.$state)).not.toMatch(/refresh/i);
  });

  it('login con 2FA pendiente deja el ticket y no autentica ni guarda nada', () => {
    const store = useAuthStore();

    store.login({ mfaRequired: true, mfaTicket: 'ticket-1', accessToken: 'no-debe-guardarse' });

    expect(store.isAuthenticated).toBe(false);
    expect(store.mfaRequired).toBe(true);
    expect(store.mfaTicket).toBe('ticket-1');
    expect(store.accessToken).toBeNull();
    expect(getAccessToken()).toBeNull();
    expect(localStorage.length).toBe(0);
  });

  it('setMfaVerified completa la sesión pendiente y descarta el ticket', () => {
    const store = useAuthStore();
    store.login({ mfaRequired: true, mfaTicket: 'ticket-1' });

    store.setMfaVerified({ user, accessToken: 'jwt-2' });

    expect(store.isAuthenticated).toBe(true);
    expect(store.mfaRequired).toBe(false);
    expect(store.mfaTicket).toBeNull();
    expect(getAccessToken()).toBe('jwt-2');
    expect(localStorage.length).toBe(0);
  });
});

describe('restoreSession', () => {
  it('con la cookie válida recupera el token y el usuario', async () => {
    refreshMock.mockResolvedValue({ accessToken: 'jwt-recuperado', user });
    const store = useAuthStore();

    await store.restoreSession();

    expect(store.isAuthenticated).toBe(true);
    expect(store.user).toEqual(user);
    expect(store.accessToken).toBe('jwt-recuperado');
    expect(getAccessToken()).toBe('jwt-recuperado');
    expect(localStorage.length).toBe(0);
  });

  it('borra el token antiguo de localStorage', async () => {
    localStorage.setItem('authToken', 'jwt-antiguo');
    refreshMock.mockResolvedValue({ accessToken: 'jwt-recuperado', user });

    await useAuthStore().restoreSession();

    expect(localStorage.getItem('authToken')).toBeNull();
  });

  it('se hace una sola vez aunque se pida varias', async () => {
    refreshMock.mockResolvedValue({ accessToken: 'jwt-recuperado', user });
    const store = useAuthStore();

    await Promise.all([store.restoreSession(), store.restoreSession()]);
    await store.restoreSession();

    expect(refreshMock).toHaveBeenCalledTimes(1);
  });

  it.each([
    ['un 401 (sin cookie o caducada)', () => Promise.reject(new Error('AUTH_REFRESH_INVALID'))],
    ['un error de red', () => Promise.reject(new TypeError('Network Error'))],
    [
      'una respuesta sin token',
      () => Promise.resolve({ accessToken: undefined as unknown as string, user: null }),
    ],
  ])('con %s deja la sesión vacía sin error', async (_, outcome) => {
    refreshMock.mockImplementation(outcome);
    const store = useAuthStore();

    await expect(store.restoreSession()).resolves.toBeUndefined();

    expect(store.isAuthenticated).toBe(false);
    expect(store.user).toBeNull();
    expect(getAccessToken()).toBeNull();
  });
});

describe('refreshAccessToken (1an3cktg5zj)', () => {
  it('con la cookie válida devuelve el token nuevo y actualiza la sesión', async () => {
    refreshMock.mockResolvedValue({ accessToken: 'jwt-nuevo', user });
    const store = useAuthStore();
    store.login({ user, accessToken: 'jwt-viejo' });

    await expect(store.refreshAccessToken()).resolves.toBe('jwt-nuevo');

    expect(store.accessToken).toBe('jwt-nuevo');
    expect(getAccessToken()).toBe('jwt-nuevo');
    expect(store.isAuthenticated).toBe(true);
    expect(localStorage.length).toBe(0);
  });

  it('si la respuesta no trae usuario, conserva el cargado', async () => {
    refreshMock.mockResolvedValue({ accessToken: 'jwt-nuevo', user: null });
    const store = useAuthStore();
    store.login({ user, accessToken: 'jwt-viejo' });

    await store.refreshAccessToken();

    expect(store.user).toEqual(user);
  });

  it.each([
    ['un 401', () => Promise.reject(new Error('AUTH_REFRESH_INVALID'))],
    [
      'una respuesta sin token',
      () => Promise.resolve({ accessToken: undefined as unknown as string, user: null }),
    ],
  ])('con %s devuelve null sin lanzar', async (_, outcome) => {
    refreshMock.mockImplementation(outcome);
    const store = useAuthStore();
    store.login({ user, accessToken: 'jwt-viejo' });

    await expect(store.refreshAccessToken()).resolves.toBeNull();

    expect(getAccessToken()).toBe('jwt-viejo');
  });
});

describe('logout', () => {
  it('cierra la sesión en la API y limpia el estado', async () => {
    const store = useAuthStore();
    store.login({ user, accessToken: 'jwt-1' });

    await store.logout();

    expect(logoutMock).toHaveBeenCalledTimes(1);
    expect(store.$state).toMatchObject({
      user: null,
      accessToken: null,
      isAuthenticated: false,
      mfaRequired: false,
      mfaTicket: null,
    });
    expect(getAccessToken()).toBeNull();
  });

  it('limpia la sesión aunque la API falle', async () => {
    logoutMock.mockRejectedValue(new Error('NETWORK_ERROR'));
    const store = useAuthStore();
    store.login({ user, accessToken: 'jwt-1' });

    await expect(store.logout()).resolves.toBeUndefined();

    expect(store.isAuthenticated).toBe(false);
    expect(getAccessToken()).toBeNull();
  });

  it('limpia la sesión al momento, sin esperar a la API', () => {
    logoutMock.mockReturnValue(new Promise(() => {}));
    const store = useAuthStore();
    store.login({ user, accessToken: 'jwt-1' });

    void store.logout();

    expect(store.isAuthenticated).toBe(false);
    expect(getAccessToken()).toBeNull();
  });
});

describe('currentUserId (RA-869fajbw0)', () => {
  const encode = (value: object) => btoa(JSON.stringify(value)).replace(/=+$/, '');
  const jwt = (sub: string) => `${encode({ alg: 'HS256' })}.${encode({ sub })}.firma`;

  it('es el id del usuario cargado', () => {
    const store = useAuthStore();
    store.login({ user, accessToken: jwt('99') });
    expect(store.currentUserId).toBe(7);
  });

  it('sin usuario, sale del sub del token en memoria', () => {
    const store = useAuthStore();
    store.login({ user: null, accessToken: jwt('42') });
    expect(store.currentUserId).toBe(42);
  });

  it('sin sesión es null', () => {
    expect(useAuthStore().currentUserId).toBeNull();
  });
});

describe('guard del router', () => {
  // El router real de la app, con su guard. Cada test parte de una ruta pública.
  beforeEach(async () => {
    refreshMock.mockRejectedValue(new Error('AUTH_REFRESH_INVALID'));
    await appRouter.replace('/contacto');
    refreshMock.mockReset();
    setActivePinia(createPinia());
  });

  it('espera a recuperar la sesión antes de evaluar requiresAuth', async () => {
    let resolve!: (value: { accessToken: string; user: AuthUser }) => void;
    refreshMock.mockReturnValue(new Promise((r) => (resolve = r)));

    const navigation = appRouter.push('/cuenta');
    resolve({ accessToken: 'jwt-recuperado', user });
    await navigation;

    expect(appRouter.currentRoute.value.path).toBe('/cuenta');
    expect(refreshMock).toHaveBeenCalledTimes(1);
  });

  it('sin sesión recuperable manda a /login con el destino', async () => {
    refreshMock.mockRejectedValue(new Error('AUTH_REFRESH_INVALID'));

    await appRouter.push('/cuenta/datos');

    expect(appRouter.currentRoute.value.name).toBe('login');
    expect(appRouter.currentRoute.value.query.redirect).toBe('/cuenta/datos');
  });

  it('no repite el refresh en cada navegación', async () => {
    refreshMock.mockResolvedValue({ accessToken: 'jwt-recuperado', user });

    await appRouter.push('/cuenta');
    await appRouter.push('/cuenta/datos');

    expect(refreshMock).toHaveBeenCalledTimes(1);
  });
});
