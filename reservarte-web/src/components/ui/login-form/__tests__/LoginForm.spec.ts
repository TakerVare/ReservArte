import { describe, expect, it, vi } from 'vitest';
import { flushPromises, mount } from '@vue/test-utils';
import LoginForm from '../LoginForm.vue';

function mountForm() {
  return mount(LoginForm, {
    props: { forgotPasswordTo: '/forgot-password' },
    global: { stubs: { RouterLink: { template: '<a><slot /></a>' } } },
  });
}

describe('LoginForm', () => {
  it('con los campos vacíos no emite submit y muestra los dos errores', async () => {
    const wrapper = mountForm();

    await wrapper.find('form').trigger('submit');
    await vi.waitFor(() => expect(wrapper.findAll('[role="alert"]')).toHaveLength(2));
    await flushPromises();

    expect(wrapper.emitted('submit')).toBeUndefined();
    const alerts = wrapper.findAll('[role="alert"]').map((a) => a.text());
    expect(alerts).toContain('El email es obligatorio.');
    expect(alerts).toContain('La contraseña es obligatoria.');
  });

  it('con datos válidos emite submit una vez con email y contraseña', async () => {
    const wrapper = mountForm();

    await wrapper.find('#login-email').setValue('ana@example.com');
    await wrapper.find('#login-password').setValue('secreta');
    await wrapper.find('form').trigger('submit');
    await vi.waitFor(() => expect(wrapper.emitted('submit')).toHaveLength(1));

    expect(wrapper.emitted('submit')).toHaveLength(1);
    expect(wrapper.emitted('submit')![0]).toEqual([
      { email: 'ana@example.com', password: 'secreta' },
    ]);
  });
});
