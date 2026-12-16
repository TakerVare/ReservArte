import { apiRequest } from '@lib/api/request';
import type { ReminderConfiguration, ReminderConfigurationInput } from '../types/reminder.types';

const URL = '/api/v1/reminders/configuration';

/** Configuración completa de los recordatorios del centro. */
export function getReminderConfigurations(): Promise<ReminderConfiguration[]> {
  return apiRequest<{ items: ReminderConfiguration[] }>('get', URL).then((r) => r.items);
}

/** Edita un recordatorio del centro. */
export function updateReminderConfiguration(
  id: number,
  input: ReminderConfigurationInput
): Promise<ReminderConfiguration> {
  return apiRequest<ReminderConfiguration>('put', `${URL}/${id}`, { body: input });
}
