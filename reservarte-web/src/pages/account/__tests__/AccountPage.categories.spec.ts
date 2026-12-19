import { beforeEach, describe, expect, it } from 'vitest';
import { flushPromises, mount } from '@vue/test-utils';
import { createPinia, setActivePinia } from 'pinia';
import { createMemoryHistory, createRouter } from 'vue-router';
import { i18n } from '@/i18n';
import { router as appRouter } from '@/router';
import { useAuthStore } from '@stores/authStore';
import type { UserRole } from '@features/auth/types/auth.types';
import AccountPage from '../AccountPage.vue';

/** «Categorías» del Área de administración: solo Admin y Manager, tras Servicios. */

async function linksAs(rol: UserRole) {
  useAuthStore().login({
    user: { id: 1, email: 'a@b.com', firstName: 'Ana', lastName: 'López', rol },
    accessToken: 'jwt',
  });
  const router = createRouter({ history: createMemoryHistory(), routes: appRouter.getRoutes() });
  await router.push('/cuenta');
  const wrapper = mount(AccountPage, { global: { plugins: [router, i18n] } });
  await flushPromises();
  return wrapper.findAll('a').map((a) => [a.text(), a.attributes('href')]);
}

beforeEach(() => {
  localStorage.clear();
  setActivePinia(createPinia());
});

describe('AccountPage · Categorías', () => {
  it.each(['Admin', 'Manager'] as const)(
    '%s ve «Categorías» justo después de Servicios',
    async (rol) => {
      const links = await linksAs(rol);
      const i = links.findIndex(([text]) => text === 'Servicios');

      expect(links[i + 1]).toEqual(['Categorías', '/categorias']);
    }
  );

  it('una empleada no ve «Categorías»', async () => {
    const links = await linksAs('Employee');

    expect(links.map(([text]) => text)).not.toContain('Categorías');
  });
});
