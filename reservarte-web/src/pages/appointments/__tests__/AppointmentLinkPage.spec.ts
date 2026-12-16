// Tests de aceptación escritos por Claude (H-69, `1an3cktfxwq`): el implementador no los modifica.
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { flushPromises, mount } from '@vue/test-utils';
import type { AxiosAdapter, AxiosResponse, InternalAxiosRequestConfig } from 'axios';
import { createPinia, setActivePinia } from 'pinia';
import { createMemoryHistory, createRouter, type Router } from 'vue-router';
import apiClient from '@lib/api/client';
import { i18n } from '@/i18n';
import { router as appRouter } from '@/router';
import type { AppointmentLink } from '@features/appointments/types/appointment-link.types';
import AppointmentLinkPage from '../AppointmentLinkPage.vue';

const originalAdapter = apiClient.defaults.adapter;

type Reply = { status: number; body: unknown } | 'pending';
const calls: { method: string; url: string }[] = [];
let replies: Record<'get' | 'post', Reply>;

const okBody = (data: unknown) => ({ success: true, data, error: null, meta: {} });
const invalidBody = {
  success: false,
  data: null,
  error: { code: 'APT_LINK_INVALID', message: 'El enlace no es válido o ha caducado.' },
  meta: {},
};

const adapter: AxiosAdapter = (config: InternalAxiosRequestConfig) => {
  const method = (config.method ?? 'get') as 'get' | 'post';
  calls.push({ method, url: config.url ?? '' });
  const reply = replies[method];
  if (reply === 'pending') return new Promise<AxiosResponse>(() => {});
  return Promise.resolve({
    status: reply.status,
    statusText: '',
    headers: {},
    config,
    data: reply.body,
  });
};

const posts = () => calls.filter((c) => c.method === 'post');

/**
 * Página pública del enlace del recordatorio (H-54): carga la cita sin cambiar nada y solo
 * ejecuta la acción al pulsar el botón.
 */

const link = (action: AppointmentLink['action']): AppointmentLink => ({
  action,
  appointmentDate: '2031-03-07',
  startTime: '09:05:00',
  serviceName: 'Diseño de cejas',
  employeeName: 'Ana Gil',
  organizationName: 'More Than Brows',
});

let router: Router;

async function mountAt(url: string) {
  router = createRouter({ history: createMemoryHistory(), routes: appRouter.getRoutes() });
  await router.push(url);
  const wrapper = mount(AppointmentLinkPage, { global: { plugins: [router, i18n] } });
  return wrapper;
}

beforeEach(() => {
  localStorage.clear();
  setActivePinia(createPinia());
  calls.length = 0;
  replies = { get: 'pending', post: 'pending' };
  apiClient.defaults.adapter = adapter;
});

afterEach(() => {
  apiClient.defaults.adapter = originalAdapter;
});

describe('AppointmentLinkPage', () => {
  it('la ruta /cita/enlace es pública y se llama appointment-link', () => {
    const route = appRouter.resolve('/cita/enlace?token=abc');

    expect(route.name).toBe('appointment-link');
    expect(route.meta.requiresAuth).toBeFalsy();
  });

  it('mientras carga muestra el texto de carga', async () => {
    replies.get = 'pending';

    const wrapper = await mountAt('/cita/enlace?token=abc');

    expect(wrapper.text()).toContain('Cargando tu cita');
    expect(wrapper.find('button').exists()).toBe(false);
  });

  it('al cargar pide el enlace con el token de la URL y no ejecuta nada', async () => {
    replies.get = { status: 200, body: okBody(link('cancel')) };

    const wrapper = await mountAt('/cita/enlace?token=abc');
    await flushPromises();

    expect(calls).toEqual([{ method: 'get', url: '/api/v1/appointment-links/abc' }]);
    expect(wrapper.text()).toContain('More Than Brows');
    expect(wrapper.text()).toContain('07/03/2031');
    expect(wrapper.text()).toContain('09:05');
    expect(wrapper.text()).toContain('Diseño de cejas');
    expect(wrapper.text()).toContain('Ana Gil');
  });

  it.each([
    ['cancel', 'Cancelar cita'],
    ['confirm', 'Confirmar asistencia'],
  ] as const)('con un enlace de %s muestra un único botón «%s»', async (action, label) => {
    replies.get = { status: 200, body: okBody(link(action)) };

    const wrapper = await mountAt('/cita/enlace?token=abc');
    await flushPromises();

    const buttons = wrapper.findAll('button');
    expect(buttons).toHaveLength(1);
    expect(buttons[0]!.text()).toBe(label);
  });

  it('al pulsar Confirmar ejecuta el enlace y muestra el resultado sin botón', async () => {
    replies.get = { status: 200, body: okBody(link('confirm')) };
    replies.post = { status: 200, body: okBody(link('confirm')) };

    const wrapper = await mountAt('/cita/enlace?token=abc');
    await flushPromises();
    await wrapper.find('button').trigger('click');
    await flushPromises();

    expect(posts()).toEqual([{ method: 'post', url: '/api/v1/appointment-links/abc' }]);
    expect(wrapper.text()).toContain(i18n.global.t('appointmentLink.confirmed'));
    expect(wrapper.find('button').exists()).toBe(false);
  });

  it('al pulsar Cancelar muestra que la cita se ha cancelado', async () => {
    replies.get = { status: 200, body: okBody(link('cancel')) };
    replies.post = { status: 200, body: okBody(link('cancel')) };

    const wrapper = await mountAt('/cita/enlace?token=abc');
    await flushPromises();
    await wrapper.find('button').trigger('click');
    await flushPromises();

    expect(wrapper.text()).toContain(i18n.global.t('appointmentLink.cancelled'));
    expect(wrapper.text()).not.toContain(i18n.global.t('appointmentLink.confirmed'));
  });

  it('mientras se envía, el botón queda desactivado y un segundo clic no repite la acción', async () => {
    replies.get = { status: 200, body: okBody(link('cancel')) };
    replies.post = 'pending';

    const wrapper = await mountAt('/cita/enlace?token=abc');
    await flushPromises();
    const button = wrapper.find('button');
    await button.trigger('click');
    await button.trigger('click');

    expect(posts()).toHaveLength(1);
    expect(button.attributes('disabled')).toBeDefined();
  });

  it('un enlace no válido al cargar muestra el aviso y ningún botón', async () => {
    replies.get = { status: 400, body: invalidBody };

    const wrapper = await mountAt('/cita/enlace?token=caducado');
    await flushPromises();

    expect(wrapper.text()).toContain('Este enlace ya no es válido.');
    expect(wrapper.find('button').exists()).toBe(false);
  });

  it('un enlace que deja de valer al pulsar muestra el aviso', async () => {
    replies.get = { status: 200, body: okBody(link('confirm')) };
    replies.post = { status: 400, body: invalidBody };

    const wrapper = await mountAt('/cita/enlace?token=abc');
    await flushPromises();
    await wrapper.find('button').trigger('click');
    await flushPromises();

    expect(wrapper.text()).toContain('Este enlace ya no es válido.');
    expect(wrapper.find('button').exists()).toBe(false);
  });

  it('sin token en la URL muestra el aviso sin llamar a la API', async () => {
    const wrapper = await mountAt('/cita/enlace');
    await flushPromises();

    expect(calls).toEqual([]);
    expect(wrapper.text()).toContain('Este enlace ya no es válido.');
  });

  it('otro error muestra el error genérico, no el de enlace no válido', async () => {
    replies.get = {
      status: 500,
      body: {
        success: false,
        data: null,
        error: { code: 'GEN_INTERNAL_ERROR', message: 'Error.' },
        meta: {},
      },
    };

    const wrapper = await mountAt('/cita/enlace?token=abc');
    await flushPromises();

    expect(wrapper.text()).toContain(i18n.global.t('common.errorUnexpected'));
    expect(wrapper.text()).not.toContain('Este enlace ya no es válido.');
  });
});
