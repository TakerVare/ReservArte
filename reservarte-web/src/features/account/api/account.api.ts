import { apiRequest } from '@lib/api/request';
import type {
  AccountConsent,
  AccountProfile,
  AccountProfileInput,
  ChangePasswordInput,
  DeletionRequestResult,
  MfaConfirmation,
  MfaDisabled,
  MfaSetup,
} from '../types/account.types';

const URL = '/api/v1/account';

/** Perfil de la cuenta conectada. */
export function getAccountProfile(): Promise<AccountProfile> {
  return apiRequest<AccountProfile>('get', `${URL}/profile`);
}

/** Cambia nombre, apellidos y teléfono; el cuerpo va tal cual. */
export function updateAccountProfile(input: AccountProfileInput): Promise<AccountProfile> {
  return apiRequest<AccountProfile>('put', `${URL}/profile`, { body: input });
}

/**
 * Cambia la contraseña. La API responde `{ changed: true }`, que no se
 * devuelve: solo importa que no salga `ApiRequestError`.
 */
export async function changePassword(input: ChangePasswordInput): Promise<void> {
  await apiRequest<{ changed: boolean }>('post', `${URL}/change-password`, { body: input });
}

/** Consentimientos de la ficha propia; sin ficha de clienta, 404. */
export function getMyConsents(): Promise<AccountConsent[]> {
  return apiRequest<AccountConsent[]>('get', `${URL}/consents`);
}

/** Da o retira un consentimiento y devuelve todos los de la ficha. */
export function setMyConsent(consentType: string, granted: boolean): Promise<AccountConsent[]> {
  return apiRequest<AccountConsent[]>('put', `${URL}/consents/${encodeURIComponent(consentType)}`, {
    body: { granted },
  });
}

/** Pide la supresión de los datos (RGPD), sin cuerpo. */
export function requestDataDeletion(): Promise<DeletionRequestResult> {
  return apiRequest<DeletionRequestResult>('post', `${URL}/deletion-request`);
}

/** Arranca el alta del 2FA y devuelve la URI y la clave para el TOTP. */
export function startMfaSetup(): Promise<MfaSetup> {
  return apiRequest<MfaSetup>('post', `${URL}/mfa/enable`);
}

/** Confirma el 2FA con el código TOTP y devuelve los códigos de recuperación. */
export function confirmMfa(code: string): Promise<MfaConfirmation> {
  return apiRequest<MfaConfirmation>('post', `${URL}/mfa/confirm`, { body: { code } });
}

/** Desactiva el 2FA con el código TOTP. */
export function disableMfa(code: string): Promise<MfaDisabled> {
  return apiRequest<MfaDisabled>('post', `${URL}/mfa/disable`, { body: { code } });
}
