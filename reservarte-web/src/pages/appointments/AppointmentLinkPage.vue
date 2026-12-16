<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { Banner } from '@components/ui/banner';
import { PageTitle } from '@components/ui/page-title';
import { Button } from '@components/ui/button';
import { Text } from '@components/ui/text';
import { ApiRequestError } from '@lib/api/request';
import {
  getAppointmentLink,
  submitAppointmentLink,
} from '@features/appointments/api/appointment-links.api';
import type { AppointmentLink } from '@features/appointments/types/appointment-link.types';
import logo from '@assets/images/Logo_Recto_More_Than_Brows_SIN_fondo.png';

/**
 * Página pública del enlace del email de recordatorio (H-54): muestra la cita
 * y la acción que el enlace ejecuta (confirmar asistencia o cancelar). La
 * lectura (GET) no cambia nada y la acción (POST) SOLO ocurre al pulsar el
 * botón: los antivirus del correo abren el enlace al recibirlo, así que
 * cargar la página nunca puede ejecutarla.
 */

const { t } = useI18n();
const route = useRoute();

type PageState = 'loading' | 'ready' | 'submitting' | 'done' | 'invalid' | 'error';

const state = ref<PageState>('loading');
const link = ref<AppointmentLink | null>(null);

// Token de la URL: si no es una cadena no vacía, el enlace es inválido sin
// siquiera consultar la API.
const token = computed(() => {
  const raw = route.query.token;
  return typeof raw === 'string' && raw !== '' ? raw : null;
});

// `APT_LINK_INVALID` (enlace caducado o ya usado) → aviso de enlace inválido;
// cualquier otro error → error genérico.
function isInvalidLink(err: unknown): boolean {
  return err instanceof ApiRequestError && err.code === 'APT_LINK_INVALID';
}

// La fecha y la hora son de la zona del centro y no llevan zona: se montan
// como texto directo (dd/MM/yyyy, HH:mm) para que ningún parseo de `Date`
// las desplaza de zona.
const dateLabel = computed(() => {
  if (!link.value) return '';
  const [year, month, day] = link.value.appointmentDate.split('-');
  return `${day}/${month}/${year}`;
});
const timeLabel = computed(() => (link.value ? link.value.startTime.slice(0, 5) : ''));
const centerName = computed(() => link.value?.organizationName ?? '');
const whenLabel = computed(() => {
  if (!link.value) return '';
  return t('appointmentLink.when', {
    date: dateLabel.value,
    time: timeLabel.value,
    service: link.value.serviceName,
    employee: link.value.employeeName,
  });
});
const actionLabel = computed(() =>
  link.value?.action === 'confirm'
    ? t('appointmentLink.confirmAction')
    : t('appointmentLink.cancelAction')
);
const doneMessage = computed(() =>
  link.value?.action === 'confirm' ? t('appointmentLink.confirmed') : t('appointmentLink.cancelled')
);

onMounted(async () => {
  if (!token.value) {
    state.value = 'invalid';
    return;
  }
  try {
    // Cargar el enlace solo lo MUESTRA: nunca se ejecuta la acción aquí.
    link.value = await getAppointmentLink(token.value);
    state.value = 'ready';
  } catch (err) {
    state.value = isInvalidLink(err) ? 'invalid' : 'error';
  }
});

async function onAction() {
  // Un solo clic ejecuta: fuera de `ready` (enviando ya, terminado, enlace
  // inválido) un segundo clic no repite la acción.
  if (state.value !== 'ready' || !link.value || !token.value) return;
  state.value = 'submitting';
  try {
    await submitAppointmentLink(token.value);
    state.value = 'done';
  } catch (err) {
    state.value = isInvalidLink(err) ? 'invalid' : 'error';
  }
}
</script>

<template>
  <div class="flex w-full flex-col items-center">
    <Banner :logo-src="logo" logo-alt="More Than Brows" />
    <main class="flex w-full max-w-[393px] flex-col md:max-w-[600px]">
      <PageTitle :label="t('appointmentLink.title')" />

      <div class="flex flex-col gap-4 px-7 py-8" aria-live="polite">
        <!-- Sin clave: el bloque `appointmentLink` de locales (1an3cktgm66) no
             es modificable desde esta tarea y su `loading` no es este texto. -->
        <Text v-if="state === 'loading'" size="paragraph" class="text-center">
          Cargando tu cita…
        </Text>

        <template v-else-if="state === 'ready' || state === 'submitting'">
          <Text as="h2" size="h3" class="text-center">{{ centerName }}</Text>
          <Text size="paragraph" class="text-center">{{ whenLabel }}</Text>
          <Button :disabled="state === 'submitting'" @click="onAction">
            {{ actionLabel }}
          </Button>
        </template>

        <Text v-else-if="state === 'done'" size="big-message">{{ doneMessage }}</Text>

        <Text v-else-if="state === 'invalid'" size="paragraph" class="text-center">
          {{ t('appointmentLink.invalid') }}
        </Text>

        <Text v-else size="paragraph" class="text-center">
          {{ t('common.errorUnexpected') }}
        </Text>
      </div>
    </main>
  </div>
</template>
