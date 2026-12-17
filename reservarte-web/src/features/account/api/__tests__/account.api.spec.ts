import { afterEach, describe, expect, it } from 'vitest';
import type { AxiosAdapter, InternalAxiosRequestConfig } from 'axios';
import apiClient from '@lib/api/client';
import { ApiRequestError } from '@lib/api/request';
import {
  changePassword,
  confirmMfa,
  disableMfa,
  getAccountProfile,
  getMyConsents,
  requestDataDeletion,
  setMyConsent,
  startMfaSetup,
  updateAccountProfile,
} from '../account.api';
import type {
  AccountConsent,
  AccountProfile,
  AccountProfileInput,
  ChangePasswordInput,
  MfaConfirmation,
  MfaDisabled,
  MfaSetup,
} from '../../types/account.types';

const URL = '/api/v1/account';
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
const fail = (code: string, message = 'Error.', details: unknown[] = []) => ({
  success: false,
  data: null,
  error: { code, message, details },
  meta: {},
});

// Contrato de tipos (H-71): lo comprueba vue-tsc en el build.
const profile: AccountProfile = {
  id: 7,
  email: 'lucia@example.com',
  firstName: 'Lucía',
  lastName: 'Gil',
  phone: null,
  rol: 'Customer',
  twoFactorEnabled: false,
  hasPassword: true,
  hasCustomerProfile: true,
};
const input: AccountProfileInput = { firstName: 'Lucía', lastName: 'Gil Ruiz', phone: null };
// @ts-expect-error el email no se cambia desde la propia cuenta en el piloto
const conEmail: AccountProfileInput = { ...input, email: 'otra@example.com' };
// @ts-expect-error el rol es uno de los cuatro del catálogo
const rolInventado: AccountProfile = { ...profile, rol: 'Superadmin' };
// @ts-expect-error confirmar siempre deja el 2FA activado
const confirmadoSinActivar: MfaConfirmation = { twoFactorEnabled: false, recoveryCodes: [] };
// @ts-expect-error desactivar siempre lo deja desactivado
const desactivadoActivo: MfaDisabled = { twoFactorEnabled: true };
void [conEmail, rolInventado, confirmadoSinActivar, desactivadoActivo];

const consents: AccountConsent[] = [
  {
    consentType: 'data_processing',
    isGranted: true,
    grantedAt: '2026-12-01T10:00:00Z',
    revokedAt: null,
  },
  {
    consentType: 'marketing',
    isGranted: false,
    grantedAt: '2026-12-01T10:00:00Z',
    revokedAt: '2026-12-10T10:00:00Z',
  },
];

describe('perfil de la cuenta', () => {
  it('lo lee de GET /account/profile', async () => {
    const seen = respond(200, ok(profile));

    await expect(getAccountProfile()).resolves.toEqual(profile);
    expect(seen).toEqual([{ method: 'get', url: `${URL}/profile`, body: undefined }]);
  });

  it('lo cambia con PUT /account/profile y el cuerpo tal cual, teléfono nulo incluido', async () => {
    const seen = respond(200, ok({ ...profile, lastName: 'Gil Ruiz' }));

    const result = await updateAccountProfile(input);

    expect(result.lastName).toBe('Gil Ruiz');
    expect(seen).toEqual([{ method: 'put', url: `${URL}/profile`, body: input }]);
  });

  it('un 400 de validación llega como ApiRequestError con el detalle por campo', async () => {
    respond(
      400,
      fail('GEN_VALIDATION_FAILED', 'Datos no válidos.', [
        { field: 'firstName', code: 'NotEmptyValidator', message: 'El nombre es obligatorio.' },
      ])
    );

    const error = await updateAccountProfile({ ...input, firstName: '' }).catch((e) => e);

    expect(error).toBeInstanceOf(ApiRequestError);
    expect(error.code).toBe('GEN_VALIDATION_FAILED');
    expect(error.details).toEqual([
      { field: 'firstName', code: 'NotEmptyValidator', message: 'El nombre es obligatorio.' },
    ]);
  });
});

describe('cambio de contraseña', () => {
  const change: ChangePasswordInput = { currentPassword: 'Vieja-1234', newPassword: 'Nueva-5678!' };

  it('va por POST /account/change-password con las dos contraseñas y no devuelve nada', async () => {
    const seen = respond(200, ok({ changed: true }));

    await expect(changePassword(change)).resolves.toBeUndefined();
    expect(seen).toEqual([{ method: 'post', url: `${URL}/change-password`, body: change }]);
  });

  it('la contraseña actual incorrecta llega en su campo', async () => {
    respond(
      400,
      fail('GEN_VALIDATION_FAILED', 'Datos no válidos.', [
        {
          field: 'currentPassword',
          code: 'InvalidCurrentPassword',
          message: 'La contraseña actual no es correcta.',
        },
      ])
    );

    const error = await changePassword(change).catch((e) => e);

    expect(error).toBeInstanceOf(ApiRequestError);
    expect(error.details[0].field).toBe('currentPassword');
  });

  it('una cuenta solo social recibe AUTH_PASSWORD_NOT_SET', async () => {
    respond(409, fail('AUTH_PASSWORD_NOT_SET', 'Tu cuenta entra con Google.'));

    const error = await changePassword(change).catch((e) => e);

    expect(error).toBeInstanceOf(ApiRequestError);
    expect(error.code).toBe('AUTH_PASSWORD_NOT_SET');
    expect(error.message).toBe('Tu cuenta entra con Google.');
  });
});

describe('consentimientos propios', () => {
  it('los lee de GET /account/consents', async () => {
    const seen = respond(200, ok(consents));

    await expect(getMyConsents()).resolves.toEqual(consents);
    expect(seen).toEqual([{ method: 'get', url: `${URL}/consents`, body: undefined }]);
  });

  it('sin ficha de clienta, el 404 llega como ApiRequestError', async () => {
    respond(404, fail('GEN_NOT_FOUND', 'No tienes ficha de clienta.'));

    await expect(getMyConsents()).rejects.toMatchObject({ code: 'GEN_NOT_FOUND' });
  });

  it('retira uno con PUT /account/consents/{tipo} y devuelve todos', async () => {
    const after = [{ ...consents[0], isGranted: false, revokedAt: '2026-12-17T10:00:00Z' }];
    const seen = respond(200, ok(after));

    await expect(setMyConsent('data_processing', false)).resolves.toEqual(after);
    expect(seen).toEqual([
      { method: 'put', url: `${URL}/consents/data_processing`, body: { granted: false } },
    ]);
  });

  it('codifica el tipo en la ruta', async () => {
    const seen = respond(200, ok(consents));

    await setMyConsent('a b/c', true);

    expect(seen[0].url).toBe(`${URL}/consents/a%20b%2Fc`);
    expect(seen[0].body).toEqual({ granted: true });
  });
});

describe('supresión de los datos', () => {
  it('se pide con POST /account/deletion-request, sin cuerpo', async () => {
    const seen = respond(200, ok({ requestedAt: '2026-12-17T10:00:00Z' }));

    await expect(requestDataDeletion()).resolves.toEqual({ requestedAt: '2026-12-17T10:00:00Z' });
    expect(seen).toEqual([{ method: 'post', url: `${URL}/deletion-request`, body: undefined }]);
  });
});

describe('seguridad en dos pasos', () => {
  const setup: MfaSetup = {
    otpauthUri:
      'otpauth://totp/ReservArte:lucia%40example.com?secret=ABC&issuer=ReservArte&digits=6',
    manualEntryKey: 'abcd efgh',
  };

  it('empieza con POST /account/mfa/enable, sin cuerpo', async () => {
    const seen = respond(200, ok(setup));

    await expect(startMfaSetup()).resolves.toEqual(setup);
    expect(seen).toEqual([{ method: 'post', url: `${URL}/mfa/enable`, body: undefined }]);
  });

  it('confirma con el código y devuelve los códigos de recuperación', async () => {
    const confirmation: MfaConfirmation = { twoFactorEnabled: true, recoveryCodes: ['a1', 'b2'] };
    const seen = respond(200, ok(confirmation));

    await expect(confirmMfa('123456')).resolves.toEqual(confirmation);
    expect(seen).toEqual([{ method: 'post', url: `${URL}/mfa/confirm`, body: { code: '123456' } }]);
  });

  it('desactiva con el código', async () => {
    const seen = respond(200, ok({ twoFactorEnabled: false }));

    await expect(disableMfa('654321')).resolves.toEqual({ twoFactorEnabled: false });
    expect(seen).toEqual([{ method: 'post', url: `${URL}/mfa/disable`, body: { code: '654321' } }]);
  });

  it.each([
    ['confirmar', () => confirmMfa('000000')],
    ['desactivar', () => disableMfa('000000')],
  ])('un código incorrecto al %s llega como ApiRequestError', async (_, call) => {
    respond(400, fail('AUTH_INVALID_CREDENTIALS', 'El código no es válido.'));

    await expect(call()).rejects.toMatchObject({
      code: 'AUTH_INVALID_CREDENTIALS',
      message: 'El código no es válido.',
    });
  });
});
