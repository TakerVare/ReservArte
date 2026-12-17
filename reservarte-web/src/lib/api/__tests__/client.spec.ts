import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AxiosError, type AxiosAdapter, type InternalAxiosRequestConfig } from 'axios';
import apiClient from '../client';
import { getAccessToken, setAccessToken, setSessionRefresher } from '../accessToken';

/**
 * Interceptores de `client.ts`: Bearer en cada petición (el access token vive solo en memoria,
 * `accessToken.ts`, H-64) y fin de sesión ante un 401 de un endpoint protegido o un 403 con código
 * de fin de sesión. La red se sustituye por un adaptador de Axios, así que se prueba el cliente
 * real. Un 401 de un endpoint protegido renueva antes el token una sola vez, con el refresher que
 * registra main.ts, y repite la petición (`1an3cktg5zj`). Tests de aceptación escritos por Claude
 * (H-69, `1an3cktg5zh` y `1an3cktg5zj`): no se modifican.
 */

let lastRequest: InternalAxiosRequestConfig | undefined;
let requests: InternalAxiosRequestConfig[] = [];
const originalAdapter = apiClient.defaults.adapter;

/** Adaptador que registra la petición y responde con el status y cuerpo dados. */
function respondWith(status: number, data: unknown = null): AxiosAdapter {
  return async (config) => {
    lastRequest = config;
    requests.push(config);
    const response = { status, statusText: '', headers: {}, config, data };
    if (status >= 400) {
      throw new AxiosError('HTTP ' + status, undefined, config, null, response);
    }
    return response;
  };
}

/** Deja correr las promesas pendientes (un fin de sesión asíncrono se notaría aquí). */
const settle = () => new Promise((resolve) => setTimeout(resolve, 20));

function errorEnvelope(code: string) {
  return { success: false, data: null, error: { code, message: code }, meta: {} };
}

let location: { href: string };

beforeEach(() => {
  localStorage.clear();
  setAccessToken(null);
  setSessionRefresher(null);
  lastRequest = undefined;
  requests = [];
  location = { href: 'http://localhost:3000/app' };
  vi.spyOn(window, 'location', 'get').mockReturnValue(location as unknown as Location);
});

afterEach(async () => {
  // Un fin de sesión pendiente no debe salir a la red real con el adaptador original.
  await settle();
  apiClient.defaults.adapter = originalAdapter;
});

describe('petición', () => {
  it('adjunta el token Bearer si hay sesión', async () => {
    setAccessToken('jwt-123');
    apiClient.defaults.adapter = respondWith(200);

    await apiClient.get('/api/v1/account/me');

    expect(lastRequest?.headers.Authorization).toBe('Bearer jwt-123');
  });

  it('no lee el token de localStorage', async () => {
    localStorage.setItem('authToken', 'jwt-antiguo');
    apiClient.defaults.adapter = respondWith(200);

    await apiClient.get('/api/v1/services');

    expect(lastRequest?.headers.Authorization).toBeUndefined();
  });

  it('no manda Authorization sin sesión', async () => {
    apiClient.defaults.adapter = respondWith(200);

    await apiClient.get('/api/v1/services');

    expect(lastRequest?.headers.Authorization).toBeUndefined();
  });

  it('usa rutas relativas: no hay baseURL (RA-869f6r69b)', async () => {
    apiClient.defaults.adapter = respondWith(200);

    await apiClient.get('/api/v1/services');

    expect(lastRequest?.baseURL).toBeUndefined();
    expect(lastRequest?.url).toBe('/api/v1/services');
  });
});

describe('fin de sesión', () => {
  it('un 401 de un endpoint protegido borra el token, revoca la cookie y vuelve a /login', async () => {
    setAccessToken('jwt-123');
    apiClient.defaults.adapter = respondWith(401, errorEnvelope('GEN_UNAUTHORIZED'));

    await expect(apiClient.get('/api/v1/account/me')).rejects.toBeInstanceOf(AxiosError);

    expect(getAccessToken()).toBeNull();
    await vi.waitFor(() => expect(location.href).toBe('/login'));
    const logout = requests.find((r) => r.url === '/api/v1/auth/logout');
    expect(logout?.method).toBe('post');
    expect(logout?.headers['X-Requested-With']).toBe('ReservArte');
  });

  it('va a /login después de cerrar la sesión en la API, no antes', async () => {
    setAccessToken('jwt-123');
    let finishLogout!: () => void;
    apiClient.defaults.adapter = async (config) => {
      requests.push(config);
      if (config.url === '/api/v1/auth/logout') {
        await new Promise<void>((resolve) => (finishLogout = resolve));
        return { status: 200, statusText: '', headers: {}, config, data: null };
      }
      throw new AxiosError('HTTP 401', undefined, config, null, {
        status: 401,
        statusText: '',
        headers: {},
        config,
        data: errorEnvelope('GEN_UNAUTHORIZED'),
      });
    };

    await expect(apiClient.get('/api/v1/employees')).rejects.toBeInstanceOf(AxiosError);
    await vi.waitFor(() => expect(requests.map((r) => r.url)).toContain('/api/v1/auth/logout'));

    expect(location.href).toBe('http://localhost:3000/app');
    finishLogout();
    await vi.waitFor(() => expect(location.href).toBe('/login'));
  });

  it.each([
    '/api/v1/auth/login',
    '/api/v1/auth/mfa/verify',
    '/api/v1/auth/refresh-token',
    '/api/v1/auth/logout',
    '/api/v1/auth/set-password',
    '/api/v1/auth/reset-password',
  ])('un 401 de %s es un resultado de negocio: no cierra la sesión', async (url) => {
    setAccessToken('jwt-123');
    apiClient.defaults.adapter = respondWith(401, errorEnvelope('AUTH_INVALID_CREDENTIALS'));

    await expect(apiClient.post(url, {})).rejects.toBeInstanceOf(AxiosError);

    await settle();
    expect(getAccessToken()).toBe('jwt-123');
    expect(location.href).toBe('http://localhost:3000/app');
    expect(requests).toHaveLength(1);
  });

  it('un 403 ORG_TENANT_MISMATCH cierra la sesión una sola vez, aunque el logout responda igual', async () => {
    setAccessToken('jwt-123');
    apiClient.defaults.adapter = respondWith(403, errorEnvelope('ORG_TENANT_MISMATCH'));

    await expect(apiClient.get('/api/v1/employees')).rejects.toBeInstanceOf(AxiosError);

    expect(getAccessToken()).toBeNull();
    await vi.waitFor(() => expect(location.href).toBe('/login'));
    await settle();
    expect(requests.map((r) => r.url)).toEqual(['/api/v1/employees', '/api/v1/auth/logout']);
  });

  it.each([
    ['GEN_FORBIDDEN', errorEnvelope('GEN_FORBIDDEN')],
    ['CUST_BLOCKED', errorEnvelope('CUST_BLOCKED')],
    ['sin cuerpo', null],
  ])('un 403 %s solo deniega la operación: no cierra la sesión', async (_, body) => {
    setAccessToken('jwt-123');
    apiClient.defaults.adapter = respondWith(403, body);

    await expect(apiClient.get('/api/v1/employees')).rejects.toBeInstanceOf(AxiosError);

    await settle();
    expect(getAccessToken()).toBe('jwt-123');
    expect(location.href).toBe('http://localhost:3000/app');
    expect(requests).toHaveLength(1);
  });

  it('otros errores (500, error de red) no cierran la sesión', async () => {
    setAccessToken('jwt-123');
    apiClient.defaults.adapter = respondWith(500, errorEnvelope('GEN_INTERNAL_ERROR'));
    await expect(apiClient.get('/api/v1/employees')).rejects.toBeInstanceOf(AxiosError);

    apiClient.defaults.adapter = async (config) => {
      throw new AxiosError('Network Error', AxiosError.ERR_NETWORK, config);
    };
    await expect(apiClient.get('/api/v1/employees')).rejects.toBeInstanceOf(AxiosError);

    await settle();
    expect(getAccessToken()).toBe('jwt-123');
    expect(location.href).toBe('http://localhost:3000/app');
    expect(requests).toHaveLength(1);
  });
});

describe('renovación del token al recibir un 401 (1an3cktg5zj)', () => {
  /**
   * Copia de cada llamada en el momento de hacerla: Axios repite la petición con el mismo objeto
   * `config`, así que la referencia mostraría la cabecera final en las dos.
   */
  let calls: { url?: string; auth?: unknown }[] = [];
  beforeEach(() => {
    calls = [];
  });

  /**
   * API falsa: el endpoint protegido responde 401 con el token caducado y 200 con el nuevo; el
   * logout, 200. Guarda todas las peticiones.
   */
  function api(validToken = 'jwt-nuevo'): AxiosAdapter {
    return async (config) => {
      requests.push(config);
      calls.push({ url: config.url, auth: config.headers.Authorization });
      const ok = (data: unknown) => ({ status: 200, statusText: '', headers: {}, config, data });
      if (config.url === '/api/v1/auth/logout') {
        return ok(null);
      }
      if (config.headers.Authorization === `Bearer ${validToken}`) {
        return ok({ success: true, data: { url: config.url }, error: null, meta: {} });
      }
      throw new AxiosError('HTTP 401', undefined, config, null, {
        status: 401,
        statusText: '',
        headers: {},
        config,
        data: errorEnvelope('GEN_UNAUTHORIZED'),
      });
    };
  }

  const protectedCalls = () => calls.filter((c) => c.url !== '/api/v1/auth/logout');

  it('renueva una vez y repite la petición con el token nuevo', async () => {
    setAccessToken('jwt-viejo');
    const refresher = vi.fn(async () => 'jwt-nuevo');
    setSessionRefresher(refresher);
    apiClient.defaults.adapter = api();

    const response = await apiClient.get('/api/v1/appointments');

    expect(response.status).toBe(200);
    expect(refresher).toHaveBeenCalledTimes(1);
    expect(protectedCalls().map((c) => c.auth)).toEqual(['Bearer jwt-viejo', 'Bearer jwt-nuevo']);
    await settle();
    expect(location.href).toBe('http://localhost:3000/app');
    expect(requests.map((r) => r.url)).not.toContain('/api/v1/auth/logout');
  });

  it('tres 401 a la vez comparten una sola renovación y se repiten las tres', async () => {
    setAccessToken('jwt-viejo');
    let finish!: (token: string) => void;
    const refresher = vi.fn(() => new Promise<string | null>((resolve) => (finish = resolve)));
    setSessionRefresher(refresher);
    apiClient.defaults.adapter = api();

    const calls = Promise.all([
      apiClient.get('/api/v1/appointments'),
      apiClient.get('/api/v1/services'),
      apiClient.get('/api/v1/employees'),
    ]);
    await vi.waitFor(() => expect(refresher).toHaveBeenCalledTimes(1));
    finish('jwt-nuevo');
    const responses = await calls;

    expect(responses.map((r) => r.status)).toEqual([200, 200, 200]);
    expect(refresher).toHaveBeenCalledTimes(1);
    expect(protectedCalls().filter((c) => c.auth === 'Bearer jwt-viejo')).toHaveLength(3);
    const retried = protectedCalls().filter((c) => c.auth === 'Bearer jwt-nuevo');
    expect(retried.map((c) => c.url).sort()).toEqual([
      '/api/v1/appointments',
      '/api/v1/employees',
      '/api/v1/services',
    ]);
  });

  it('una petición con el token viejo que vuelve tras renovar se repite sin otra renovación', async () => {
    // Sale con jwt-viejo; mientras va y viene, otra petición renueva a jwt-nuevo.
    setAccessToken('jwt-viejo');
    const refresher = vi.fn(async () => 'jwt-otro');
    setSessionRefresher(refresher);
    const backend = api();
    apiClient.defaults.adapter = async (config) => {
      if (config.headers.Authorization === 'Bearer jwt-viejo') {
        setAccessToken('jwt-nuevo');
      }
      return backend(config);
    };

    const response = await apiClient.get('/api/v1/appointments');

    expect(response.status).toBe(200);
    expect(refresher).not.toHaveBeenCalled();
    expect(protectedCalls().map((c) => c.auth)).toEqual(['Bearer jwt-viejo', 'Bearer jwt-nuevo']);
  });

  it('una renovación posterior vuelve a llamar al refresher', async () => {
    setAccessToken('jwt-viejo');
    const refresher = vi.fn(async () => 'jwt-nuevo');
    setSessionRefresher(refresher);
    apiClient.defaults.adapter = api();
    await apiClient.get('/api/v1/appointments');

    apiClient.defaults.adapter = api('jwt-otro');
    refresher.mockImplementation(async () => 'jwt-otro');
    await apiClient.get('/api/v1/appointments');

    expect(refresher).toHaveBeenCalledTimes(2);
  });

  it.each([
    ['devuelve null', () => Promise.resolve(null)],
    ['falla', () => Promise.reject(new Error('AUTH_REFRESH_INVALID'))],
  ])('si la renovación %s, fin de sesión sin repetir la petición', async (_, outcome) => {
    setAccessToken('jwt-viejo');
    setSessionRefresher(vi.fn(outcome));
    apiClient.defaults.adapter = api();

    await expect(apiClient.get('/api/v1/appointments')).rejects.toBeInstanceOf(AxiosError);

    expect(protectedCalls()).toHaveLength(1);
    expect(getAccessToken()).toBeNull();
    await vi.waitFor(() => expect(location.href).toBe('/login'));
    expect(requests.map((r) => r.url)).toContain('/api/v1/auth/logout');
  });

  it('un 401 de la petición repetida no vuelve a renovar: fin de sesión', async () => {
    setAccessToken('jwt-viejo');
    const refresher = vi.fn(async () => 'jwt-que-tampoco-vale');
    setSessionRefresher(refresher);
    apiClient.defaults.adapter = api();

    await expect(apiClient.get('/api/v1/appointments')).rejects.toBeInstanceOf(AxiosError);

    expect(refresher).toHaveBeenCalledTimes(1);
    expect(protectedCalls()).toHaveLength(2);
    await vi.waitFor(() => expect(location.href).toBe('/login'));
  });

  it('sin refresher registrado, un 401 es fin de sesión', async () => {
    setAccessToken('jwt-viejo');
    apiClient.defaults.adapter = api();

    await expect(apiClient.get('/api/v1/appointments')).rejects.toBeInstanceOf(AxiosError);

    expect(protectedCalls()).toHaveLength(1);
    await vi.waitFor(() => expect(location.href).toBe('/login'));
  });

  it.each([
    ['un 401 de login', 401, '/api/v1/auth/login', 'AUTH_INVALID_CREDENTIALS'],
    ['un 403 ORG_TENANT_MISMATCH', 403, '/api/v1/employees', 'ORG_TENANT_MISMATCH'],
    ['un 403 GEN_FORBIDDEN', 403, '/api/v1/employees', 'GEN_FORBIDDEN'],
  ])('%s no renueva el token', async (_, status, url, code) => {
    setAccessToken('jwt-viejo');
    const refresher = vi.fn(async () => 'jwt-nuevo');
    setSessionRefresher(refresher);
    apiClient.defaults.adapter = respondWith(status, errorEnvelope(code));

    await expect(apiClient.post(url, {})).rejects.toBeInstanceOf(AxiosError);

    await settle();
    expect(refresher).not.toHaveBeenCalled();
  });
});
