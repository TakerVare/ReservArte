import { apiRequest } from '@lib/api/request';
import type { AppointmentLink } from '../types/appointment-link.types';

function linkUrl(token: string): string {
  return `/api/v1/appointment-links/${encodeURIComponent(token)}`;
}

/** Resumen de la cita que el enlace confirma o cancela. La lectura no cambia nada. */
export function getAppointmentLink(token: string): Promise<AppointmentLink> {
  return apiRequest<AppointmentLink>('get', linkUrl(token));
}

/**
 * Ejecuta la acción del enlace (confirmar asistencia o cancelar) y devuelve el
 * resumen. Sin cuerpo: quién actúa lo deduce la API del token.
 */
export function submitAppointmentLink(token: string): Promise<AppointmentLink> {
  return apiRequest<AppointmentLink>('post', linkUrl(token));
}
