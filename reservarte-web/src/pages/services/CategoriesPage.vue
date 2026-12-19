<script setup lang="ts">
import { computed, ref } from 'vue';
import { useRouter } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { Plus } from 'lucide-vue-next';
import { Banner } from '@components/ui/banner';
import { DataList } from '@components/ui/data-list';
import { Select } from '@components/ui/select';
import { ConfirmDialog } from '@components/ui/confirm-dialog';
import { CategoryFormDialog } from '@components/ui/category-form';
import { useDataList } from '@lib/composables/useDataList';
import { ApiRequestError } from '@lib/api/request';
import { useUiStore } from '@stores/uiStore';
import {
  createServiceCategory,
  deactivateServiceCategory,
  listServiceCategories,
  reactivateServiceCategory,
  updateServiceCategory,
} from '@features/services/api/categories.api';
import type { ServiceCategory } from '@features/services/types/service.types';
import type { CategoryFormValues } from '@features/services/validation/category.schema';
import logo from '@assets/images/Logo_Recto_More_Than_Brows_SIN_fondo.png';

/**
 * Gestión de categorías de servicio: el patrón de Servicios (`DataList`, filtro de
 * estado, `ConfirmDialog`). La API no pagina categorías: se piden todas del estado
 * elegido y la búsqueda por nombre se hace aquí.
 */

const { t } = useI18n();
const router = useRouter();
const ui = useUiStore();

type Status = 'active' | 'inactive';
type Filters = { status: Status };

const list = useDataList<ServiceCategory, Filters>(
  async ({ search, filters }) => {
    const all = await listServiceCategories(filters.status === 'active');
    const text = search.trim().toLowerCase();
    const items = text ? all.filter((c) => c.name.toLowerCase().includes(text)) : all;
    return {
      items,
      pagination: { page: 1, pageSize: items.length, totalCount: items.length, totalPages: 1 },
    };
  },
  { filters: { status: 'active' } }
);

const statusOptions = computed(() => [
  { value: 'active', label: t('categories.filter.active') },
  { value: 'inactive', label: t('categories.filter.inactive') },
]);
const status = computed({
  get: () => list.filters.value.status,
  set: (value: string | undefined) => {
    list.filters.value = { status: value === 'inactive' ? 'inactive' : 'active' };
  },
});

const detail = (category: ServiceCategory) =>
  [category.description, category.isActive ? null : t('categories.inactive')]
    .filter(Boolean)
    .join(' · ') || undefined;

// Muestra del color: el valor guardado va en una imagen SVG, no en una clase de tema.
const swatch = (category: ServiceCategory) =>
  category.color
    ? `data:image/svg+xml,${encodeURIComponent(
        `<svg xmlns="http://www.w3.org/2000/svg" width="44" height="44"><rect width="44" height="44" fill="${category.color}"/></svg>`
      )}`
    : null;

function failure(err: unknown) {
  if (err instanceof ApiRequestError && err.code === 'GEN_FORBIDDEN') {
    ui.addToast(err.message, 'error');
  } else {
    ui.addToast(t('categories.errors.save'), 'error');
  }
}

// ── Alta y edición ────────────────────────────────────────────────────────
const formOpen = ref(false);
const editing = ref<ServiceCategory | null>(null);
const saving = ref(false);
const serverErrors = ref<Partial<Record<keyof CategoryFormValues, string>>>();

const initial = computed(() => ({
  name: editing.value?.name ?? '',
  description: editing.value?.description ?? '',
  color: editing.value?.color ?? '',
  displayOrder: editing.value?.displayOrder ?? 0,
}));

function openForm(category: ServiceCategory | null) {
  editing.value = category;
  serverErrors.value = undefined;
  formOpen.value = true;
}

async function save(values: CategoryFormValues) {
  saving.value = true;
  const input = {
    name: values.name,
    description: values.description?.trim() ? values.description : null,
    color: values.color ? values.color : null,
    displayOrder: values.displayOrder,
  };
  try {
    if (editing.value) {
      await updateServiceCategory(editing.value.id, input);
    } else {
      await createServiceCategory(input);
    }
    ui.addToast(t('categories.done.saved', { name: values.name }), 'success');
    formOpen.value = false;
    void list.reload();
  } catch (err) {
    if (err instanceof ApiRequestError && err.code === 'GEN_VALIDATION_FAILED') {
      const fields = err.details.filter((d): d is typeof d & { field: string } => !!d.field);
      if (fields.length > 0) {
        serverErrors.value = Object.fromEntries(
          fields.map((d) => [d.field.charAt(0).toLowerCase() + d.field.slice(1), d.message])
        );
        return;
      }
    }
    failure(err);
  } finally {
    saving.value = false;
  }
}

async function reactivate() {
  if (!editing.value) return;
  saving.value = true;
  try {
    await reactivateServiceCategory(editing.value.id);
    ui.addToast(t('categories.done.reactivated', { name: editing.value.name }), 'success');
    formOpen.value = false;
    void list.reload();
  } catch (err) {
    failure(err);
  } finally {
    saving.value = false;
  }
}

// ── Baja ──────────────────────────────────────────────────────────────────
const confirmOpen = ref(false);
const target = ref<ServiceCategory | null>(null);
const busy = ref(false);

function askDeactivate(category: ServiceCategory) {
  target.value = category;
  confirmOpen.value = true;
}

async function deactivate() {
  if (!target.value) return;
  busy.value = true;
  try {
    await deactivateServiceCategory(target.value.id);
    ui.addToast(t('categories.done.deactivated', { name: target.value.name }), 'success');
    confirmOpen.value = false;
    void list.reload();
  } catch (err) {
    failure(err);
  } finally {
    busy.value = false;
  }
}
</script>

<template>
  <div class="flex w-full flex-col items-center">
    <Banner :logo-src="logo" logo-alt="More Than Brows" />
    <main class="w-full">
      <DataList
        v-model:search="list.search.value"
        :title="t('categories.title')"
        :items="list.items.value"
        :item-key="(c) => c.id"
        :item-label="(c) => c.name"
        :item-detail="detail"
        :item-photo="swatch"
        :item-deletable="(c) => c.isActive"
        :pagination="list.pagination.value"
        :loading="list.loading.value"
        :failed="!!list.error.value"
        :create-label="t('categories.new')"
        :create-icon="Plus"
        :empty-message="t('categories.empty')"
        @back="router.push({ name: 'account' })"
        @create="openForm(null)"
        @edit="openForm"
        @view="openForm"
        @delete="askDeactivate"
        @page="list.goToPage"
        @retry="list.reload"
      >
        <template #filters>
          <div class="flex w-full flex-col gap-1">
            <label for="categories-status" class="font-sans text-[14px] text-foreground">
              {{ t('categories.filter.status') }}
            </label>
            <Select id="categories-status" v-model="status" :options="statusOptions" />
          </div>
        </template>
      </DataList>
    </main>

    <CategoryFormDialog
      v-model:open="formOpen"
      :title="editing ? t('categories.editTitle') : t('categories.newTitle')"
      :initial="initial"
      :inactive="!!editing && !editing.isActive"
      :busy="saving"
      :server-errors="serverErrors"
      @submit="save"
      @reactivate="reactivate"
    />

    <ConfirmDialog
      v-model:open="confirmOpen"
      :title="t('categories.confirmDeactivate.title')"
      :description="t('categories.confirmDeactivate.description', { name: target?.name ?? '' })"
      :confirm-label="t('categories.confirmDeactivate.confirm')"
      :cancel-label="t('categories.confirmDeactivate.cancel')"
      :busy="busy"
      @confirm="deactivate"
    />
  </div>
</template>
