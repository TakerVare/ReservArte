<script setup lang="ts">
import { watch } from 'vue';
import { useField, useForm } from 'vee-validate';
import { toTypedSchema } from '@vee-validate/zod';
import { useI18n } from 'vue-i18n';
import { Button } from '@components/ui/button';
import { Dialog } from '@components/ui/dialog';
import { Input } from '@components/ui/input';
import { Text } from '@components/ui/text';
import {
  categorySchema,
  type CategoryFormValues,
} from '@features/services/validation/category.schema';

/**
 * Alta y edición de una categoría de servicio. Presentacional: emite `submit` con los
 * valores validados (VeeValidate + Zod, mismas reglas que la API). Con una categoría
 * de baja ofrece «Reactivar». El color es un dato de negocio: `<input type="color">`.
 */
const props = withDefaults(
  defineProps<{
    title: string;
    initial?: Partial<CategoryFormValues>;
    /** Edición de una categoría de baja: se ofrece «Reactivar». */
    inactive?: boolean;
    busy?: boolean;
    /** Errores de la API por campo (`details` de `GEN_VALIDATION_FAILED`). */
    serverErrors?: Partial<Record<keyof CategoryFormValues, string>>;
  }>(),
  { initial: undefined, inactive: false, busy: false, serverErrors: undefined }
);

const open = defineModel<boolean>('open', { default: false });
const emit = defineEmits<{ submit: [values: CategoryFormValues]; reactivate: [] }>();

const { t } = useI18n();

const EMPTY = { name: '', description: '', color: '', displayOrder: 0 };

const { handleSubmit, resetForm, setFieldError } = useForm({
  validationSchema: toTypedSchema(categorySchema),
  initialValues: { ...EMPTY, ...props.initial },
});

const { value: name, errorMessage: nameError } = useField<string>('name');
const { value: description, errorMessage: descriptionError } = useField<string>('description');
const { value: color, errorMessage: colorError } = useField<string>('color');
const { value: displayOrder, errorMessage: orderError } = useField<number | string>('displayOrder');

watch(open, (isOpen) => {
  if (isOpen) resetForm({ values: { ...EMPTY, ...props.initial } });
});

watch(
  () => props.serverErrors,
  (serverErrors) => {
    for (const [field, message] of Object.entries(serverErrors ?? {})) {
      setFieldError(field as keyof CategoryFormValues, message);
    }
  }
);

function onColor(event: Event) {
  color.value = (event.target as HTMLInputElement).value;
}

const onSubmit = handleSubmit((values) => {
  if (props.busy) return;
  emit('submit', values as CategoryFormValues);
});

const labelClasses = 'font-sans text-[14px] text-foreground';
</script>

<template>
  <Dialog v-model:open="open" :title="title">
    <form id="category-form" class="flex flex-col gap-4" novalidate @submit.prevent="onSubmit">
      <div class="flex flex-col gap-1">
        <label for="cat-name" :class="labelClasses">{{ t('categories.form.name') }}</label>
        <Input
          id="cat-name"
          v-model="name"
          maxlength="100"
          :invalid="!!nameError"
          :aria-describedby="nameError ? 'cat-name-error' : undefined"
          :disabled="busy"
        />
        <Text v-if="nameError" id="cat-name-error" size="notes" class="text-destructive">
          {{ nameError }}
        </Text>
      </div>

      <div class="flex flex-col gap-1">
        <label for="cat-description" :class="labelClasses">
          {{ t('categories.form.description') }} {{ t('categories.form.optional') }}
        </label>
        <Input
          id="cat-description"
          v-model="description"
          :invalid="!!descriptionError"
          :aria-describedby="descriptionError ? 'cat-description-error' : undefined"
          :disabled="busy"
        />
        <Text
          v-if="descriptionError"
          id="cat-description-error"
          size="notes"
          class="text-destructive"
        >
          {{ descriptionError }}
        </Text>
      </div>

      <div class="flex flex-col gap-1">
        <label for="cat-color" :class="labelClasses">
          {{ t('categories.form.color') }} {{ t('categories.form.optional') }}
        </label>
        <div class="flex items-center gap-4">
          <input
            id="cat-color"
            type="color"
            :value="color"
            class="h-10 w-16 border border-border bg-background"
            :aria-describedby="colorError ? 'cat-color-error' : undefined"
            :disabled="busy"
            @input="onColor"
          />
          <Text size="notes" class="text-muted-foreground">
            {{ color || t('categories.form.noColor') }}
          </Text>
          <Button
            v-if="color"
            size="sm"
            variant="secondary"
            type="button"
            :disabled="busy"
            @click="color = ''"
          >
            {{ t('categories.form.clearColor') }}
          </Button>
        </div>
        <Text v-if="colorError" id="cat-color-error" size="notes" class="text-destructive">
          {{ colorError }}
        </Text>
      </div>

      <div class="flex flex-col gap-1">
        <label for="cat-order" :class="labelClasses">{{ t('categories.form.order') }}</label>
        <Input
          id="cat-order"
          v-model="displayOrder"
          type="number"
          min="0"
          step="1"
          :invalid="!!orderError"
          :aria-describedby="orderError ? 'cat-order-error' : undefined"
          :disabled="busy"
        />
        <Text v-if="orderError" id="cat-order-error" size="notes" class="text-destructive">
          {{ orderError }}
        </Text>
      </div>
    </form>
    <template #footer>
      <Button
        v-if="inactive"
        size="sm"
        variant="secondary"
        type="button"
        :disabled="busy"
        @click="emit('reactivate')"
      >
        {{ t('categories.reactivate') }}
      </Button>
      <Button size="sm" variant="secondary" :disabled="busy" @click="open = false">
        {{ t('categories.form.cancel') }}
      </Button>
      <Button size="sm" variant="primary" type="submit" form="category-form" :disabled="busy">
        {{ t('categories.form.save') }}
      </Button>
    </template>
  </Dialog>
</template>
