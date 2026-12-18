<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { ConfirmDialog } from '@components/ui/confirm-dialog';
import { Select, type SelectOption } from '@components/ui/select';
import { Text } from '@components/ui/text';
import { formatDateSpain } from '@lib/utils/date.utils';
import type { WhatsAppProvider, WhatsAppSettings } from '@features/whatsapp/types/whatsapp.types';

/**
 * Selector del proveedor de WhatsApp del centro (H-51, H-70). Al pasar a WAHA pide
 * aceptar el riesgo antes de emitir `submit`. Elegir Meta (si no es el guardado) no
 * guarda: emite `metaPicked(true)` para que se muestre el formulario de credenciales,
 * que guarda con el identificador y el token juntos; mientras tanto el selector
 * se queda en Meta, también si ese guardado falla. Presentacional: guarda quien lo usa;
 * si el guardado falla (`busy` vuelve a false sin cambiar `settings`), el selector
 * vuelve al valor guardado (salvo con Meta pendiente).
 */
const props = withDefaults(defineProps<{ settings: WhatsAppSettings; busy?: boolean }>(), {
  busy: false,
});

const emit = defineEmits<{
  submit: [provider: WhatsAppProvider, acceptWahaRisk: boolean];
  metaPicked: [picked: boolean];
}>();

const { t } = useI18n();

const selected = ref<string>(props.settings.provider);
const riskOpen = ref(false);
const confirmed = ref(false);

const options = computed<SelectOption[]>(() => [
  { value: 'none', label: t('settings.whatsapp.providers.none') },
  {
    value: 'waha',
    label: t('settings.whatsapp.providers.waha'),
    disabled: !props.settings.wahaServerAssigned,
  },
  { value: 'meta', label: t('settings.whatsapp.providers.meta') },
]);

const acceptedAt = computed(() =>
  props.settings.wahaRiskAcceptedAt
    ? formatDateSpain(new Date(props.settings.wahaRiskAcceptedAt))
    : null
);

function revert() {
  selected.value = props.settings.provider;
}

watch(
  () => props.settings.provider,
  () => revert()
);

watch(
  () => props.busy,
  (busy, was) => {
    if (was && !busy && !metaPending()) revert();
  }
);

/** Meta elegido en el selector pero aún sin guardar: el formulario lo guarda. */
function metaPending() {
  return selected.value === 'meta' && props.settings.provider !== 'meta';
}

watch(selected, (value) => {
  emit('metaPicked', metaPending());
  if (value === props.settings.provider || value === 'meta') return;
  if (value === 'waha') {
    confirmed.value = false;
    riskOpen.value = true;
    return;
  }
  emit('submit', value as WhatsAppProvider, false);
});

watch(riskOpen, (open) => {
  if (!open && !confirmed.value) revert();
});

function confirmRisk() {
  confirmed.value = true;
  riskOpen.value = false;
  emit('submit', 'waha', true);
}
</script>

<template>
  <div class="flex w-full flex-col gap-3">
    <Text as="h2" size="h3" class="py-2.5">{{ t('settings.whatsapp.legend') }}</Text>
    <label
      for="wa-provider"
      class="font-sans text-[18px] font-bold leading-[normal] tracking-[0.01em] text-foreground"
    >
      {{ t('settings.whatsapp.provider') }}
    </label>
    <Select id="wa-provider" v-model="selected" :options="options" :disabled="busy" />
    <Text v-if="!settings.wahaServerAssigned" size="paragraph">
      {{ t('settings.whatsapp.noWahaServer') }}
    </Text>
    <Text v-if="acceptedAt" size="paragraph">
      {{ t('settings.whatsapp.riskAcceptedAt', { date: acceptedAt }) }}
    </Text>
    <ConfirmDialog
      v-model:open="riskOpen"
      :title="t('settings.whatsapp.risk.title')"
      :description="t('settings.whatsapp.risk.description')"
      :confirm-label="t('settings.whatsapp.risk.accept')"
      :cancel-label="t('settings.whatsapp.risk.cancel')"
      @confirm="confirmRisk"
    />
  </div>
</template>
