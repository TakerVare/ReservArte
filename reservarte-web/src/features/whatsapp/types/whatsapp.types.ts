/** Proveedor de WhatsApp del centro (contrato H-70). */
export type WhatsAppProvider = 'none' | 'waha' | 'meta';

/**
 * Configuración de WhatsApp guardada (contrato H-70): la sesión de WAHA ya no
 * existe en la API; la lectura solo dice si el operador ha asignado un
 * servidor al centro.
 */
export interface WhatsAppSettings {
  provider: WhatsAppProvider;
  wahaServerAssigned: boolean;
  metaPhoneNumberId: string | null;
  metaTokenConfigured: boolean;
  wahaRiskAcceptedAt: string | null;
}

/**
 * PUT de la configuración: el token nulo conserva el guardado (no se borra).
 */
export interface WhatsAppSettingsInput {
  provider: WhatsAppProvider;
  metaPhoneNumberId: string | null;
  metaAccessToken: string | null;
  acceptWahaRisk: boolean;
}

/** Estado de la sesión de WAHA del centro. */
export type WahaSessionState =
  | 'starting'
  | 'connected'
  | 'waiting_qr'
  | 'disconnected'
  | 'not_configured';

export interface WahaStatus {
  status: WahaSessionState;
}

/** QR de conexión de WAHA, PNG en base64. */
export interface WahaQr {
  qrPngBase64: string;
}

/** Estado de la conexión de Meta. */
export type MetaConnectionState = 'connected' | 'invalid_credentials' | 'not_configured';

export interface MetaStatus {
  status: MetaConnectionState;
  displayPhoneNumber: string | null;
}
