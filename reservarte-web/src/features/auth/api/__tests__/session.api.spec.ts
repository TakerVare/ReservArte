import { afterEach, describe, expect, it } from 'vitest';
import apiClient from '@lib/api/client';
import { AuthApiError, CSRF_HEADER, logout, refreshSession } from '../auth.api';
import type { AuthUser } from '@stores/authStore';

const originalAdapter = apiClient.defaults.adapter;

afterEach(() => {
  apiClient.defaults.adapter = originalAdapter;
});

describe('session API (refresh/logout por cookie)', () => {
  const mockUser: AuthUser = {
    id: 1,
    email: 'guillermo@example.com',
    firstName: 'Guillermo',
    lastName: 'More',
    rol: 'Admin',
  };

  it('CSRF_HEADER fija la cabecera anti-CSRF de la sesión por cookie', () => {
    expect(CSRF_HEADER).toEqual({ 'X-Requested-With': 'ReservArte' });
  });

  it('refreshSession hace POST /api/v1/auth/refresh-token sin cuerpo, con la cabecera y con withCredentials', async () => {
    const seen: {
      method?: string;
      url?: string;
      data?: unknown;
      header?: unknown;
      withCredentials?: boolean;
    }[] = [];
    apiClient.defaults.adapter = async (config) => {
      seen.push({
        method: config.method,
        url: config.url,
        data: config.data,
        header: config.headers['X-Requested-With'],
        withCredentials: config.withCredentials,
      });
      return {
        status: 200,
        statusText: '',
        headers: {},
        config,
        data: {
          success: true,
          data: { accessToken: 'token-nuevo', user: mockUser },
          error: null,
          meta: {},
        },
      };
    };

    const result = await refreshSession();

    expect(result).toEqual({ accessToken: 'token-nuevo', user: mockUser });
    expect(seen[0]).toEqual({
      method: 'post',
      url: '/api/v1/auth/refresh-token',
      data: undefined,
      header: 'ReservArte',
      withCredentials: true,
    });
  });

  it('logout hace POST /api/v1/auth/logout con la cabecera y resuelve sin datos', async () => {
    const seen: {
      method?: string;
      url?: string;
      header?: unknown;
    }[] = [];
    apiClient.defaults.adapter = async (config) => {
      seen.push({
        method: config.method,
        url: config.url,
        header: config.headers['X-Requested-With'],
      });
      return {
        status: 200,
        statusText: '',
        headers: {},
        config,
        data: { success: true, data: null, error: null, meta: {} },
      };
    };

    const result = await logout();

    expect(result).toBeUndefined();
    expect(seen[0]).toEqual({
      method: 'post',
      url: '/api/v1/auth/logout',
      header: 'ReservArte',
    });
  });

  it('refreshSession rechaza con AuthApiError si el refresh responde 401', async () => {
    apiClient.defaults.adapter = async (config) => {
      return {
        status: 401,
        statusText: '',
        headers: {},
        config,
        data: {
          success: false,
          data: null,
          error: {
            code: 'AUTH_REFRESH_INVALID',
            message: 'El refresh token no es válido.',
            details: undefined,
          },
          meta: {},
        },
      };
    };

    const promise = refreshSession();
    await expect(promise).rejects.toBeInstanceOf(AuthApiError);
    await expect(promise).rejects.toMatchObject({ code: 'AUTH_REFRESH_INVALID' });
  });
});
