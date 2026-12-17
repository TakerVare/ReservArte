import type { UserRole } from '../../auth/types/auth.types';

/** Perfil de la cuenta conectada (contrato H-71). */
export interface AccountProfile {
  id: number;
  email: string;
  firstName: string;
  lastName: string;
  phone: string | null;
  /** Catálogo canónico del backend, PascalCase (Roles). */
  rol: UserRole;
  twoFactorEnabled: boolean;
  hasPassword: boolean;
  hasCustomerProfile: boolean;
}

/**
 * PUT del perfil: se cambia nombre, apellidos y teléfono (nulo lo quita).
 * El email no se cambia desde la propia cuenta en el piloto.
 */
export interface AccountProfileInput {
  firstName: string;
  lastName: string;
  phone: string | null;
}

/** Cuerpo de POST /change-password. */
export interface ChangePasswordInput {
  currentPassword: string;
  newPassword: string;
}

/** Consentimiento RGPD de la ficha propia (vol. 1, sección Área de usuario). */
export interface AccountConsent {
  consentType: string;
  isGranted: boolean;
  grantedAt: string | null;
  revokedAt: string | null;
}

/** Respuesta de la petición de supresión de datos. */
export interface DeletionRequestResult {
  requestedAt: string;
}

/** Datos para registrar el TOTP: URI del otpauth y clave en texto plano. */
export interface MfaSetup {
  otpauthUri: string;
  manualEntryKey: string;
}

/**
 * Confirmación del 2FA: siempre lo deja activado y devuelve los códigos de
 * recuperación de una sola vez.
 */
export interface MfaConfirmation {
  twoFactorEnabled: true;
  recoveryCodes: string[];
}

/** Respuesta de desactivar el 2FA: siempre lo deja desactivado. */
export interface MfaDisabled {
  twoFactorEnabled: false;
}
