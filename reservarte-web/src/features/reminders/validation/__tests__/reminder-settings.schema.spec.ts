import { describe, expect, it } from 'vitest';
import { reminderSettingsSchema } from '../reminder-settings.schema';

const valid = { isActive: true, hoursBeforeAppointment: '48' };
const fieldsWithError = (input: object) => {
  const result = reminderSettingsSchema.safeParse(input);
  return result.success ? [] : result.error.issues.map((issue) => issue.path[0]);
};

describe('reminderSettingsSchema', () => {
  it('convierte las horas que llegan como texto', () => {
    expect(reminderSettingsSchema.parse(valid)).toEqual({
      isActive: true,
      hoursBeforeAppointment: 48,
    });
  });

  it('admite los límites 1 y 168', () => {
    expect(fieldsWithError({ ...valid, hoursBeforeAppointment: 1 })).toEqual([]);
    expect(fieldsWithError({ ...valid, hoursBeforeAppointment: '168' })).toEqual([]);
  });

  it('rechaza vacío, 0, más de 168 y decimales', () => {
    for (const hours of ['', 0, 169, 1.5]) {
      expect(fieldsWithError({ ...valid, hoursBeforeAppointment: hours })).toEqual([
        'hoursBeforeAppointment',
      ]);
    }
  });

  it('isActive debe ser booleano', () => {
    expect(fieldsWithError({ ...valid, isActive: 'si' })).toEqual(['isActive']);
  });
});
