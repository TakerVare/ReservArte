import { apiRequest } from '@lib/api/request';
import type { ServiceCategory } from '../types/service.types';
import type { ServiceCategoryInput } from '../types/category.types';

const BASE = '/api/v1/services/categories';

/**
 * Categorías del centro. Sin `isActive` llegan todas, también las retiradas: la ficha
 * de un servicio puede seguir apuntando a una. Con `true` o `false`, solo ese estado.
 */
export async function listServiceCategories(isActive?: boolean): Promise<ServiceCategory[]> {
  const data = await apiRequest<{ items: ServiceCategory[] }>('get', BASE, {
    params: isActive === undefined ? undefined : { isActive },
  });
  return data.items;
}

/** Alta: el cuerpo se manda tal cual, con `description` y `color` nulos. */
export function createServiceCategory(input: ServiceCategoryInput): Promise<ServiceCategory> {
  return apiRequest<ServiceCategory>('post', BASE, { body: input });
}

/** Edición: no toca la baja, que tiene sus propias llamadas. */
export function updateServiceCategory(
  id: number,
  input: ServiceCategoryInput
): Promise<ServiceCategory> {
  return apiRequest<ServiceCategory>('put', `${BASE}/${id}`, { body: input });
}

/** Baja lógica, idempotente: los servicios la conservan y sigue saliendo sin filtro. */
export function deactivateServiceCategory(id: number): Promise<ServiceCategory> {
  return apiRequest<ServiceCategory>('delete', `${BASE}/${id}`);
}

export function reactivateServiceCategory(id: number): Promise<ServiceCategory> {
  return apiRequest<ServiceCategory>('post', `${BASE}/${id}/reactivate`);
}
