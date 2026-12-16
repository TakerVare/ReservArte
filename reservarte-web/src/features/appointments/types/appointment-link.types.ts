/**
 * Resumen del enlace del email de recordatorio (GET|POST
 * /api/v1/appointment-links/{token}). No cambia nada al leerlo.
 */
export type AppointmentLinkAction = 'confirm' | 'cancel';

export interface AppointmentLink {
  /** Acción que el enlace ejecuta al confirmar la página. */
  action: AppointmentLinkAction;
  /** Fecha de la cita, hora del centro (`yyyy-MM-dd`). */
  appointmentDate: string;
  /** Hora de inicio de la cita, hora del centro (`HH:mm:ss`). */
  startTime: string;
  serviceName: string;
  employeeName: string;
  organizationName: string;
}
