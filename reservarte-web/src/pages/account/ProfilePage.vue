<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { Banner } from '@components/ui/banner';
import { PageTitle } from '@components/ui/page-title';
import { Button } from '@components/ui/button';
import { Text } from '@components/ui/text';
import { ApiRequestError } from '@lib/api/request';
import { useAuthStore } from '@stores/authStore';
import { useUiStore } from '@stores/uiStore';
import { getAccountProfile, updateAccountProfile } from '@features/account/api/account.api';
import ProfileForm from '@features/account/components/ProfileForm.vue';
import type { AccountProfile } from '@features/account/types/account.types';
import type { ProfileFormValues } from '@features/account/validation/profile.schema';
import ArrowLeftIcon from '@assets/icons/arrow-left.svg';
import logo from '@assets/images/Logo_Recto_More_Than_Brows_SIN_fondo.png';

/**
 * Mis datos (H-71): ver y editar nombre, apellidos y teléfono de la propia
 * cuenta. El email es solo lectura. Sin diseño propio en Figma: el patrón de
 * las fichas.
 */

const { t } = useI18n();
const router = useRouter();
const ui = useUiStore();
const authStore = useAuthStore();

const profile = ref<AccountProfile | null>(null);
const loadState = ref<'loading' | 'ready' | 'failed'>('loading');
const busy = ref(false);
const serverErrors = ref<Partial<Record<keyof ProfileFormValues, string>>>();

const initial = computed<ProfileFormValues | null>(() =>
  profile.value
    ? {
        firstName: profile.value.firstName,
        lastName: profile.value.lastName,
        phone: profile.value.phone ?? '',
      }
    : null
);

async function load() {
  loadState.value = 'loading';
  try {
    profile.value = await getAccountProfile();
    loadState.value = 'ready';
  } catch {
    loadState.value = 'failed';
  }
}

onMounted(load);

async function save(values: ProfileFormValues) {
  busy.value = true;
  serverErrors.value = undefined;
  try {
    const saved = await updateAccountProfile({
      firstName: values.firstName.trim(),
      lastName: values.lastName.trim(),
      phone: values.phone?.trim() || null,
    });
    profile.value = saved;
    // Para que el nombre nuevo se vea en el resto de la app.
    const user = authStore.user;
    if (user && (user.firstName !== saved.firstName || user.lastName !== saved.lastName)) {
      authStore.user = { ...user, firstName: saved.firstName, lastName: saved.lastName };
    }
    ui.addToast(t('account.profile.done'), 'success');
  } catch (err) {
    if (err instanceof ApiRequestError) {
      if (err.code === 'GEN_VALIDATION_FAILED' && err.details.some((d) => d.field)) {
        serverErrors.value = Object.fromEntries(
          err.details.filter((d) => d.field).map((d) => [d.field, d.message])
        );
        return;
      }
      if (err.code === 'GEN_FORBIDDEN') {
        ui.addToast(err.message, 'error');
        return;
      }
    }
    ui.addToast(t('account.profile.errors.save'), 'error');
  } finally {
    busy.value = false;
  }
}
</script>

<template>
  <div class="flex w-full flex-col items-center">
    <Banner :logo-src="logo" logo-alt="More Than Brows" />
    <main class="flex w-full max-w-[393px] flex-col md:max-w-[600px] xl:max-w-[800px]">
      <PageTitle :label="t('account.profile.title')" />

      <div class="flex items-center px-7 py-[18px]">
        <Button size="sm" variant="primary" @click="router.push({ name: 'account' })">
          <template #icon-start><ArrowLeftIcon class="h-4 w-4" aria-hidden="true" /></template>
          {{ t('ui.list.back') }}
        </Button>
      </div>

      <div class="flex flex-col px-[22px] pb-10">
        <Text
          v-if="loadState === 'loading'"
          size="paragraph"
          role="status"
          class="py-8 text-center"
        >
          {{ t('ui.list.loading') }}
        </Text>
        <div
          v-else-if="loadState === 'failed' || !initial || !profile"
          role="alert"
          class="flex flex-col items-center gap-4 py-8"
        >
          <Text size="paragraph" class="text-center">{{ t('account.profile.errors.load') }}</Text>
          <Button size="sm" variant="secondary" @click="load">{{ t('ui.list.retry') }}</Button>
        </div>
        <ProfileForm
          v-else
          :initial="initial"
          :email="profile.email"
          :busy="busy"
          :server-errors="serverErrors"
          @submit="save"
        />
      </div>
    </main>
  </div>
</template>
