// Tests de aceptación escritos por Claude (H-69, `1an3cktgm66`): el implementador no los modifica.
import { describe, expect, it } from 'vitest';
import { createI18n } from 'vue-i18n';
import es from '../es';

const i18n = createI18n({ legacy: false, locale: 'es', messages: { es } });
const t = i18n.global.t;

describe('textos de la página del enlace del recordatorio', () => {
  it('tiene los textos de los botones y del enlace no válido', () => {
    expect(t('appointmentLink.confirmAction')).toBe('Confirmar asistencia');
    expect(t('appointmentLink.cancelAction')).toBe('Cancelar cita');
    expect(t('appointmentLink.invalid')).toBe('Este enlace ya no es válido.');
  });

  it('tiene textos no vacíos para cargar, título y los dos resultados', () => {
    for (const key of ['loading', 'title', 'confirmed', 'cancelled']) {
      const text = t(`appointmentLink.${key}`);
      expect(text, key).not.toBe(`appointmentLink.${key}`);
      expect(text.trim(), key).not.toBe('');
    }
    expect(t('appointmentLink.confirmed')).not.toBe(t('appointmentLink.cancelled'));
  });

  it('el resumen de la cita interpola fecha, hora, servicio y profesional', () => {
    const text = t('appointmentLink.when', {
      date: '03/03/2031',
      time: '10:00',
      service: 'Diseño de cejas',
      employee: 'Ana Gil',
    });

    expect(text).toContain('03/03/2031');
    expect(text).toContain('10:00');
    expect(text).toContain('Diseño de cejas');
    expect(text).toContain('Ana Gil');
  });
});
