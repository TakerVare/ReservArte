<script setup lang="ts">
import { watch } from 'vue';
import { useField, useForm } from 'vee-validate';
import { toTypedSchema } from '@vee-validate/zod';
import { useI18n } from 'vue-i18n';
import { Button } from '@components/ui/button';
import { Input } from '@components/ui/input';
import { Text } from '@components/ui/text';
import { profileSchema, type ProfileFormValues } from '../validation/profile.schema';

/**
 * Formulario de «Mis datos» (H-71): nombre, apellidos y teléfono editables; el
 * email solo se muestra. Presentacional: emite `submit` con los valores validados.
 */
const props = withDefaults(
  defineProps<{
    initial: ProfileFormValues;
    email: string;
    busy?: boolean;
    serverErrors?: Partial<Record<keyof ProfileFormValues, string>>;
  }>(),
  { busy: false, serverErrors: undefined }
);

const emit = defineEmits<{ submit: [values: ProfileFormValues] }>();

const { t } = useI18n();

const { handleSubmit, resetForm, setFieldError } = useForm({
  validationSchema: toTypedSchema(profileSchema),
  initialValues: { ...props.initial },
});

const { value: firstName, errorMessage: firstNameError } = useField<string>('firstName');
const { value: lastName, errorMessage: lastNameError } = useField<string>('lastName');
const { value: phone, errorMessage: phoneError } = useField<string>('phone');

watch(
  () => props.initial,
  (initial) => resetForm({ values: { ...initial } })
);

watch(
  () => props.serverErrors,
  (serverErrors) => {
    for (const [field, message] of Object.entries(serverErrors ?? {})) {
      setFieldError(field as keyof ProfileFormValues, message);
    }
  }
);

const onSubmit = handleSubmit((values) => {
  if (props.busy) return;
  emit('submit', values as ProfileFormValues);
});

const labelClasses =
  'font-sans text-[18px] font-bold leading-[normal] tracking-[0.01em] text-foreground';
const optionalClasses = 'font-sans text-[14px] font-normal text-muted-foreground';
const errorClasses = 'text-destructive';
</script>

<template>
  <form class="flex w-full flex-col gap-4" novalidate @submit.prevent="onSubmit">
    <Text as="h2" size="h3" class="py-2.5">{{ t('account.profile.legend') }}</Text>

    <div class="flex flex-col gap-2">
      <label for="prof-firstname" :class="labelClasses">{{ t('account.profile.firstName') }}</label>
      <Input
        id="prof-firstname"
        v-model="firstName"
        autocomplete="given-name"
        :invalid="!!firstNameError"
        :aria-describedby="firstNameError ? 'prof-firstname-error' : undefined"
        :disabled="busy"
      />
      <Text v-if="firstNameError" id="prof-firstname-error" size="notes" :class="errorClasses">
        {{ firstNameError }}
      </Text>
    </div>

    <div class="flex flex-col gap-2">
      <label for="prof-lastname" :class="labelClasses">{{ t('account.profile.lastName') }}</label>
      <Input
        id="prof-lastname"
        v-model="lastName"
        autocomplete="family-name"
        :invalid="!!lastNameError"
        :aria-describedby="lastNameError ? 'prof-lastname-error' : undefined"
        :disabled="busy"
      />
      <Text v-if="lastNameError" id="prof-lastname-error" size="notes" :class="errorClasses">
        {{ lastNameError }}
      </Text>
    </div>

    <div class="flex flex-col gap-2">
      <label for="prof-email" :class="labelClasses">{{ t('account.profile.email') }}</label>
      <Input
        id="prof-email"
        :model-value="email"
        type="email"
        readonly
        aria-describedby="prof-email-hint"
      />
      <Text id="prof-email-hint" size="notes" class="text-muted-foreground">
        {{ t('account.profile.emailHint') }}
      </Text>
    </div>

    <div class="flex flex-col gap-2">
      <label for="prof-phone" :class="labelClasses">
        {{ t('account.profile.phone') }}
        <span :class="optionalClasses">{{ t('account.profile.optional') }}</span>
      </label>
      <Input
        id="prof-phone"
        v-model="phone"
        type="tel"
        autocomplete="tel"
        :invalid="!!phoneError"
        :aria-describedby="phoneError ? 'prof-phone-error' : undefined"
        :disabled="busy"
      />
      <Text v-if="phoneError" id="prof-phone-error" size="notes" :class="errorClasses">
        {{ phoneError }}
      </Text>
    </div>

    <div class="pt-2">
      <Button type="submit" size="sm" variant="primary" class="min-w-[106px]" :disabled="busy">
        {{ t('account.profile.save') }}
      </Button>
    </div>
  </form>
</template>
