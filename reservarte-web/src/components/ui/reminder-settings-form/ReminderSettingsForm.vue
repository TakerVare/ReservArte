<script setup lang="ts">
import { watch } from 'vue';
import { useField, useForm } from 'vee-validate';
import { toTypedSchema } from '@vee-validate/zod';
import { useI18n } from 'vue-i18n';
import { Button } from '@components/ui/button';
import { Input } from '@components/ui/input';
import { Text } from '@components/ui/text';
import {
  REMINDER_HOURS,
  reminderSettingsSchema,
  type ReminderSettingsFormValues,
} from '@features/reminders/validation/reminder-settings.schema';

/**
 * Recordatorio por email del centro: casilla de activación y antelación en horas.
 * Presentacional: emite `submit` con los valores validados (VeeValidate + Zod).
 */
const props = withDefaults(
  defineProps<{
    initial: ReminderSettingsFormValues;
    busy?: boolean;
    serverErrors?: Partial<Record<keyof ReminderSettingsFormValues, string>>;
  }>(),
  { busy: false, serverErrors: undefined }
);

const emit = defineEmits<{ submit: [values: ReminderSettingsFormValues] }>();

const { t } = useI18n();

const { handleSubmit, resetForm, setFieldError } = useForm({
  validationSchema: toTypedSchema(reminderSettingsSchema),
  initialValues: { ...props.initial },
});

const { value: isActive } = useField<boolean>('isActive');
const { value: hours, errorMessage: hoursError } = useField<number>('hoursBeforeAppointment');

watch(
  () => props.initial,
  (initial) => resetForm({ values: { ...initial } })
);

watch(
  () => props.serverErrors,
  (serverErrors) => {
    for (const [field, message] of Object.entries(serverErrors ?? {})) {
      setFieldError(field as keyof ReminderSettingsFormValues, message);
    }
  }
);

const onSubmit = handleSubmit((values) => {
  if (props.busy) return;
  emit('submit', values as ReminderSettingsFormValues);
});

const labelClasses =
  'font-sans text-[18px] font-bold leading-[normal] tracking-[0.01em] text-foreground';
</script>

<template>
  <form class="flex w-full flex-col gap-6" novalidate @submit.prevent="onSubmit">
    <Text as="h2" size="h3" class="py-2.5">{{ t('settings.reminders.legend') }}</Text>

    <label class="flex items-center gap-3 font-sans text-foreground">
      <input
        v-model="isActive"
        type="checkbox"
        class="h-5 w-5 shrink-0 accent-[hsl(var(--primary))]"
        :disabled="busy"
      />
      {{ t('settings.reminders.active') }}
    </label>

    <div class="flex flex-col gap-2">
      <label for="rem-hours" :class="labelClasses">{{ t('settings.reminders.hours') }}</label>
      <Input
        id="rem-hours"
        v-model="hours"
        type="number"
        :min="REMINDER_HOURS.min"
        :max="REMINDER_HOURS.max"
        step="1"
        inputmode="numeric"
        :invalid="!!hoursError"
        :aria-describedby="hoursError ? 'rem-hours-error rem-hours-hint' : 'rem-hours-hint'"
        :disabled="busy"
      />
      <Text id="rem-hours-hint" size="notes" class="text-muted-foreground">
        {{ t('settings.reminders.hoursHint') }}
      </Text>
      <Text v-if="hoursError" id="rem-hours-error" size="notes" class="text-destructive">
        {{ hoursError }}
      </Text>
    </div>

    <div class="pt-2">
      <Button type="submit" size="sm" variant="primary" class="min-w-[106px]" :disabled="busy">
        {{ t('settings.reminders.save') }}
      </Button>
    </div>
  </form>
</template>
