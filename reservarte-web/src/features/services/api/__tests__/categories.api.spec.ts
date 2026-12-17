import { afterEach, describe, expect, it } from 'vitest';
import type { AxiosAdapter, InternalAxiosRequestConfig } from 'axios';
import apiClient from '@lib/api/client';
import { ApiRequestError } from '@lib/api/request';
import {
  createServiceCategory,
  deactivateServiceCategory,
  listServiceCategories,
  reactivateServiceCategory,
  updateServiceCategory,
} from '../categories.api';
import type { ServiceCategory } from '../../types/service.types';
import type { ServiceCategoryInput } from '../../types/category.types';

const URL = '/api/v1/services/categories';
const originalAdapter = apiClient.defaults.adapter;

afterEach(() => {
  apiClient.defaults.adapter = originalAdapter;
});

interface Seen {
  method?: string;
  url?: string;
  params: unknown;
  body: unknown;
}

/** Responde siempre lo mismo y anota cada petición (el cuerpo, ya deserializado). */
function respond(status: number, envelope: unknown): Seen[] {
  const seen: Seen[] = [];
  const adapter: AxiosAdapter = async (config: InternalAxiosRequestConfig) => {
    seen.push({
      method: config.method,
      url: config.url,
      params: config.params,
      body: typeof config.data === 'string' ? JSON.parse(config.data) : config.data,
    });
    return { status, statusText: '', headers: {}, config, data: envelope };
  };
  apiClient.defaults.adapter = adapter;
  return seen;
}

const ok = (data: unknown) => ({ success: true, data, error: null, meta: {} });
const fail = (code: string, message = 'Error.', details: unknown[] = []) => ({
  success: false,
  data: null,
  error: { code, message, details },
  meta: {},
});

const cejas: ServiceCategory = {
  id: 3,
  name: 'Cejas',
  description: null,
  color: '#C2185B',
  displayOrder: 1,
  isActive: true,
};
const input: ServiceCategoryInput = {
  name: 'Cejas',
  description: null,
  color: null,
  displayOrder: 2,
};
// Contrato de tipos: lo comprueba vue-tsc en el build.
// @ts-expect-error el orden es obligatorio
const sinOrden: ServiceCategoryInput = { name: 'Cejas', description: null, color: null };
// @ts-expect-error la baja no se cambia editando: tiene sus propias llamadas
const conBaja: ServiceCategoryInput = { ...input, isActive: false };
void [sinOrden, conBaja];

describe('listado de categorías', () => {
  it('sin filtro pide todas y devuelve data.items', async () => {
    const seen = respond(200, ok({ items: [cejas] }));

    await expect(listServiceCategories()).resolves.toEqual([cejas]);
    expect(seen).toHaveLength(1);
    expect(seen[0].method).toBe('get');
    expect(seen[0].url).toBe(URL);
    expect(seen[0].params ?? {}).toEqual({});
  });

  it.each([true, false])('con isActive=%s lo manda como parámetro', async (isActive) => {
    const seen = respond(200, ok({ items: [] }));

    await expect(listServiceCategories(isActive)).resolves.toEqual([]);
    expect(seen[0].params).toEqual({ isActive });
  });
});

describe('alta y edición', () => {
  it('el alta es POST con el cuerpo tal cual, nulos incluidos', async () => {
    const seen = respond(201, ok({ ...cejas, displayOrder: 2 }));

    const result = await createServiceCategory(input);

    expect(result.displayOrder).toBe(2);
    expect(seen).toEqual([{ method: 'post', url: URL, params: undefined, body: input }]);
  });

  it('la edición es PUT a su id con el cuerpo tal cual', async () => {
    const changed = { ...input, description: 'Diseño y laminado', color: '#AD1457' };
    const seen = respond(200, ok({ ...cejas, ...changed }));

    const result = await updateServiceCategory(3, changed);

    expect(result.description).toBe('Diseño y laminado');
    expect(seen).toEqual([{ method: 'put', url: `${URL}/3`, params: undefined, body: changed }]);
  });

  it('un 400 de validación llega con el detalle por campo', async () => {
    respond(
      400,
      fail('GEN_VALIDATION_FAILED', 'Datos no válidos.', [
        { field: 'name', code: 'NotEmptyValidator', message: 'El nombre es obligatorio.' },
      ])
    );

    const error = await createServiceCategory({ ...input, name: '' }).catch((e) => e);

    expect(error).toBeInstanceOf(ApiRequestError);
    expect(error.code).toBe('GEN_VALIDATION_FAILED');
    expect(error.details[0].field).toBe('name');
  });
});

describe('baja y reactivación', () => {
  it('la baja es DELETE a su id, sin cuerpo, y devuelve la categoría', async () => {
    const seen = respond(200, ok({ ...cejas, isActive: false }));

    await expect(deactivateServiceCategory(3)).resolves.toMatchObject({ isActive: false });
    expect(seen).toEqual([
      { method: 'delete', url: `${URL}/3`, params: undefined, body: undefined },
    ]);
  });

  it('la reactivación es POST a /reactivate, sin cuerpo', async () => {
    const seen = respond(200, ok(cejas));

    await expect(reactivateServiceCategory(3)).resolves.toMatchObject({ isActive: true });
    expect(seen).toEqual([
      { method: 'post', url: `${URL}/3/reactivate`, params: undefined, body: undefined },
    ]);
  });

  it('una categoría de otro centro o inexistente llega como 404', async () => {
    respond(404, fail('GEN_NOT_FOUND', 'La categoría no existe.'));

    await expect(updateServiceCategory(99, input)).rejects.toMatchObject({
      code: 'GEN_NOT_FOUND',
      message: 'La categoría no existe.',
    });
  });
});
