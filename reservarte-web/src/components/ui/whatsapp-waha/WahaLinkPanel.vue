<script setup lang="ts">
import { computed, onMounted, onBeforeUnmount, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { Button } from '@components/ui/button';
import { Text } from '@components/ui/text';
import { ApiRequestError } from '@lib/api/request';
import { getWahaQr, getWahaStatus, startWahaSession } from '@features/whatsapp/api/whatsapp.api';
import type { WahaSessionState } from '@features/whatsapp/types/whatsapp.types';

/**
 * Vinculación del número del centro con WAHA (H-51, H-70): la sesión es siempre la del
 * servidor del centro, sin pedir nombre. Con `waiting_qr` muestra el QR y sondea el estado
 * cada 3 s hasta `connected` o 2 minutos; el sondeo se detiene al salir de la pantalla.
 */
const POLL_INTERVAL_MS = 3000;
const POLL_TIMEOUT_MS = 120000;

const { t } = useI18n();

const status = ref<WahaSessionState | null>(null);
const qr = ref<string | null>(null);
const busy = ref(false);
const errorKey = ref<string | null>(null);
const timedOut = ref(false);

let timer: ReturnType<typeof setInterval> | null = null;
let startedAt = 0;
let disposed = false;

function stopPolling() {
  if (timer !== null) {
    clearInterval(timer);
    timer = null;
  }
}

function handleError(err: unknown) {
  stopPolling();
  if (err instanceof ApiRequestError && err.code === 'ORG_WHATSAPP_NO_WAHA_SERVER') {
    errorKey.value = 'settings.whatsapp.waha.errors.noServer';
  } else if (err instanceof ApiRequestError && err.code === 'ORG_WHATSAPP_UNAVAILABLE') {
    errorKey.value = 'settings.whatsapp.waha.errors.unavailable';
  } else {
    errorKey.value = 'settings.whatsapp.waha.errors.generic';
  }
}

async function apply(next: WahaSessionState) {
  status.value = next;
  if (next === 'waiting_qr') {
    try {
      const res = await getWahaQr();
      if (!disposed) qr.value = res.qrPngBase64;
    } catch (err) {
      if (!disposed) handleError(err);
    }
  } else {
    qr.value = null;
  }
  if (next === 'connected' || next === 'disconnected' || next === 'not_configured') {
    stopPolling();
  }
}

async function refresh() {
  try {
    const res = await getWahaStatus();
    if (disposed) return;
    errorKey.value = null;
    const wasWaiting = status.value === 'waiting_qr' && qr.value !== null;
    if (res.status === 'waiting_qr' && wasWaiting) return;
    await apply(res.status);
  } catch (err) {
    if (!disposed) handleError(err);
  }
}

function startPolling() {
  stopPolling();
  timedOut.value = false;
  startedAt = Date.now();
  timer = setInterval(() => {
    if (Date.now() - startedAt >= POLL_TIMEOUT_MS) {
      stopPolling();
      timedOut.value = true;
      return;
    }
    void refresh();
  }, POLL_INTERVAL_MS);
}

async function link() {
  busy.value = true;
  errorKey.value = null;
  try {
    const res = await startWahaSession();
    if (disposed) return;
    await apply(res.status);
    if (res.status === 'starting' || res.status === 'waiting_qr') startPolling();
  } catch (err) {
    if (!disposed) handleError(err);
  } finally {
    busy.value = false;
  }
}

onMounted(async () => {
  try {
    const res = await getWahaStatus();
    if (disposed) return;
    await apply(res.status);
    if (res.status === 'starting' || res.status === 'waiting_qr') startPolling();
  } catch (err) {
    if (!disposed) handleError(err);
  }
});

onBeforeUnmount(() => {
  disposed = true;
  stopPolling();
});

const statusLabel = computed(() => {
  if (!status.value) return t('ui.list.loading');
  const key = status.value === 'not_configured' ? 'notLinked' : status.value;
  return t(`settings.whatsapp.waha.status.${key}`);
});
const canLink = computed(
  () => status.value === 'not_configured' || status.value === 'disconnected' || timedOut.value
);
const showButton = computed(() => canLink.value && errorKey.value === null);
</script>

<template>
  <div class="flex w-full flex-col gap-3">
    <Text as="h3" size="h3" class="py-2.5">{{ t('settings.whatsapp.waha.title') }}</Text>
    <Text size="paragraph" role="status">{{ statusLabel }}</Text>
    <img
      v-if="status === 'waiting_qr' && qr"
      :src="`data:image/png;base64,${qr}`"
      :alt="t('settings.whatsapp.waha.qrAlt')"
      class="h-56 w-56 self-center"
    />
    <Text v-if="status === 'waiting_qr' && qr" size="paragraph">
      {{ t('settings.whatsapp.waha.scanHelp') }}
    </Text>
    <Text v-if="timedOut" size="paragraph" role="alert">
      {{ t('settings.whatsapp.waha.timedOut') }}
    </Text>
    <Text v-if="errorKey" size="paragraph" role="alert">{{ t(errorKey) }}</Text>
    <Button v-if="showButton" size="sm" variant="primary" :disabled="busy" @click="link">
      {{ t('settings.whatsapp.waha.link') }}
    </Button>
  </div>
</template>
