import { apiRequest } from '@lib/api/request';
import type {
  MetaStatus,
  WahaQr,
  WahaStatus,
  WhatsAppSettings,
  WhatsAppSettingsInput,
} from '../types/whatsapp.types';

const URL = '/api/v1/organization/whatsapp';

/** Configuración de WhatsApp del centro (solo Admin). */
export function getWhatsAppSettings(): Promise<WhatsAppSettings> {
  return apiRequest<WhatsAppSettings>('get', URL);
}

/**
 * Reemplaza la configuración entera. El cuerpo va tal cual: un token de Meta
 * nulo conserva el guardado.
 */
export function updateWhatsAppSettings(input: WhatsAppSettingsInput): Promise<WhatsAppSettings> {
  return apiRequest<WhatsAppSettings>('put', URL, { body: input });
}

/** Arranca la sesión de WAHA del centro; sin cuerpo. */
export function startWahaSession(): Promise<WahaStatus> {
  return apiRequest<WahaStatus>('post', `${URL}/waha/start`);
}

/** Estado de la sesión de WAHA del centro. */
export function getWahaStatus(): Promise<WahaStatus> {
  return apiRequest<WahaStatus>('get', `${URL}/waha/status`);
}

/** QR de conexión de WAHA (PNG en base64). */
export function getWahaQr(): Promise<WahaQr> {
  return apiRequest<WahaQr>('get', `${URL}/waha/qr`);
}

/** Estado de la conexión de Meta del centro. */
export function getMetaStatus(): Promise<MetaStatus> {
  return apiRequest<MetaStatus>('get', `${URL}/meta/status`);
}
