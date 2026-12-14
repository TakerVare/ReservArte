import { afterEach, describe, expect, it } from 'vitest';
import type { AxiosAdapter } from 'axios';
import apiClient from '@lib/api/client';
import {
  getActiveServices,
  getServices,
  getCategories,
  createCategory,
  updateVariation,
} from '../services.api';

const originalAdapter = apiClient.defaults.adapter;

function respond(
  body: unknown,
  seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = []
): AxiosAdapter {
  return async (config) => {
    seen.push({
      method: config.method?.toLowerCase(),
      url: config.url,
      params: config.params,
      data: config.data,
    });
    return { status: 200, statusText: '', headers: {}, config, data: body };
  };
}

afterEach(() => {
  apiClient.defaults.adapter = originalAdapter;
});

describe('services.api', () => {
  it('getActiveServices pide GET /api/v1/services con pageSize: 100 y devuelve solo data.items', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      {
        success: true,
        data: { items: [{ id: 1, name: 'Service 1', durationMinutes: 30, basePrice: 25 }] },
        error: null,
        meta: {},
      },
      seen
    );

    const result = await getActiveServices();

    expect(result).toEqual([{ id: 1, name: 'Service 1', durationMinutes: 30, basePrice: 25 }]);
    expect(seen[0]!.method).toBe('get');
    expect(seen[0]!.url).toBe('/api/v1/services');
    expect(seen[0]!.params).toEqual({ pageSize: 100 });
  });

  it('getServices no envía search si llega vacío y sí page y pageSize', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      { success: true, data: { items: [] }, error: null, meta: {} },
      seen
    );

    // Test con search vacío (debe ser omitido)
    await getServices({ page: 1, pageSize: 20, search: '' });

    expect(seen[0]!.params).toEqual({ page: 1, pageSize: 20 });

    // Resetear el array para el siguiente test
    seen.length = 0;

    // Test con search con valor (debe ser incluido)
    await getServices({ page: 2, pageSize: 10, search: 'test' });

    expect(seen[0]!.params).toEqual({ page: 2, pageSize: 10, search: 'test' });
  });

  it('getCategories pide GET /api/v1/services/categories y devuelve data.items', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      { success: true, data: { items: [{ id: 1, name: 'Category 1' }] }, error: null, meta: {} },
      seen
    );

    const result = await getCategories();

    expect(result).toEqual([{ id: 1, name: 'Category 1' }]);
    expect(seen[0]!.method).toBe('get');
    expect(seen[0]!.url).toBe('/api/v1/services/categories');
  });

  it('createCategory("Cejas") hace POST /api/v1/services/categories con el cuerpo { name: "Cejas", displayOrder: 0 }', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      { success: true, data: { id: 1, name: 'Cejas' }, error: null, meta: {} },
      seen
    );

    const result = await createCategory('Cejas');

    expect(result).toEqual({ id: 1, name: 'Cejas' });
    expect(seen[0]!.method).toBe('post');
    expect(seen[0]!.url).toBe('/api/v1/services/categories');
    expect(JSON.parse(seen[0]!.data as string)).toEqual({ name: 'Cejas', displayOrder: 0 });
  });

  it('updateVariation(3, 7, input) hace PUT /api/v1/services/3/variations/7 con input como cuerpo', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      { success: true, data: { id: 7, name: 'Variation 7' }, error: null, meta: {} },
      seen
    );

    const input = { name: 'Variation 7', priceModifier: 0, durationModifier: 10 };
    const result = await updateVariation(3, 7, input);

    expect(result).toEqual({ id: 7, name: 'Variation 7' });
    expect(seen[0]!.method).toBe('put');
    expect(seen[0]!.url).toBe('/api/v1/services/3/variations/7');
    expect(JSON.parse(seen[0]!.data as string)).toEqual(input);
  });
});
