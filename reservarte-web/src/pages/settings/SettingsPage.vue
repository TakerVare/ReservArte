<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { Banner } from '@components/ui/banner';
import { PageTitle } from '@components/ui/page-title';
import { Button } from '@components/ui/button';
import { Text } from '@components/ui/text';
import { SettingsForm } from '@components/ui/settings-form';
import { ReminderSettingsForm } from '@components/ui/reminder-settings-form';
import { WhatsAppProviderSwitch } from '@components/ui/whatsapp-provider';
import { WahaLinkPanel } from '@components/ui/whatsapp-waha';
import { MetaCredentialsForm } from '@components/ui/whatsapp-meta';
import { ApiRequestError } from '@lib/api/request';
import { useOrganizationStore } from '@stores/organizationStore';
import { useUiStore } from '@stores/uiStore';
import { useAuthStore } from '@stores/authStore';
import {
  getReminderConfigurations,
  updateReminderConfiguration,
} from '@features/reminders/api/reminders.api';
import { getWhatsAppSettings, updateWhatsAppSettings } from '@features/whatsapp/api/whatsapp.api';
import type { WhatsAppProvider, WhatsAppSettings } from '@features/whatsapp/types/whatsapp.types';
import type { MetaCredentialsFormValues } from '@features/whatsapp/validation/meta-credentials.schema';
import type { ReminderConfiguration } from '@features/reminders/types/reminder.types';
import type { ReminderSettingsFormValues } from '@features/reminders/validation/reminder-settings.schema';
import type { SettingsFormValues } from '@features/organization/validation/settings.schema';
import ArrowLeftIcon from '@assets/icons/arrow-left.svg';
import logo from '@assets/images/Logo_Recto_More_Than_Brows_SIN_fondo.png';

/**
 * Configuración del centro (RA-869f6r71x), para Admin y Manager: zona horaria,
 * umbral de cancelación y máximo de no presentaciones. Sin diseño propio en
 * Figma: el patrón de las fichas. Quién puede guardar lo decide la API (403).
 */

const { t } = useI18n();
const router = useRouter();
const ui = useUiStore();
const organization = useOrganizationStore();
const authStore = useAuthStore();

const loadState = ref<'loading' | 'ready' | 'failed'>('loading');
const busy = ref(false);
const serverErrors = ref<Partial<Record<keyof SettingsFormValues, string>>>();

const initial = computed<SettingsFormValues | null>(() =>
  organization.settings
    ? {
        timeZone: organization.settings.timeZone,
        cancellationHoursThreshold: organization.settings.cancellationHoursThreshold,
        maxNoShowsBeforeBlock: organization.settings.maxNoShowsBeforeBlock,
      }
    : null
);

// Siempre se vuelve a pedir: otra persona del centro puede haberla cambiado.
async function load() {
  loadState.value = 'loading';
  try {
    await organization.load();
    loadState.value = 'ready';
  } catch {
    loadState.value = 'failed';
  }
}

// Recordatorios: solo el primero de canal email (WhatsApp y varios, fuera de alcance).
const emailReminder = ref<ReminderConfiguration | null>(null);
const remindersFailed = ref(false);
const reminderBusy = ref(false);
const reminderServerErrors = ref<Partial<Record<keyof ReminderSettingsFormValues, string>>>();

const reminderInitial = computed<ReminderSettingsFormValues | null>(() =>
  emailReminder.value
    ? {
        isActive: emailReminder.value.isActive,
        hoursBeforeAppointment: emailReminder.value.hoursBeforeAppointment,
      }
    : null
);

async function loadReminders() {
  remindersFailed.value = false;
  try {
    const items = await getReminderConfigurations();
    emailReminder.value =
      items
        .filter((r) => r.channel === 'email')
        .sort((a, b) => a.reminderOrder - b.reminderOrder)[0] ?? null;
  } catch {
    remindersFailed.value = true;
  }
}

// WhatsApp: solo Admin (la API responde 403 al resto).
const isAdmin = computed(() => authStore.user?.rol === 'Admin');
const whatsapp = ref<WhatsAppSettings | null>(null);
const whatsappFailed = ref(false);
const whatsappBusy = ref(false);

async function loadWhatsApp() {
  whatsappFailed.value = false;
  try {
    whatsapp.value = await getWhatsAppSettings();
  } catch {
    whatsappFailed.value = true;
  }
}

async function saveWhatsApp(provider: WhatsAppProvider, acceptWahaRisk: boolean) {
  const current = whatsapp.value;
  if (!current) return;
  whatsappBusy.value = true;
  try {
    whatsapp.value = await updateWhatsAppSettings({
      provider,
      metaPhoneNumberId: current.metaPhoneNumberId,
      metaAccessToken: null,
      acceptWahaRisk,
    });
    ui.addToast(t('settings.whatsapp.done'), 'success');
  } catch (err) {
    if (err instanceof ApiRequestError && err.code === 'ORG_WHATSAPP_NO_WAHA_SERVER') {
      ui.addToast(t('settings.whatsapp.errors.noWahaServer'), 'error');
    } else if (err instanceof ApiRequestError && err.code === 'GEN_FORBIDDEN') {
      ui.addToast(err.message, 'error');
    } else {
      ui.addToast(t('settings.whatsapp.errors.save'), 'error');
    }
  } finally {
    whatsappBusy.value = false;
  }
}

// Meta elegido en el conmutador pero aún sin guardar: el formulario hace el PUT.
const metaPicked = ref(false);
const showMetaForm = computed(
  () => !!whatsapp.value && (metaPicked.value || whatsapp.value.provider === 'meta')
);
const metaServerErrors = ref<Partial<Record<keyof MetaCredentialsFormValues, string>>>();

async function saveMeta(values: MetaCredentialsFormValues) {
  whatsappBusy.value = true;
  metaServerErrors.value = undefined;
  try {
    whatsapp.value = await updateWhatsAppSettings({
      provider: 'meta',
      metaPhoneNumberId: values.metaPhoneNumberId,
      metaAccessToken: values.metaAccessToken || null,
      acceptWahaRisk: false,
    });
    ui.addToast(t('settings.whatsapp.meta.done'), 'success');
  } catch (err) {
    if (err instanceof ApiRequestError) {
      if (err.code === 'GEN_VALIDATION_FAILED' && err.details.some((d) => d.field)) {
        metaServerErrors.value = Object.fromEntries(
          err.details.filter((d) => d.field).map((d) => [d.field, d.message])
        );
        return;
      }
      if (err.code === 'GEN_FORBIDDEN') {
        ui.addToast(err.message, 'error');
        return;
      }
    }
    ui.addToast(t('settings.whatsapp.meta.errors.save'), 'error');
  } finally {
    whatsappBusy.value = false;
  }
}

onMounted(() => {
  load();
  loadReminders();
  if (isAdmin.value) loadWhatsApp();
});

async function saveReminder(values: ReminderSettingsFormValues) {
  const current = emailReminder.value;
  if (!current) return;
  reminderBusy.value = true;
  reminderServerErrors.value = undefined;
  try {
    emailReminder.value = await updateReminderConfiguration(current.id, {
      hoursBeforeAppointment: values.hoursBeforeAppointment,
      channel: current.channel,
      isActive: values.isActive,
      allowedSendStartTime: current.allowedSendStartTime,
      allowedSendEndTime: current.allowedSendEndTime,
    });
    ui.addToast(t('settings.reminders.done'), 'success');
  } catch (err) {
    if (err instanceof ApiRequestError) {
      if (err.code === 'GEN_VALIDATION_FAILED' && err.details.some((d) => d.field)) {
        reminderServerErrors.value = Object.fromEntries(
          err.details.filter((d) => d.field).map((d) => [d.field, d.message])
        );
        return;
      }
      if (err.code === 'GEN_FORBIDDEN') {
        ui.addToast(err.message, 'error');
        return;
      }
    }
    ui.addToast(t('settings.reminders.errors.save'), 'error');
  } finally {
    reminderBusy.value = false;
  }
}

async function save(values: SettingsFormValues) {
  busy.value = true;
  serverErrors.value = undefined;
  try {
    await organization.save(values);
    ui.addToast(t('settings.done'), 'success');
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
    ui.addToast(t('settings.errors.save'), 'error');
  } finally {
    busy.value = false;
  }
}
</script>

<template>
  <div class="flex w-full flex-col items-center">
    <Banner :logo-src="logo" logo-alt="More Than Brows" />
    <main class="flex w-full max-w-[393px] flex-col md:max-w-[600px] xl:max-w-[800px]">
      <PageTitle :label="t('settings.title')" />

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
          v-else-if="loadState === 'failed' || !initial"
          role="alert"
          class="flex flex-col items-center gap-4 py-8"
        >
          <Text size="paragraph" class="text-center">{{ t('settings.errors.load') }}</Text>
          <Button size="sm" variant="secondary" @click="load">{{ t('settings.retry') }}</Button>
        </div>
        <SettingsForm
          v-else
          :initial="initial"
          :busy="busy"
          :server-errors="serverErrors"
          @submit="save"
        />
        <template v-if="loadState === 'ready' && initial">
          <Text v-if="remindersFailed" size="paragraph" role="alert" class="py-8 text-center">
            {{ t('settings.reminders.errors.load') }}
          </Text>
          <ReminderSettingsForm
            v-else-if="reminderInitial"
            class="pt-6"
            :initial="reminderInitial"
            :busy="reminderBusy"
            :server-errors="reminderServerErrors"
            @submit="saveReminder"
          />
          <div v-else class="flex flex-col gap-6 pt-6">
            <Text as="h2" size="h3" class="py-2.5">{{ t('settings.reminders.legend') }}</Text>
            <Text size="paragraph">{{ t('settings.reminders.none') }}</Text>
          </div>
          <template v-if="isAdmin">
            <Text v-if="whatsappFailed" size="paragraph" role="alert" class="py-8 text-center">
              {{ t('settings.whatsapp.errors.load') }}
            </Text>
            <WhatsAppProviderSwitch
              v-else-if="whatsapp"
              class="pt-6"
              :settings="whatsapp"
              :busy="whatsappBusy"
              @submit="saveWhatsApp"
              @meta-picked="metaPicked = $event"
            />
            <MetaCredentialsForm
              v-if="showMetaForm && whatsapp"
              class="pt-6"
              :settings="whatsapp"
              :busy="whatsappBusy"
              :server-errors="metaServerErrors"
              @submit="saveMeta"
            />
            <WahaLinkPanel v-if="whatsapp?.provider === 'waha'" class="pt-6" />
          </template>
        </template>
      </div>
    </main>
  </div>
</template>
