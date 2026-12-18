<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useField, useForm } from 'vee-validate';
import { toTypedSchema } from '@vee-validate/zod';
import { useI18n } from 'vue-i18n';
import { Button } from '@components/ui/button';
import { Input } from '@components/ui/input';
import { Text } from '@components/ui/text';
import { getMetaStatus } from '@features/whatsapp/api/whatsapp.api';
import {
  createMetaCredentialsSchema,
  type MetaCredentialsFormValues,
} from '@features/whatsapp/validation/meta-credentials.schema';
import type { MetaStatus, WhatsAppSettings } from '@features/whatsapp/types/whatsapp.types';

/**
 * Credenciales de la API oficial de Meta (H-70): identificador del número y token.
 * El token nunca se rellena con el guardado: vacío con `metaTokenConfigured` lo
 * conserva. Presentacional salvo «Comprobar conexión», que consulta el estado de
 * lo guardado. Emite `submit` con los valores validados; guarda quien lo usa.
 */
const props = withDefaults(
  defineProps<{
    settings: WhatsAppSettings;
    busy?: boolean;
    serverErrors?: Partial<Record<keyof MetaCredentialsFormValues, string>>;
  }>(),
  { busy: false, serverErrors: undefined }
);

const emit = defineEmits<{ submit: [values: MetaCredentialsFormValues] }>();

const { t } = useI18n();

const schema = computed(() =>
  toTypedSchema(createMetaCredentialsSchema(props.settings.metaTokenConfigured))
);

function initialValues(): MetaCredentialsFormValues {
  return { metaPhoneNumberId: props.settings.metaPhoneNumberId ?? '', metaAccessToken: '' };
}

const { handleSubmit, resetForm, setFieldError } = useForm({
  validationSchema: schema,
  initialValues: initialValues(),
});

const { value: phoneId, errorMessage: phoneIdError } = useField<string>('metaPhoneNumberId');
const { value: token, errorMessage: tokenError } = useField<string>('metaAccessToken');

watch(
  () => [props.settings.metaPhoneNumberId, props.settings.metaTokenConfigured] as const,
  () => resetForm({ values: initialValues() })
);

watch(
  () => props.serverErrors,
  (serverErrors) => {
    for (const [field, message] of Object.entries(serverErrors ?? {})) {
      setFieldError(field as keyof MetaCredentialsFormValues, message);
    }
  }
);

const onSubmit = handleSubmit((values) => {
  if (props.busy) return;
  emit('submit', values as MetaCredentialsFormValues);
});

// Comprobación de lo guardado: solo tiene sentido con Meta ya guardado.
const canCheck = computed(
  () => props.settings.provider === 'meta' && props.settings.metaTokenConfigured
);
const checking = ref(false);
const checkResult = ref<MetaStatus | null>(null);
const checkFailed = ref(false);

async function check() {
  checking.value = true;
  checkResult.value = null;
  checkFailed.value = false;
  try {
    checkResult.value = await getMetaStatus();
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
    <Text as="h3" size="h3" class="py-2.5">{{ t('settings.whatsapp.meta.title') }}</Text>

    <div class="flex flex-col gap-2">
      <label for="meta-phone-id" :class="labelClasses">
        {{ t('settings.whatsapp.meta.phoneId') }}
      </label>
      <Input
        id="meta-phone-id"
        v-model="phoneId"
        type="text"
        inputmode="numeric"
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
      <label for="meta-token" :class="labelClasses">{{ t('settings.whatsapp.meta.token') }}</label>
      <Input
        id="meta-token"
        v-model="token"
        type="password"
        autocomplete="new-password"
        :placeholder="settings.metaTokenConfigured ? t('settings.whatsapp.meta.tokenKept') : ''"
        :invalid="!!tokenError"
        :aria-describedby="tokenError ? 'meta-token-error meta-token-hint' : 'meta-token-hint'"
        :disabled="busy"
      />
      <Text id="meta-token-hint" size="notes" class="text-muted-foreground">
        {{
          settings.metaTokenConfigured
            ? t('settings.whatsapp.meta.tokenHintKept')
            : t('settings.whatsapp.meta.tokenHint')
        }}
      </Text>
      <Text v-if="tokenError" id="meta-token-error" size="notes" class="text-destructive">
        {{ tokenError }}
      </Text>
    </div>

    <div class="flex flex-wrap items-center gap-3 pt-2">
      <Button type="submit" size="sm" variant="primary" class="min-w-[106px]" :disabled="busy">
        {{ t('settings.whatsapp.meta.save') }}
      </Button>
      <Button
        v-if="canCheck"
        type="button"
        size="sm"
        variant="secondary"
        :disabled="busy || checking"
        @click="check"
      >
        {{ t('settings.whatsapp.meta.check') }}
      </Button>
    </div>

    <Text
      v-if="checkResult?.status === 'connected'"
      size="paragraph"
      role="status"
      data-testid="meta-check-result"
    >
      {{ t('settings.whatsapp.meta.connected', { number: checkResult.displayPhoneNumber ?? '' }) }}
    </Text>
    <Text
      v-else-if="checkResult?.status === 'invalid_credentials'"
      size="paragraph"
      role="alert"
      class="text-destructive"
    >
      {{ t('settings.whatsapp.meta.invalid') }}
    </Text>
    <Text v-else-if="checkResult" size="paragraph" role="status">
      {{ t('settings.whatsapp.meta.notConfigured') }}
    </Text>
    <Text v-else-if="checkFailed" size="paragraph" role="alert" class="text-destructive">
      {{ t('settings.whatsapp.meta.checkError') }}
    </Text>
  </form>
</template>
