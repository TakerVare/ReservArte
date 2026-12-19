<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { Banner } from '@components/ui/banner';
import { PageTitle } from '@components/ui/page-title';
import { Button } from '@components/ui/button';
import { Text } from '@components/ui/text';
import { ApiRequestError } from '@lib/api/request';
import { useUiStore } from '@stores/uiStore';
import { changePassword, getAccountProfile } from '@features/account/api/account.api';
import ChangePasswordForm from '@features/account/components/ChangePasswordForm.vue';
import type { AccountProfile } from '@features/account/types/account.types';
import type { ChangePasswordFormValues } from '@features/account/validation/change-password.schema';
import ArrowLeftIcon from '@assets/icons/arrow-left.svg';
import logo from '@assets/images/Logo_Recto_More_Than_Brows_SIN_fondo.png';

/**
 * Configuración de la cuenta (1an3ckthc99): primera sección, «Contraseña».
 * Cada sección es un bloque `<section>` propio; la siguiente («Seguridad en dos
 * pasos») se añade debajo con el mismo patrón. La sesión actual sigue tras
 * cambiar la contraseña: la API cierra solo las demás.
 */

const { t } = useI18n();
const router = useRouter();
const ui = useUiStore();

const profile = ref<AccountProfile | null>(null);
const loadState = ref<'loading' | 'ready' | 'failed'>('loading');
const busy = ref(false);
const resetKey = ref(0);
const serverErrors = ref<Partial<Record<'currentPassword' | 'newPassword', string>>>();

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

async function savePassword(values: ChangePasswordFormValues) {
  busy.value = true;
  serverErrors.value = undefined;
  try {
    await changePassword({
      currentPassword: values.currentPassword,
      newPassword: values.newPassword,
    });
    resetKey.value += 1;
    ui.addToast(t('account.settings.password.done'), 'success');
  } catch (err) {
    if (err instanceof ApiRequestError) {
      if (err.code === 'GEN_VALIDATION_FAILED') {
        const fields = err.details.filter(
          (d) => d.field === 'currentPassword' || d.field === 'newPassword'
        );
        if (fields.length) {
          serverErrors.value = Object.fromEntries(fields.map((d) => [d.field, d.message]));
          return;
        }
      }
      if (err.code === 'AUTH_PASSWORD_NOT_SET') {
        ui.addToast(t('account.settings.password.errors.notSet'), 'error');
        return;
      }
    }
    ui.addToast(t('account.settings.password.errors.save'), 'error');
  } finally {
    busy.value = false;
  }
}
</script>

<template>
  <div class="flex w-full flex-col items-center">
    <Banner :logo-src="logo" logo-alt="More Than Brows" />
    <main class="flex w-full max-w-[393px] flex-col md:max-w-[600px] xl:max-w-[800px]">
      <PageTitle :label="t('account.settings.title')" />

      <div class="flex items-center px-7 py-[18px]">
        <Button size="sm" variant="primary" @click="router.push({ name: 'account' })">
          <template #icon-start><ArrowLeftIcon class="h-4 w-4" aria-hidden="true" /></template>
          {{ t('ui.list.back') }}
        </Button>
      </div>

      <div class="flex flex-col gap-8 px-[22px] pb-10">
        <Text
          v-if="loadState === 'loading'"
          size="paragraph"
          role="status"
          class="py-8 text-center"
        >
          {{ t('ui.list.loading') }}
        </Text>
        <div
          v-else-if="loadState === 'failed' || !profile"
          role="alert"
          class="flex flex-col items-center gap-4 py-8"
        >
          <Text size="paragraph" class="text-center">
            {{ t('account.settings.password.errors.load') }}
          </Text>
          <Button size="sm" variant="secondary" @click="load">{{ t('ui.list.retry') }}</Button>
        </div>
        <template v-else>
          <section aria-labelledby="settings-password-title" class="flex flex-col gap-4">
            <Text id="settings-password-title" as="h2" size="h3" class="py-2.5">
              {{ t('account.settings.password.title') }}
            </Text>
            <ChangePasswordForm
              v-if="profile.hasPassword"
              :busy="busy"
              :reset-key="resetKey"
              :server-errors="serverErrors"
              @submit="savePassword"
            />
            <Text v-else size="paragraph">{{ t('account.settings.password.socialOnly') }}</Text>
          </section>
        </template>
      </div>
    </main>
  </div>
</template>
