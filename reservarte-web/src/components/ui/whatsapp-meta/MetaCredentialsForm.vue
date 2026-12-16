<script setup lang="ts">
import { ref, watch } from 'vue';
import { useField, useForm } from 'vee-validate';
import { toTypedSchema } from '@vee-validate/zod';
import { useI18n } from 'vue-i18n';
import { Button } from '@components/ui/button';
import { Input } from '@components/ui/input';
import { Text } from '@components/ui/text';
import { getMetaStatus } from '@features/whatsapp/api/whatsapp.api';
import type { MetaStatus, WhatsAppSettings } from '@features/whatsapp/types/whatsapp.types';
import {
  metaCredentialsSchema,
  type MetaCredentialsFormValues,
} from '@features/whatsapp/validation/meta-credentials.schema';

/**
 * Credenciales de la API oficial de Meta (H-70): identificador del número y token.
 * El token nunca se rellena con el guardado: vacío con `metaTokenConfigured` conserva
 * el guardado. Emite `submit` (token `null` si va vacío); «Comprobar conexión» consulta
 * el estado de Meta.
 */
const props = withDefaults(defineProps<{ settings: WhatsAppSettings; busy?: boolean }>(), {
  busy: false,
});

const emit = defineEmits<{
  submit: [values: { metaPhoneNumberId: string; metaAccessToken: string | null }];
}>();

const { t } = useI18n();

const { handleSubmit, resetForm } = useForm({
  validationSchema: toTypedSchema(metaCredentialsSchema),
  initialValues: { metaPhoneNumberId: props.settings.metaPhoneNumberId ?? '', metaAccessToken: '' },
});

const { value: phoneId, errorMessage: phoneIdError } = useField<string>('metaPhoneNumberId');
const { value: token } = useField<string>('metaAccessToken');

watch(
  () => props.settings,
  (settings) =>
    resetForm({
      values: { metaPhoneNumberId: settings.metaPhoneNumberId ?? '', metaAccessToken: '' },
    })
);

const onSubmit = handleSubmit((values: MetaCredentialsFormValues) => {
  if (props.busy) return;
  emit('submit', {
    metaPhoneNumberId: values.metaPhoneNumberId,
    metaAccessToken: values.metaAccessToken ? values.metaAccessToken : null,
  });
});

const checking = ref(false);
const status = ref<MetaStatus | null>(null);
const checkFailed = ref(false);

async function check() {
  checking.value = true;
  checkFailed.value = false;
  status.value = null;
  try {
    status.value = await getMetaStatus();
  } catch {
    checkFailed.value = true;
  } finally {
    checking.value = false;
  }
}

const labelClasses =
  'font-sans text-[18px] font-bold leading-[normal] tracking-[0.01em] text-foreground';
</script>

<template>
  <form class="flex w-full flex-col gap-6" novalidate @submit.prevent="onSubmit">
    <Text as="h3" size="h3" class="py-2.5">{{ t('settings.whatsapp.meta.legend') }}</Text>

    <div class="flex flex-col gap-2">
      <label for="meta-phone-id" :class="labelClasses">
        {{ t('settings.whatsapp.meta.phoneNumberId') }}
      </label>
      <Input
        id="meta-phone-id"
        v-model="phoneId"
        autocomplete="off"
        :invalid="!!phoneIdError"
        :aria-describedby="phoneIdError ? 'meta-phone-id-error' : undefined"
        :disabled="busy"
      />
      <Text v-if="phoneIdError" id="meta-phone-id-error" size="notes" class="text-destructive">
        {{ phoneIdError }}
      </Text>
    </div>

    <div class="flex flex-col gap-2">
      <label for="meta-token" :class="labelClasses">
        {{ t('settings.whatsapp.meta.token') }}
      </label>
      <Input
        id="meta-token"
        v-model="token"
        type="password"
        autocomplete="new-password"
        aria-describedby="meta-token-hint"
        :disabled="busy"
      />
      <Text id="meta-token-hint" size="notes" class="text-muted-foreground">
        {{
          settings.metaTokenConfigured
            ? t('settings.whatsapp.meta.tokenKeep')
            : t('settings.whatsapp.meta.tokenHint')
        }}
      </Text>
    </div>

    <div class="flex flex-wrap items-center gap-3 pt-2">
      <Button type="submit" size="sm" variant="primary" class="min-w-[106px]" :disabled="busy">
        {{ t('settings.whatsapp.meta.save') }}
      </Button>
      <Button
        type="button"
        size="sm"
        variant="secondary"
        :disabled="busy || checking"
        @click="check"
      >
        {{ t('settings.whatsapp.meta.check') }}
      </Button>
    </div>

    <div role="status" aria-live="polite">
      <Text v-if="status?.status === 'connected'" size="paragraph">
        {{ t('settings.whatsapp.meta.connected', { number: status.displayPhoneNumber ?? '' }) }}
      </Text>
      <Text v-else-if="status?.status === 'invalid_credentials'" size="paragraph">
        {{ t('settings.whatsapp.meta.invalid') }}
      </Text>
      <Text v-else-if="status?.status === 'not_configured'" size="paragraph">
        {{ t('settings.whatsapp.meta.notConfigured') }}
      </Text>
      <Text v-else-if="checkFailed" size="paragraph">
        {{ t('settings.whatsapp.meta.checkError') }}
      </Text>
    </div>
  </form>
</template>
