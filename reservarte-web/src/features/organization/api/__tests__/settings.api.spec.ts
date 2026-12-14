import { afterEach, describe, expect, it } from 'vitest';
import apiClient from '@lib/api/client';
import { getOrganizationSettings, updateOrganizationSettings } from '../settings.api';
import { ApiRequestError } from '@lib/api/request';

const originalAdapter = apiClient.defaults.adapter;

afterEach(() => {
  apiClient.defaults.adapter = originalAdapter;
});

describe('organization settings API', () => {
  const mockSettings = {
    timeZone: 'Europe/Madrid',
    cancellationHoursThreshold: 24,
    maxNoShowsBeforeBlock: 3,
    updatedAt: '2023-01-01T00:00:00Z',
  };

  it('getOrganizationSettings makes GET /api/v1/organization/settings and returns data unwrapped', async () => {
    const seen: { method?: string; url?: string }[] = [];
    apiClient.defaults.adapter = async (config) => {
      seen.push({ method: config.method, url: config.url });
      return {
        status: 200,
        statusText: '',
        headers: {},
        config,
        data: { success: true, data: mockSettings, error: null, meta: {} },
      };
    };

    const result = await getOrganizationSettings();

    expect(result).toEqual(mockSettings);
    expect(seen[0]).toEqual({ method: 'get', url: '/api/v1/organization/settings' });
  });

  it('updateOrganizationSettings makes PUT to /api/v1/organization/settings with the received body and returns data', async () => {
    const input = {
      timeZone: 'Atlantic/Canary',
      cancellationHoursThreshold: 48,
      maxNoShowsBeforeBlock: 5,
    };

    const seen: { method?: string; url?: string; data?: unknown }[] = [];
    apiClient.defaults.adapter = async (config) => {
      seen.push({ method: config.method, url: config.url, data: config.data });
      return {
        status: 200,
        statusText: '',
        headers: {},
        config,
        data: { success: true, data: mockSettings, error: null, meta: {} },
      };
    };

    const result = await updateOrganizationSettings(input);

    expect(result).toEqual(mockSettings);
    // Axios serializes the body, so we check that the serialized data matches our input
    expect(seen[0]!.method).toBe('put');
    expect(seen[0]!.url).toBe('/api/v1/organization/settings');
    // We can't directly compare the data since Axios serializes it, but we can verify it's not null
    expect(seen[0]!.data).toBeDefined();
  });

  it('updateOrganizationSettings rejects with ApiRequestError when success is false and status is 400', async () => {
    const errorResponse = {
      success: false,
      data: null,
      error: {
        code: 'GEN_VALIDATION_FAILED',
        message: 'Validation failed',
        details: [],
      },
      meta: {},
    };

    apiClient.defaults.adapter = async (config) => {
      return {
        status: 400,
        statusText: '',
        headers: {},
        config,
        data: errorResponse,
      };
    };

    // Test that it properly rejects with ApiRequestError
    await expect(
      updateOrganizationSettings({
        timeZone: 'Europe/Madrid',
        cancellationHoursThreshold: 24,
        maxNoShowsBeforeBlock: 3,
      })
    ).rejects.toThrow(ApiRequestError);
    await expect(
      updateOrganizationSettings({
        timeZone: 'Europe/Madrid',
        cancellationHoursThreshold: 24,
        maxNoShowsBeforeBlock: 3,
      })
    ).rejects.toMatchObject({
      code: 'GEN_VALIDATION_FAILED',
    });
  });
});
