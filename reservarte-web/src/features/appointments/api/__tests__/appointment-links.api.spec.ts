// Tests de aceptación escritos por Claude (H-69, `1an3cktgm66`): el implementador no los modifica.
import { afterEach, describe, expect, it } from 'vitest';
import type { AxiosAdapter } from 'axios';
import apiClient from '@lib/api/client';
import { ApiRequestError } from '@lib/api/request';
import { getAppointmentLink, submitAppointmentLink } from '../appointment-links.api';
import type { AppointmentLink } from '../../types/appointment-link.types';

const originalAdapter = apiClient.defaults.adapter;

type Seen = { method?: string; url?: string; data?: unknown; headers?: unknown };

const link: AppointmentLink = {
  action: 'cancel',
  appointmentDate: '2031-03-03',
  startTime: '10:00:00',
  serviceName: 'Diseño de cejas, Tinte',
  employeeName: 'Ana Gil',
  organizationName: 'More Than Brows',
};

function respond(status: number, body: unknown, seen: Seen[] = []): AxiosAdapter {
  return async (config) => {
    seen.push({
      method: config.method,
      url: config.url,
      data: config.data,
      headers: config.headers,
    });
    return { status, statusText: '', headers: {}, config, data: body };
  };
}

afterEach(() => {
  apiClient.defaults.adapter = originalAdapter;
});

describe('appointment-links.api', () => {
  it('getAppointmentLink pide GET /api/v1/appointment-links/{token} y devuelve el resumen del enlace', async () => {
    const seen: Seen[] = [];
    apiClient.defaults.adapter = respond(
      200,
      { success: true, data: link, error: null, meta: {} },
      seen
    );

    const result = await getAppointmentLink('abc_DEF-123');

    expect(result).toEqual(link);
    expect(seen).toHaveLength(1);
    expect(seen[0]!.method).toBe('get');
    expect(seen[0]!.url).toBe('/api/v1/appointment-links/abc_DEF-123');
  });

  it('submitAppointmentLink pide POST /api/v1/appointment-links/{token} sin cuerpo y devuelve el resumen', async () => {
    const seen: Seen[] = [];
    apiClient.defaults.adapter = respond(
      200,
      { success: true, data: { ...link, action: 'confirm' }, error: null, meta: {} },
      seen
    );

    const result = await submitAppointmentLink('tok');

    expect(result.action).toBe('confirm');
    expect(seen[0]!.method).toBe('post');
    expect(seen[0]!.url).toBe('/api/v1/appointment-links/tok');
    expect(seen[0]!.data ?? undefined).toBeUndefined();
  });

  it('codifica el token en la ruta', async () => {
    const seen: Seen[] = [];
    apiClient.defaults.adapter = respond(
      200,
      { success: true, data: link, error: null, meta: {} },
      seen
    );

    await getAppointmentLink('a/b?c=d e');
    await submitAppointmentLink('a/b?c=d e');

    expect(seen.map((s) => s.url)).toEqual([
      '/api/v1/appointment-links/a%2Fb%3Fc%3Dd%20e',
      '/api/v1/appointment-links/a%2Fb%3Fc%3Dd%20e',
    ]);
  });

  it('un enlace no válido rechaza con ApiRequestError y el código APT_LINK_INVALID', async () => {
    apiClient.defaults.adapter = respond(400, {
      success: false,
      data: null,
      error: {
        code: 'APT_LINK_INVALID',
        message: 'El enlace no es válido o ha caducado.',
        details: null,
      },
      meta: {},
    });

    const get = getAppointmentLink('caducado');
    await expect(get).rejects.toBeInstanceOf(ApiRequestError);
    await expect(get).rejects.toMatchObject({ code: 'APT_LINK_INVALID' });

    const post = submitAppointmentLink('caducado');
    await expect(post).rejects.toMatchObject({ code: 'APT_LINK_INVALID' });
  });
});
