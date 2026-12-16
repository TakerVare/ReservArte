// Tests de aceptación escritos por Claude (H-69, `1an3cktfxzk`): el implementador no los modifica.
import { afterEach, describe, expect, it } from 'vitest';
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { i18n } from '@/i18n';
import type { AppointmentDetail } from '@features/appointments/types/appointment.types';
import AppointmentDetailDialog from '../AppointmentDetailDialog.vue';

/**
 * Asistencia confirmada desde el enlace del recordatorio (H-54) en el detalle de la cita: la
 * fecha llega en UTC y se muestra en la hora del centro.
 */

let wrapper: VueWrapper | undefined;

function detail(attendanceConfirmedAt: string | null): AppointmentDetail {
  return {
    id: 1,
    customerId: 41,
    employeeId: 2,
    appointmentDate: '2031-03-10',
    startTime: '10:00:00',
    endTime: '10:40:00',
    status: 'confirmed',
    customerName: 'Laura Gómez',
    employeeName: 'Ana',
    attendanceConfirmedAt,
    totalPrice: 22,
    notes: null,
    items: [],
    warnings: [],
  } as AppointmentDetail;
}

async function open(attendanceConfirmedAt: string | null, timeZone: string) {
  wrapper = mount(AppointmentDetailDialog, {
    props: {
      appointment: detail(attendanceConfirmedAt),
      statusVariant: 'default',
      statusLabel: 'Confirmada',
      transitions: [],
      canModify: false,
      timeZone,
      open: true,
    },
    global: { plugins: [i18n] },
    attachTo: document.body,
  });
  await flushPromises();
  return document.body.textContent ?? '';
}

afterEach(() => {
  wrapper?.unmount();
  document.body.innerHTML = '';
});

describe('AppointmentDetailDialog: asistencia confirmada', () => {
  it('muestra cuándo confirmó la clienta, en la hora del centro', async () => {
    const text = await open('2031-03-07T08:30:00Z', 'Europe/Madrid');

    expect(text).toContain('Asistencia confirmada el 07/03/2031 a las 09:30');
  });

  it('la misma confirmación en un centro de Canarias sale una hora antes', async () => {
    const text = await open('2031-03-07T08:30:00Z', 'Atlantic/Canary');

    expect(text).toContain('Asistencia confirmada el 07/03/2031 a las 08:30');
  });

  it('cerca de medianoche cambia el día según la zona del centro', async () => {
    const text = await open('2031-07-01T22:15:00Z', 'Europe/Madrid');

    expect(text).toContain('Asistencia confirmada el 02/07/2031 a las 00:15');
  });

  it('sin confirmación no muestra la línea', async () => {
    const text = await open(null, 'Europe/Madrid');

    expect(text).toContain('Laura Gómez');
    expect(text).not.toContain('Asistencia confirmada');
  });
});
