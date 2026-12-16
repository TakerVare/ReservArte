import { z } from 'zod';

/** Número de un `<input type="number">`: vacío es «falta», no 0. */
const number = (message: string) =>
  z.preprocess(
    (value) => (value === '' || value === null || value === undefined ? undefined : Number(value)),
    z.number({ required_error: message, invalid_type_error: message })
  );

export const REMINDER_HOURS = { min: 1, max: 168 } as const;

/** Recordatorio por email del centro: activo y antelación en horas (1 a 168). */
export const reminderSettingsSchema = z.object({
  isActive: z.boolean(),
  hoursBeforeAppointment: number('Indica las horas.').pipe(
    z
      .number()
      .int('Las horas van en números enteros.')
      .min(REMINDER_HOURS.min, `Debe estar entre ${REMINDER_HOURS.min} y ${REMINDER_HOURS.max}.`)
      .max(REMINDER_HOURS.max, `Debe estar entre ${REMINDER_HOURS.min} y ${REMINDER_HOURS.max}.`)
  ),
});

export type ReminderSettingsFormValues = z.infer<typeof reminderSettingsSchema>;
