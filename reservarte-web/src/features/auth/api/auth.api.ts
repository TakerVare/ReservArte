import axios from 'axios';
import apiClient from '@lib/api/client';
import type {
  AuthApiResponse,
  LoginCredentials,
  MfaVerifyCredentials,
  RegisterCredentials,
  LegalVersions,
  ApiErrorShape,
  OAuthProvider,
  UserRole,
} from '../types/auth.types';
import type { AuthUser } from '@stores/authStore';

/**
 * Cabecera anti-CSRF de la sesión por cookie: se envía en las llamadas que
 * tocan la cookie de refresh (refresh/logout), de modo que un sitio de
 * terceros no pueda rotar ni revocar la sesión con una petición
 * cross-origin.
 */
export const CSRF_HEADER: Record<string, string> = {
  'X-Requested-With': 'ReservArte',
};

interface ApiEnvelope<T> {
  success: boolean;
  data: T | null;
  error: ApiErrorShape | null;
}

export class AuthApiError extends Error {
  code: string;
  details?: unknown;

  constructor(error: ApiErrorShape) {
    super(error.message);
    this.name = 'AuthApiError';
    this.code = error.code;
    this.details = error.details;
  }
}

const UNKNOWN_ERROR: ApiErrorShape = {
  code: 'UNKNOWN',
  message: 'Ha ocurrido un error inesperado.',
};

const NETWORK_ERROR: ApiErrorShape = {
  code: 'NETWORK_ERROR',
  message: 'No se pudo conectar con el servidor. Comprueba tu conexión.',
};

function toAuthApiError(err: unknown): AuthApiError {
  if (axios.isAxiosError(err)) {
    const envelopeError = (err.response?.data as ApiEnvelope<unknown> | undefined)?.error;
    return new AuthApiError(envelopeError ?? NETWORK_ERROR);
  }
  return new AuthApiError(UNKNOWN_ERROR);
}

/** POST /api/v1/auth/login (vol. 1 §4.4.1). */
export async function login(credentials: LoginCredentials): Promise<AuthApiResponse> {
  try {
    const { data: envelope } = await apiClient.post<ApiEnvelope<AuthApiResponse>>(
      '/api/v1/auth/login',
      credentials
    );

    if (!envelope.success || !envelope.data) {
      throw new AuthApiError(envelope.error ?? UNKNOWN_ERROR);
    }

    return envelope.data;
  } catch (err) {
    if (err instanceof AuthApiError) throw err;
    throw toAuthApiError(err);
  }
}

/**
 * POST /api/v1/auth/mfa/verify (vol. 1 §4.4.2). Canjea el ticket intermedio
 * + el código (TOTP o de recuperación) por el par de tokens definitivo.
 * Devuelve la misma forma que login (AuthApiResponse), ya con user y tokens.
 */
export async function verifyMfa(credentials: MfaVerifyCredentials): Promise<AuthApiResponse> {
  try {
    const { data: envelope } = await apiClient.post<ApiEnvelope<AuthApiResponse>>(
      '/api/v1/auth/mfa/verify',
      credentials
    );
    if (!envelope.success || !envelope.data) {
      throw new AuthApiError(envelope.error ?? UNKNOWN_ERROR);
    }
    return envelope.data;
  } catch (err) {
    if (err instanceof AuthApiError) throw err;
    throw toAuthApiError(err);
  }
}

/**
 * POST /api/v1/auth/register (vol. 1 §4.4.1). Registro local con consentimiento
 * RGPD. Devuelve AuthApiResponse (tokens + user): el backend autentica
 * automáticamente tras el alta.
 */
export async function register(credentials: RegisterCredentials): Promise<AuthApiResponse> {
  try {
    const { data: envelope } = await apiClient.post<ApiEnvelope<AuthApiResponse>>(
      '/api/v1/auth/register',
      credentials
    );
    if (!envelope.success || !envelope.data) {
      throw new AuthApiError(envelope.error ?? UNKNOWN_ERROR);
    }
    return envelope.data;
  } catch (err) {
    if (err instanceof AuthApiError) throw err;
    throw toAuthApiError(err);
  }
}

/**
 * GET /api/v1/legal/versions (público). Versiones vigentes de los documentos
 * legales; el registro debe enviarlas en el consentimiento y el backend valida
 * que coincidan con las vigentes.
 */
export async function fetchLegalVersions(): Promise<LegalVersions> {
  try {
    const { data: envelope } =
      await apiClient.get<ApiEnvelope<LegalVersions>>('/api/v1/legal/versions');
    if (!envelope.success || !envelope.data) {
      throw new AuthApiError(envelope.error ?? UNKNOWN_ERROR);
    }
    return envelope.data;
  } catch (err) {
    if (err instanceof AuthApiError) throw err;
    throw toAuthApiError(err);
  }
}

/**
 * POST /api/v1/auth/forgot-password (vol. 1 §4.4.1). Anti-enumeración: el
 * backend responde igual exista o no el email. No devuelve datos útiles; solo
 * importa que complete sin error.
 */
export async function forgotPassword(email: string): Promise<void> {
  try {
    const { data: envelope } = await apiClient.post<ApiEnvelope<unknown>>(
      '/api/v1/auth/forgot-password',
      { email }
    );
    if (!envelope.success) {
      throw new AuthApiError(envelope.error ?? UNKNOWN_ERROR);
    }
  } catch (err) {
    if (err instanceof AuthApiError) throw err;
    throw toAuthApiError(err);
  }
}

/**
 * POST /api/v1/auth/reset-password (vol. 1 §4.4.1). Canjea el token del email
 * + la nueva contraseña. CONTRATO DEL TOKEN: en el enlace del email va
 * URL-encoded, pero Vue Router DECODIFICA el segmento :token al leer
 * route.params, así que aquí viaja EN CLARO (decodificado exactamente una
 * vez). Hay un test E2E que fija este contrato (e2e/reset-password.spec.ts).
 */
export async function resetPassword(payload: {
  email: string;
  token: string;
  newPassword: string;
}): Promise<void> {
  try {
    const { data: envelope } = await apiClient.post<ApiEnvelope<unknown>>(
      '/api/v1/auth/reset-password',
      payload
    );
    if (!envelope.success) {
      throw new AuthApiError(envelope.error ?? UNKNOWN_ERROR);
    }
  } catch (err) {
    if (err instanceof AuthApiError) throw err;
    throw toAuthApiError(err);
  }
}

/**
 * POST /api/v1/auth/set-password (RA-869f17y68). Canjea el token de la
 * INVITACIÓN de alta + la contraseña elegida. Endpoint distinto de
 * reset-password: el token lo emite otro proveedor (7 días) y reset-password lo
 * rechazaría. Mismo contrato del token que el reset: Vue Router decodifica el
 * segmento `:token`, así que aquí viaja EN CLARO (decodificado exactamente una
 * vez); lo fija e2e/set-password.spec.ts.
 */
export async function setPassword(payload: {
  email: string;
  token: string;
  newPassword: string;
}): Promise<void> {
  try {
    const { data: envelope } = await apiClient.post<ApiEnvelope<unknown>>(
      '/api/v1/auth/set-password',
      payload
    );
    if (!envelope.success) {
      throw new AuthApiError(envelope.error ?? UNKNOWN_ERROR);
    }
  } catch (err) {
    if (err instanceof AuthApiError) throw err;
    throw toAuthApiError(err);
  }
}

/**
 * URL de reto OAuth (GET, navegación completa del navegador — no una
 * llamada Axios — ya que el backend responde con un 302 al proveedor).
 * Relativa, como el cliente Axios (RA-869f6r69b): en desarrollo pasa por el
 * proxy de Vite, que conserva el Host de la API, así que el redirect_uri que
 * recibe el proveedor no cambia. El returnUrl sí es absoluto (la API lo valida
 * contra `Cors:AllowedOrigins`) y sale del origen en el que corre la SPA, no de
 * una variable de build: una variable se incrustaría en el bundle y un build
 * hecho con el `.env` de desarrollo devolvería a localhost en producción.
 */
export function getOAuthChallengeUrl(provider: OAuthProvider): string {
  const returnUrl = `${window.location.origin}/auth/callback`;

  return `/api/v1/auth/external/${provider}/challenge?returnUrl=${encodeURIComponent(returnUrl)}`;
}

export interface CurrentUserClaims {
  id: string;
  email: string;
  /** Claim `role` del JWT: catálogo canónico en PascalCase (RA-869f18116). */
  role: UserRole;
  organizationId: string;
}

/**
 * GET /api/v1/account/me. Necesario tras el callback OAuth: el fragmento
 * de retorno solo trae los tokens (vol. 1 §4.4), no los datos del usuario.
 */
export async function fetchCurrentUser(): Promise<CurrentUserClaims> {
  try {
    const { data: envelope } =
      await apiClient.get<ApiEnvelope<CurrentUserClaims>>('/api/v1/account/me');

    if (!envelope.success || !envelope.data) {
      throw new AuthApiError(envelope.error ?? UNKNOWN_ERROR);
    }

    return envelope.data;
  } catch (err) {
    if (err instanceof AuthApiError) throw err;
    throw toAuthApiError(err);
  }
}

/**
 * POST /api/v1/auth/refresh-token. Sin cuerpo: el refresh token viaja en la
 * cookie httpOnly que el backend fija en el login/registro, no en el
 * localStorage (por eso `withCredentials`). Devuelve el access token nuevo
 * (el refresh rota) y los datos del usuario.
 */
export async function refreshSession(): Promise<{
  accessToken: string;
  user: AuthUser | null;
}> {
  try {
    const { data: envelope } = await apiClient.post<
      ApiEnvelope<{ accessToken: string; user: AuthUser | null }>
    >('/api/v1/auth/refresh-token', undefined, { headers: CSRF_HEADER, withCredentials: true });

    if (!envelope.success || !envelope.data) {
      throw new AuthApiError(envelope.error ?? UNKNOWN_ERROR);
    }

    return envelope.data;
  } catch (err) {
    if (err instanceof AuthApiError) throw err;
    throw toAuthApiError(err);
  }
}

/**
 * POST /api/v1/auth/logout. El backend revoca el refresh token de la cookie
 * (la siguiente refresh fallará); no devuelve datos útiles, solo importa que
 * complete sin error.
 */
export async function logout(): Promise<void> {
  try {
    const { data: envelope } = await apiClient.post<ApiEnvelope<unknown>>(
      '/api/v1/auth/logout',
      undefined,
      { headers: CSRF_HEADER }
    );
    if (!envelope.success) {
      throw new AuthApiError(envelope.error ?? UNKNOWN_ERROR);
    }
  } catch (err) {
    if (err instanceof AuthApiError) throw err;
    throw toAuthApiError(err);
  }
}
