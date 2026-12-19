<script setup lang="ts">
import { watch } from 'vue';
import { useField, useForm } from 'vee-validate';
import { toTypedSchema } from '@vee-validate/zod';
import { useI18n } from 'vue-i18n';
import { Button } from '@components/ui/button';
import { Input } from '@components/ui/input';
import { Text } from '@components/ui/text';
import {
  changePasswordSchema,
  type ChangePasswordFormValues,
} from '../validation/change-password.schema';

/**
 * Formulario de cambio de contraseña (1an3ckthc99). Presentacional: emite
 * `submit` con los valores validados. `resetKey` cambia tras un cambio correcto
 * para vaciar el formulario.
 */
const props = withDefaults(
  defineProps<{
    busy?: boolean;
    resetKey?: number;
    serverErrors?: Partial<Record<'currentPassword' | 'newPassword', string>>;
  }>(),
  { busy: false, resetKey: 0, serverErrors: undefined }
);

const emit = defineEmits<{ submit: [values: ChangePasswordFormValues] }>();

const { t } = useI18n();

const { handleSubmit, resetForm, setFieldError } = useForm({
  validationSchema: toTypedSchema(changePasswordSchema),
  initialValues: { currentPassword: '', newPassword: '', confirmPassword: '' },
});

const { value: currentPassword, errorMessage: currentError } = useField<string>('currentPassword');
const { value: newPassword, errorMessage: newError } = useField<string>('newPassword');
const { value: confirmPassword, errorMessage: confirmError } = useField<string>('confirmPassword');

watch(
  () => props.resetKey,
  () => resetForm({ values: { currentPassword: '', newPassword: '', confirmPassword: '' } })
);

watch(
  () => props.serverErrors,
  (serverErrors) => {
    for (const [field, message] of Object.entries(serverErrors ?? {})) {
      setFieldError(field as 'currentPassword' | 'newPassword', message);
    }
  }
);

const onSubmit = handleSubmit((values) => {
  if (props.busy) return;
  emit('submit', values as ChangePasswordFormValues);
});

const labelClasses =
  'font-sans text-[18px] font-bold leading-[normal] tracking-[0.01em] text-foreground';
const errorClasses = 'text-destructive';
</script>

<template>
  <form class="flex w-full flex-col gap-4" novalidate @submit.prevent="onSubmit">
    <div class="flex flex-col gap-2">
      <label for="pwd-current" :class="labelClasses">
        {{ t('account.settings.password.currentPassword') }}
      </label>
      <Input
        id="pwd-current"
        v-model="currentPassword"
        type="password"
        autocomplete="current-password"
        :invalid="!!currentError"
        :aria-describedby="currentError ? 'pwd-current-error' : undefined"
        :disabled="busy"
      />
      <Text v-if="currentError" id="pwd-current-error" size="notes" :class="errorClasses">
        {{ currentError }}
      </Text>
    </div>

    <div class="flex flex-col gap-2">
      <label for="pwd-new" :class="labelClasses">
        {{ t('account.settings.password.newPassword') }}
      </label>
      <Input
        id="pwd-new"
        v-model="newPassword"
        type="password"
        autocomplete="new-password"
        :invalid="!!newError"
        :aria-describedby="newError ? 'pwd-new-error' : undefined"
        :disabled="busy"
      />
      <Text v-if="newError" id="pwd-new-error" size="notes" :class="errorClasses">
        {{ newError }}
      </Text>
    </div>

    <div class="flex flex-col gap-2">
      <label for="pwd-confirm" :class="labelClasses">
        {{ t('account.settings.password.confirmPassword') }}
      </label>
      <Input
        id="pwd-confirm"
        v-model="confirmPassword"
        type="password"
        autocomplete="new-password"
        :invalid="!!confirmError"
        :aria-describedby="confirmError ? 'pwd-confirm-error' : undefined"
        :disabled="busy"
      />
      <Text v-if="confirmError" id="pwd-confirm-error" size="notes" :class="errorClasses">
        {{ confirmError }}
      </Text>
    </div>

    <div class="pt-2">
      <Button type="submit" size="sm" variant="primary" :disabled="busy">
        {{ t('account.settings.password.save') }}
      </Button>
    </div>
  </form>
</template>
