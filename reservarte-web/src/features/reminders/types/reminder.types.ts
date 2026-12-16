/** Canal de envío de un recordatorio. */
export type ReminderChannel = 'email' | 'whatsapp' | 'both';

/** Espejo de `ReminderConfigurationDto` (RA-869d7f5wx). */
export interface ReminderConfiguration {
  id: number;
  reminderOrder: number;
  hoursBeforeAppointment: number;
  channel: ReminderChannel;
  isActive: boolean;
  /** Hora de inicio de la franja de envío, en hora local del centro, o `null`. */
  allowedSendStartTime: string | null;
  /** Hora de fin de la franja de envío, en hora local del centro, o `null`. */
  allowedSendEndTime: string | null;
  messageTemplateId: number;
  messageTemplateName: string;
}

/** Cuerpo de `PUT /api/v1/reminders/configuration/{id}`. */
export interface ReminderConfigurationInput {
  hoursBeforeAppointment: number;
  channel: ReminderChannel;
  isActive: boolean;
  /** Hora de inicio de la franja de envío, en hora local del centro, o `null`. */
  allowedSendStartTime: string | null;
  /** Hora de fin de la franja de envío, en hora local del centro, o `null`. */
  allowedSendEndTime: string | null;
}
