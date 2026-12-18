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
  metaCredentialsSchema,
  type MetaCredentialsFormValues,
} from '@features/whatsapp/validation/meta-credentials.schema';
import type { MetaStatus, WhatsAppSettings } from '@features/whatsapp/types/whatsapp.types';

/**
 * Credenciales de la API oficial de Meta: identificador del número y token. El token
 * nunca se rellena; vacío con uno guardado lo conserva. Presentacional: emite `submit`
 * (guarda quien lo usa) y comprueba la conexión por su cuenta.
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
  toTypedSchema(metaCredentialsSchema(props.settings.metaTokenConfigured))
);

const { handleSubmit, resetForm, setFieldError } = useForm({
  validationSchema: schema,
  initialValues: { metaPhoneNumberId: props.settings.metaPhoneNumberId ?? '', metaAccessToken: '' },
});

const { value: phoneId, errorMessage: phoneIdError } = useField<string>('metaPhoneNumberId');
const { value: token, errorMessage: tokenError } = useField<string>('metaAccessToken');

watch(
  () => props.settings,
  (settings) =>
    resetForm({
      values: { metaPhoneNumberId: settings.metaPhoneNumberId ?? '', metaAccessToken: '' },
    })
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

const statusText = computed(() => {
  if (checkFailed.value) return t('settings.whatsapp.meta.status.error');
  if (!status.value) return '';
  if (status.value.status === 'connected') {
    return t('settings.whatsapp.meta.status.connected', {
      number: status.value.displayPhoneNumber ?? '',
    });
  }
  if (status.value.status === 'invalid_credentials') {
    return t('settings.whatsapp.meta.status.invalid');
  }
  return t('settings.whatsapp.meta.status.notConfigured');
});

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
        autocomplete="off"
        :invalid="!!tokenError"
        :aria-describedby="tokenError ? 'meta-token-error meta-token-hint' : 'meta-token-hint'"
        :disabled="busy"
      />
      <Text id="meta-token-hint" size="notes" class="text-muted-foreground">
        {{
          settings.metaTokenConfigured
            ? t('settings.whatsapp.meta.tokenKept')
            : t('settings.whatsapp.meta.tokenNeeded')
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
        type="button"
        size="sm"
        variant="secondary"
        :disabled="busy || checking || !settings.metaTokenConfigured"
        @click="check"
      >
        {{ t('settings.whatsapp.meta.check') }}
      </Button>
    </div>
    <Text role="status" size="paragraph">{{ statusText }}</Text>
  </form>
</template>
