import { afterEach, describe, expect, it } from 'vitest';
import type { AxiosAdapter } from 'axios';
import apiClient from '@lib/api/client';
import {
  searchCustomers,
  getCustomers,
  setConsent,
  blockCustomer,
  unblockCustomer,
  recordAllergyTest,
} from '../customers.api';

const originalAdapter = apiClient.defaults.adapter;

function respond(
  body: unknown,
  seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = []
): AxiosAdapter {
  return async (config) => {
    seen.push({
      method: config.method,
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

describe('customers.api', () => {
  it('searchCustomers pide GET /api/v1/customers con search, page y pageSize, y devuelve pagination con totalCount = número de elementos recibidos y totalPages: 1', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      {
        success: true,
        data: { items: [{ id: 1, firstName: 'Ana', lastName: 'García', fullName: 'Ana García' }] },
        error: null,
        meta: {},
      },
      seen
    );

    const result = await searchCustomers('ana', 1, 10);

    expect(result).toEqual({
      items: [{ id: 1, firstName: 'Ana', lastName: 'García', fullName: 'Ana García' }],
      pagination: { page: 1, pageSize: 10, totalCount: 1, totalPages: 1 },
    });
    expect(seen[0]!.params).toEqual({ search: 'ana', page: 1, pageSize: 10 });
  });

  it('searchCustomers con search vacío no envía el parámetro search', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      {
        success: true,
        data: { items: [] },
        error: null,
        meta: {},
      },
      seen
    );

    await searchCustomers('', 1, 10);

    expect(seen[0]!.params).toEqual({ page: 1, pageSize: 10 });
  });

  it('getCustomers devuelve items y la pagination de meta.pagination', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    const pagination = { page: 2, pageSize: 20, totalCount: 41, totalPages: 3 };
    apiClient.defaults.adapter = respond(
      {
        success: true,
        data: { items: [{ id: 1 }] },
        error: null,
        meta: { pagination },
      },
      seen
    );

    const result = await getCustomers({ search: 'ana', page: 2, pageSize: 20 });

    expect(result).toEqual({ items: [{ id: 1 }], pagination });
    expect(seen[0]!.params).toEqual({ search: 'ana', page: 2, pageSize: 20 });
  });

  it('setConsent hace PUT /api/v1/customers/5/consents/data_processing con { granted: false }', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      {
        success: true,
        data: { id: 5, firstName: 'Ana', lastName: 'García' },
        error: null,
        meta: {},
      },
      seen
    );

    await setConsent(5, 'data_processing', false);

    expect(seen[0]!.method).toBe('put');
    expect(seen[0]!.url).toBe('/api/v1/customers/5/consents/data_processing');
    expect(seen[0]!.data).toEqual('{"granted":false}');
  });

  it('blockCustomer hace POST /api/v1/customers/5/block con { reason: "Impagos" }', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      {
        success: true,
        data: { id: 5, firstName: 'Ana', lastName: 'García' },
        error: null,
        meta: {},
      },
      seen
    );

    await blockCustomer(5, 'Impagos');

    expect(seen[0]!.method).toBe('post');
    expect(seen[0]!.url).toBe('/api/v1/customers/5/block');
    expect(seen[0]!.data).toEqual('{"reason":"Impagos"}');
  });

  it('unblockCustomer hace POST /api/v1/customers/5/unblock', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      {
        success: true,
        data: { id: 5, firstName: 'Ana', lastName: 'García' },
        error: null,
        meta: {},
      },
      seen
    );

    await unblockCustomer(5);

    expect(seen[0]!.method).toBe('post');
    expect(seen[0]!.url).toBe('/api/v1/customers/5/unblock');
  });

  it('recordAllergyTest hace PUT /api/v1/customers/5/allergy-test con { testedAt }', async () => {
    const seen: { method?: string; url?: string; params?: unknown; data?: unknown }[] = [];
    apiClient.defaults.adapter = respond(
      {
        success: true,
        data: { id: 5, firstName: 'Ana', lastName: 'García' },
        error: null,
        meta: {},
      },
      seen
    );

    await recordAllergyTest(5, '2026-01-15T10:00:00Z');

    expect(seen[0]!.method).toBe('put');
    expect(seen[0]!.url).toBe('/api/v1/customers/5/allergy-test');
    // Axios serializa los objetos en JSON, por lo que el dato recibido será un string
    expect(seen[0]!.data).toEqual('{"testedAt":"2026-01-15T10:00:00Z"}');
  });
});
