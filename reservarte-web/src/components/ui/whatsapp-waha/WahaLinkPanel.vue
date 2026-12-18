<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { Button } from '@components/ui/button';
import { Text } from '@components/ui/text';
import { ApiRequestError } from '@lib/api/request';
import { getWahaQr, getWahaStatus, startWahaSession } from '@features/whatsapp/api/whatsapp.api';
import type { WahaSessionState, WahaStatus } from '@features/whatsapp/types/whatsapp.types';

/**
 * Vinculación del número del centro con WAHA (H-70): la sesión es siempre la del
 * servidor del centro, no se pide ningún nombre. Con `waiting_qr` muestra el QR
 * (se renueva en cada vuelta, WhatsApp lo rota) y sondea el estado cada 3 s hasta
 * `connected` o 2 minutos. Cualquier error detiene el sondeo y deja el aviso y el
 * botón para reintentar; el sondeo también se detiene al salir de la pantalla.
 */
const POLL_INTERVAL_MS = 3000;
const POLL_TIMEOUT_MS = 2 * 60 * 1000;

const { t } = useI18n();

const status = ref<WahaSessionState | null>(null);
const qr = ref<string | null>(null);
const noticeKey = ref<string | null>(null);
const polling = ref(false);
const busy = ref(false);

let timer: ReturnType<typeof setTimeout> | undefined;
let deadline = 0;
// Se incrementa al parar o reiniciar: las respuestas de una vuelta anterior se descartan.
let generation = 0;
let disposed = false;

const connected = computed(() => status.value === 'connected');
const showButton = computed(() => !connected.value && !polling.value);
const statusLabel = computed(() => {
  if (status.value === 'connected') return t('settings.whatsapp.waha.status.connected');
  if (status.value === 'waiting_qr') return t('settings.whatsapp.waha.status.waitingQr');
  if (status.value === 'starting') return t('settings.whatsapp.waha.status.starting');
  if (status.value === 'disconnected') return t('settings.whatsapp.waha.status.disconnected');
  return t('settings.whatsapp.waha.status.notConfigured');
});

function stopPolling() {
  generation += 1;
  clearTimeout(timer);
  timer = undefined;
  polling.value = false;
}

function fail(err: unknown) {
  stopPolling();
  qr.value = null;
  const code = err instanceof ApiRequestError ? err.code : '';
  if (code === 'ORG_WHATSAPP_NO_WAHA_SERVER') noticeKey.value = 'noWahaServer';
  else if (code === 'ORG_WHATSAPP_UNAVAILABLE') noticeKey.value = 'unavailable';
  else noticeKey.value = 'generic';
}

/** Aplica el estado recibido; devuelve true si hay que seguir sondeando. */
async function apply(result: WahaStatus, gen: number): Promise<boolean> {
  status.value = result.status;
  if (result.status === 'waiting_qr') {
    const png = await getWahaQr();
    if (gen !== generation || disposed) return false;
    qr.value = png.qrPngBase64;
    return true;
  }
  qr.value = null;
  return result.status === 'starting';
}

function schedule(gen: number) {
  timer = setTimeout(() => void tick(gen), POLL_INTERVAL_MS);
}

async function tick(gen: number) {
  if (gen !== generation || disposed) return;
  if (Date.now() >= deadline) {
    stopPolling();
    qr.value = null;
    noticeKey.value = 'expired';
    return;
  }
  try {
    const result = await getWahaStatus();
    if (gen !== generation || disposed) return;
    const keep = await apply(result, gen);
    if (gen !== generation || disposed) return;
    if (!keep) {
      stopPolling();
      return;
    }
    schedule(gen);
  } catch (err) {
    if (gen === generation && !disposed) fail(err);
  }
}

function beginPolling(gen: number) {
  polling.value = true;
  deadline = Date.now() + POLL_TIMEOUT_MS;
  schedule(gen);
}

/** Aplica un estado inicial (arranque o montaje) y arranca el sondeo si procede. */
async function settle(request: () => Promise<WahaStatus>) {
  stopPolling();
  const gen = generation;
  try {
    const result = await request();
    if (gen !== generation || disposed) return;
    const keep = await apply(result, gen);
    if (gen !== generation || disposed) return;
    if (keep) beginPolling(gen);
  } catch (err) {
    if (gen === generation && !disposed) fail(err);
  }
}

async function link() {
  noticeKey.value = null;
  busy.value = true;
  try {
    await settle(startWahaSession);
  } finally {
    busy.value = false;
  }
}

onMounted(() => void settle(getWahaStatus));

onBeforeUnmount(() => {
  disposed = true;
  stopPolling();
});
</script>

<template>
  <div class="flex w-full flex-col gap-3" data-testid="waha-link-panel">
    <Text as="h3" size="h3" class="py-2.5">{{ t('settings.whatsapp.waha.title') }}</Text>
    <Text size="paragraph" role="status">{{ statusLabel }}</Text>
    <img
      v-if="qr"
      :src="`data:image/png;base64,${qr}`"
      :alt="t('settings.whatsapp.waha.qrAlt')"
      class="h-auto w-64 max-w-full self-center"
    />
    <Text v-if="qr" size="paragraph">{{ t('settings.whatsapp.waha.qrHelp') }}</Text>
    <Text v-if="noticeKey" size="paragraph" role="alert">
      {{ t(`settings.whatsapp.waha.errors.${noticeKey}`) }}
    </Text>
    <div v-if="showButton">
      <Button size="sm" variant="primary" :disabled="busy" @click="link">
        {{ t('settings.whatsapp.waha.link') }}
      </Button>
    </div>
  </div>
</template>
