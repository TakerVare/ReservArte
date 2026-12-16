import { afterEach, describe, expect, it } from 'vitest';
import type { AxiosAdapter, InternalAxiosRequestConfig } from 'axios';
import apiClient from '@lib/api/client';
import { ApiRequestError } from '@lib/api/request';
import {
  getMetaStatus,
  getWahaQr,
  getWahaStatus,
  getWhatsAppSettings,
  startWahaSession,
  updateWhatsAppSettings,
} from '../whatsapp.api';
import type {
  MetaConnectionState,
  MetaStatus,
  WahaQr,
  WahaSessionState,
  WahaStatus,
  WhatsAppProvider,
  WhatsAppSettings,
  WhatsAppSettingsInput,
} from '../../types/whatsapp.types';

const URL = '/api/v1/organization/whatsapp';
const originalAdapter = apiClient.defaults.adapter;

afterEach(() => {
  apiClient.defaults.adapter = originalAdapter;
});

interface Seen {
  method?: string;
  url?: string;
  body: unknown;
}

/** Responde siempre lo mismo y anota cada petición (el cuerpo, ya deserializado). */
function respond(status: number, envelope: unknown): Seen[] {
  const seen: Seen[] = [];
  const adapter: AxiosAdapter = async (config: InternalAxiosRequestConfig) => {
    seen.push({
      method: config.method,
      url: config.url,
      body: typeof config.data === 'string' ? JSON.parse(config.data) : config.data,
    });
    return { status, statusText: '', headers: {}, config, data: envelope };
  };
  apiClient.defaults.adapter = adapter;
  return seen;
}

const ok = (data: unknown) => ({ success: true, data, error: null, meta: {} });
const fail = (code: string, message = 'Error.') => ({
  success: false,
  data: null,
  error: { code, message, details: [] },
  meta: {},
});

// Contrato de tipos (H-70): lo comprueba vue-tsc en el build. La sesión de WAHA
// ya no existe; el centro solo sabe si tiene servidor asignado.
const settings: WhatsAppSettings = {
  provider: 'waha',
  wahaServerAssigned: true,
  metaPhoneNumberId: null,
  metaTokenConfigured: false,
  wahaRiskAcceptedAt: '2026-12-16T10:00:00Z',
};
const providers: WhatsAppProvider[] = ['none', 'waha', 'meta'];
const wahaStates: WahaSessionState[] = [
  'starting',
  'connected',
  'waiting_qr',
  'disconnected',
  'not_configured',
];
const metaStates: MetaConnectionState[] = ['connected', 'invalid_credentials', 'not_configured'];
// @ts-expect-error la sesión de WAHA ya no forma parte de la configuración
const conSesion: WhatsAppSettings = { ...settings, wahaSession: 'default' };
const inputConSesion: WhatsAppSettingsInput = {
  provider: 'waha',
  metaPhoneNumberId: null,
  metaAccessToken: null,
  acceptWahaRisk: true,
  // @ts-expect-error el PUT ya no lleva sesión de WAHA
  wahaSession: 'default',
};

describe('whatsapp API', () => {
  it('los tipos cubren los valores del backend', () => {
    expect(providers).toHaveLength(3);
    expect(wahaStates).toHaveLength(5);
    expect(metaStates).toHaveLength(3);
    expect(conSesion.provider).toBe('waha');
    expect(inputConSesion.acceptWahaRisk).toBe(true);
  });

  it('getWhatsAppSettings hace GET /api/v1/organization/whatsapp y devuelve data', async () => {
    const seen = respond(200, ok(settings));

    await expect(getWhatsAppSettings()).resolves.toEqual(settings);
    expect(seen).toEqual([{ method: 'get', url: URL, body: undefined }]);
  });

  it('updateWhatsAppSettings hace PUT con el cuerpo tal cual y devuelve la configuración', async () => {
    const input: WhatsAppSettingsInput = {
      provider: 'meta',
      metaPhoneNumberId: '123456789012345',
      metaAccessToken: 'EAAG-token',
      acceptWahaRisk: false,
    };
    const saved: WhatsAppSettings = {
      provider: 'meta',
      wahaServerAssigned: false,
      metaPhoneNumberId: '123456789012345',
      metaTokenConfigured: true,
      wahaRiskAcceptedAt: null,
    };
    const seen = respond(200, ok(saved));

    await expect(updateWhatsAppSettings(input)).resolves.toEqual(saved);
    expect(seen).toEqual([{ method: 'put', url: URL, body: input }]);
  });

  it('updateWhatsAppSettings con Meta y token nulo lo envía nulo (conserva el guardado)', async () => {
    const input: WhatsAppSettingsInput = {
      provider: 'meta',
      metaPhoneNumberId: '123456789012345',
      metaAccessToken: null,
      acceptWahaRisk: false,
    };
    const seen = respond(200, ok({ ...settings, provider: 'meta', metaTokenConfigured: true }));

    await updateWhatsAppSettings(input);

    expect(seen[0]!.body).toEqual(input);
    expect(seen[0]!.body).toHaveProperty('metaAccessToken', null);
  });

  it('updateWhatsAppSettings a WAHA sin servidor asignado rechaza con ORG_WHATSAPP_NO_WAHA_SERVER', async () => {
    respond(
      409,
      fail('ORG_WHATSAPP_NO_WAHA_SERVER', 'Al centro no se le ha asignado un servidor de WAHA.')
    );

    const promise = updateWhatsAppSettings({
      provider: 'waha',
      metaPhoneNumberId: null,
      metaAccessToken: null,
      acceptWahaRisk: true,
    });

    await expect(promise).rejects.toBeInstanceOf(ApiRequestError);
    await expect(promise).rejects.toMatchObject({
      code: 'ORG_WHATSAPP_NO_WAHA_SERVER',
      message: 'Al centro no se le ha asignado un servidor de WAHA.',
    });
  });

  it('startWahaSession hace POST /waha/start sin cuerpo y devuelve el estado', async () => {
    const status: WahaStatus = { status: 'waiting_qr' };
    const seen = respond(200, ok(status));

    await expect(startWahaSession()).resolves.toEqual(status);
    expect(seen).toEqual([{ method: 'post', url: `${URL}/waha/start`, body: undefined }]);
  });

  it('getWahaStatus hace GET /waha/status y devuelve el estado', async () => {
    const status: WahaStatus = { status: 'connected' };
    const seen = respond(200, ok(status));

    await expect(getWahaStatus()).resolves.toEqual(status);
    expect(seen).toEqual([{ method: 'get', url: `${URL}/waha/status`, body: undefined }]);
  });

  it('getWahaQr hace GET /waha/qr y devuelve el PNG en base64', async () => {
    const qr: WahaQr = { qrPngBase64: 'iVBORw0KGgo=' };
    const seen = respond(200, ok(qr));

    await expect(getWahaQr()).resolves.toEqual(qr);
    expect(seen).toEqual([{ method: 'get', url: `${URL}/waha/qr`, body: undefined }]);
  });

  it('getMetaStatus hace GET /meta/status y devuelve estado y número', async () => {
    const status: MetaStatus = { status: 'connected', displayPhoneNumber: '+34 600 00 00 00' };
    const seen = respond(200, ok(status));

    await expect(getMetaStatus()).resolves.toEqual(status);
    expect(seen).toEqual([{ method: 'get', url: `${URL}/meta/status`, body: undefined }]);
  });

  it.each([
    ['startWahaSession', startWahaSession, 409, 'ORG_WHATSAPP_NOT_WAHA'],
    ['getWahaStatus', getWahaStatus, 409, 'ORG_WHATSAPP_NO_WAHA_SERVER'],
    ['getWahaQr', getWahaQr, 502, 'ORG_WHATSAPP_UNAVAILABLE'],
    ['getMetaStatus', getMetaStatus, 502, 'ORG_WHATSAPP_UNAVAILABLE'],
  ] as const)(
    '%s rechaza con ApiRequestError y el código del envelope (%i %s)',
    async (_, call, status, code) => {
      respond(status, fail(code));

      const promise = call();

      await expect(promise).rejects.toBeInstanceOf(ApiRequestError);
      await expect(promise).rejects.toMatchObject({ code });
    }
  );
});
